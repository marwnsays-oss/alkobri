using System;
using System.Security.Cryptography;

namespace AlKobri.Host;

public sealed class ManagedAes256Gcm : IDisposable
{
	private readonly Aes _aes;

	private readonly ICryptoTransform _ecbEncryptor;

	private readonly byte[] _hSubkey;

	public ManagedAes256Gcm(byte[] key32)
	{
		if (key32 == null || key32.Length != 32)
		{
			throw new ArgumentException("AES-256 key must be 32 bytes");
		}
		_aes = Aes.Create();
		_aes.KeySize = 256;
		_aes.Mode = CipherMode.ECB;
		_aes.Padding = PaddingMode.None;
		_aes.Key = key32;
		_ecbEncryptor = _aes.CreateEncryptor();
		_hSubkey = EncryptSingleBlock(new byte[16]);
	}

	public byte[] EncryptWithTag(byte[] iv12, byte[] aad, byte[] plaintext)
	{
		if (iv12 == null || iv12.Length != 12)
		{
			throw new ArgumentException("IV must be 12 bytes");
		}
		byte[] array = new byte[16];
		Buffer.BlockCopy(iv12, 0, array, 0, 12);
		array[15] = 1;
		byte[] array2 = CtrXor(Inc32(array), plaintext);
		byte[] array3 = GHash(aad ?? new byte[0], array2);
		byte[] array4 = EncryptSingleBlock(array);
		byte[] array5 = new byte[array2.Length + 16];
		Buffer.BlockCopy(array2, 0, array5, 0, array2.Length);
		for (int i = 0; i < 16; i++)
		{
			array5[array2.Length + i] = (byte)(array3[i] ^ array4[i]);
		}
		return array5;
	}

	public byte[] DecryptAndVerify(byte[] iv12, byte[] aad, byte[] ciphertextAndTag, int offset, int length)
	{
		if (length < 16)
		{
			throw new ProtocolException("E_SIG_INVALID", "Truncated GCM payload");
		}
		int num = length - 16;
		byte[] array = new byte[num];
		if (num > 0)
		{
			Buffer.BlockCopy(ciphertextAndTag, offset, array, 0, num);
		}
		byte[] array2 = new byte[16];
		Buffer.BlockCopy(ciphertextAndTag, offset + num, array2, 0, 16);
		byte[] array3 = new byte[16];
		Buffer.BlockCopy(iv12, 0, array3, 0, 12);
		array3[15] = 1;
		byte[] array4 = GHash(aad ?? new byte[0], array);
		byte[] array5 = EncryptSingleBlock(array3);
		byte[] array6 = new byte[16];
		for (int i = 0; i < 16; i++)
		{
			array6[i] = (byte)(array4[i] ^ array5[i]);
		}
		if (!HostCryptoPrimitives.FixedTimeEquals(array2, array6))
		{
			throw new ProtocolException("E_SIG_INVALID", "AES-256-GCM tag verification failed");
		}
		return CtrXor(Inc32(array3), array);
	}

	private byte[] EncryptSingleBlock(byte[] block16)
	{
		byte[] array = new byte[16];
		_ecbEncryptor.TransformBlock(block16, 0, 16, array, 0);
		return array;
	}

	private byte[] CtrXor(byte[] initialCounter16, byte[] input)
	{
		byte[] array = new byte[input.Length];
		byte[] block = (byte[])initialCounter16.Clone();
		int num = 0;
		while (num < input.Length)
		{
			byte[] array2 = EncryptSingleBlock(block);
			int num2 = Math.Min(16, input.Length - num);
			for (int i = 0; i < num2; i++)
			{
				array[num + i] = (byte)(input[num + i] ^ array2[i]);
			}
			num += num2;
			block = Inc32(block);
		}
		return array;
	}

	private static byte[] Inc32(byte[] block16)
	{
		byte[] array = (byte[])block16.Clone();
		uint v = WireFrameCodec.ReadU32Be(array, 12) + 1;
		WireFrameCodec.WriteU32Be(array, 12, v);
		return array;
	}

	private byte[] GHash(byte[] aad, byte[] ct)
	{
		byte[] y = new byte[16];
		ProcessGHashBlocks(ref y, aad);
		ProcessGHashBlocks(ref y, ct);
		byte[] array = new byte[16];
		WireFrameCodec.WriteU64Be(array, 0, (ulong)aad.Length * 8uL);
		WireFrameCodec.WriteU64Be(array, 8, (ulong)ct.Length * 8uL);
		for (int i = 0; i < 16; i++)
		{
			y[i] ^= array[i];
		}
		return Gf128Multiply(y, _hSubkey);
	}

	private void ProcessGHashBlocks(ref byte[] y, byte[] data)
	{
		int num;
		for (int i = 0; i < data.Length; i += num)
		{
			num = Math.Min(16, data.Length - i);
			for (int j = 0; j < num; j++)
			{
				y[j] ^= data[i + j];
			}
			y = Gf128Multiply(y, _hSubkey);
		}
	}

	private static byte[] Gf128Multiply(byte[] x, byte[] h)
	{
		byte[] array = new byte[16];
		byte[] array2 = (byte[])h.Clone();
		for (int i = 0; i < 128; i++)
		{
			int num = i >> 3;
			int num2 = 128 >> (i & 7);
			if ((x[num] & num2) != 0)
			{
				for (int j = 0; j < 16; j++)
				{
					array[j] ^= array2[j];
				}
			}
			bool flag = (array2[15] & 1) != 0;
			for (int num3 = 15; num3 > 0; num3--)
			{
				array2[num3] = (byte)((array2[num3] >> 1) | ((array2[num3 - 1] & 1) << 7));
			}
			array2[0] >>= 1;
			if (flag)
			{
				array2[0] ^= 225;
			}
		}
		return array;
	}

	public void Dispose()
	{
		Array.Clear(_hSubkey, 0, _hSubkey.Length);
		_ecbEncryptor.Dispose();
		_aes.Dispose();
	}
}
