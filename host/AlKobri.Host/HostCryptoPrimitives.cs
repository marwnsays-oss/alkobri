using System;
using System.Security.Cryptography;
using System.Text;

namespace AlKobri.Host;

public static class HostCryptoPrimitives
{
	private static readonly byte[] P256SpkiPrefix = new byte[27]
	{
		48, 89, 48, 19, 6, 7, 42, 134, 72, 206,
		61, 2, 1, 6, 8, 42, 134, 72, 206, 61,
		3, 1, 7, 3, 66, 0, 4
	};

	public static byte[] RandomBytes(int length)
	{
		byte[] array = new byte[length];
		using RandomNumberGenerator randomNumberGenerator = RandomNumberGenerator.Create();
		randomNumberGenerator.GetBytes(array);
		return array;
	}

	public static bool FixedTimeEquals(byte[] a, byte[] b)
	{
		if (a == null || b == null || a.Length != b.Length)
		{
			return false;
		}
		int num = 0;
		for (int i = 0; i < a.Length; i++)
		{
			num |= a[i] ^ b[i];
		}
		return num == 0;
	}

	public static byte[] CreateNewEcdsaP256PrivateBlob()
	{
		CngKeyCreationParameters cngKeyCreationParameters = new CngKeyCreationParameters();
		cngKeyCreationParameters.ExportPolicy = CngExportPolicies.AllowPlaintextExport;
		CngKeyCreationParameters creationParameters = cngKeyCreationParameters;
		using CngKey cngKey = CngKey.Create(CngAlgorithm.ECDsaP256, null, creationParameters);
		return cngKey.Export(CngKeyBlobFormat.EccPrivateBlob);
	}

	public static byte[] ExportPublicSpkiFromCngBlob(byte[] cngBlob)
	{
		if (cngBlob == null || cngBlob.Length < 72)
		{
			throw new ArgumentException("Invalid P-256 CNG blob");
		}
		byte[] array = new byte[91];
		Buffer.BlockCopy(P256SpkiPrefix, 0, array, 0, 27);
		Buffer.BlockCopy(cngBlob, 8, array, 27, 64);
		return array;
	}

	public static byte[] SpkiToEcdsaPublicBlob(byte[] spki)
	{
		ValidateP256Spki(spki);
		byte[] array = new byte[72];
		array[0] = 69;
		array[1] = 67;
		array[2] = 83;
		array[3] = 49;
		array[4] = 32;
		array[5] = 0;
		array[6] = 0;
		array[7] = 0;
		Buffer.BlockCopy(spki, 27, array, 8, 64);
		return array;
	}

	public static void ValidateP256Spki(byte[] spki)
	{
		if (spki == null || spki.Length != 91)
		{
			throw new ProtocolException("E_SIG_INVALID", "Invalid P-256 SPKI length");
		}
		for (int i = 0; i < P256SpkiPrefix.Length; i++)
		{
			if (spki[i] != P256SpkiPrefix[i])
			{
				throw new ProtocolException("E_SIG_INVALID", "Invalid P-256 SPKI header");
			}
		}
	}

	public static string ComputePeerId(byte[] spki)
	{
		using SHA256 sHA = SHA256.Create();
		byte[] array = sHA.ComputeHash(spki);
		StringBuilder stringBuilder = new StringBuilder(32);
		for (int i = 0; i < 16; i++)
		{
			stringBuilder.Append(array[i].ToString("x2"));
		}
		return stringBuilder.ToString();
	}

	public static byte[] SignTranscript(byte[] privateCngBlob, byte[] transcript)
	{
		using CngKey key = CngKey.Import(privateCngBlob, CngKeyBlobFormat.EccPrivateBlob);
		using ECDsaCng eCDsaCng = new ECDsaCng(key);
		eCDsaCng.HashAlgorithm = CngAlgorithm.Sha256;
		return eCDsaCng.SignData(transcript);
	}

	public static bool VerifyTranscript(byte[] publicSpki, byte[] transcript, byte[] sig64)
	{
		if (sig64 == null || sig64.Length != 64)
		{
			return false;
		}
		byte[] keyBlob = SpkiToEcdsaPublicBlob(publicSpki);
		using CngKey key = CngKey.Import(keyBlob, CngKeyBlobFormat.EccPublicBlob);
		using ECDsaCng eCDsaCng = new ECDsaCng(key);
		eCDsaCng.HashAlgorithm = CngAlgorithm.Sha256;
		return eCDsaCng.VerifyData(transcript, sig64);
	}

	public static byte[] ComputePairTokenHmac(byte[] pairSecret, string challengeId, byte[] hostSpki, byte[] viewerSpki)
	{
		byte[] buffer = TranscriptBuilder.BuildPairTokenHmacInput(challengeId, hostSpki, viewerSpki);
		using HMACSHA256 hMACSHA = new HMACSHA256(pairSecret);
		return hMACSHA.ComputeHash(buffer);
	}

	public static string ComputeSas6Digits(string roomId, byte[] nonceH, byte[] nonceV, byte[] hostSpki, byte[] viewerSpki)
	{
		byte[] buffer = TranscriptBuilder.SasV1(roomId, nonceH, nonceV, hostSpki, viewerSpki);
		using SHA256 sHA = SHA256.Create();
		byte[] b = sHA.ComputeHash(buffer);
		return (WireFrameCodec.ReadU32Be(b, 0) % 1000000).ToString("D6");
	}

	public static byte[] HkdfSha256(byte[] ikm, byte[] salt, string infoText, int outputLen)
	{
		byte[] array;
		using (HMACSHA256 hMACSHA = new HMACSHA256(salt))
		{
			array = hMACSHA.ComputeHash(ikm);
		}
		byte[] bytes = Encoding.UTF8.GetBytes(infoText);
		byte[] array2 = new byte[outputLen];
		byte[] array3 = new byte[0];
		int num = 0;
		byte b = 1;
		while (num < outputLen)
		{
			using HMACSHA256 hMACSHA2 = new HMACSHA256(array);
			byte[] array4 = new byte[array3.Length + bytes.Length + 1];
			Buffer.BlockCopy(array3, 0, array4, 0, array3.Length);
			Buffer.BlockCopy(bytes, 0, array4, array3.Length, bytes.Length);
			array4[array4.Length - 1] = b++;
			array3 = hMACSHA2.ComputeHash(array4);
			int num2 = Math.Min(array3.Length, outputLen - num);
			Buffer.BlockCopy(array3, 0, array2, num, num2);
			num += num2;
		}
		Array.Clear(array, 0, array.Length);
		return array2;
	}
}
