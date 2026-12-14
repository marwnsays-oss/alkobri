using System;
using System.Numerics;

namespace AlKobri.Host;

public static class P256EcdhMath
{
	private static readonly BigInteger P = ParseHexUnsigned("FFFFFFFF00000001000000000000000000000000FFFFFFFFFFFFFFFFFFFFFFFF");

	private static readonly BigInteger B = ParseHexUnsigned("5AC635D8AA3A93E7B3EBBD55769886BC651D06B0CC53B0F63BCE3C3E27D2604B");

	private static readonly BigInteger Gx = ParseHexUnsigned("6B17D1F2E12C4247F8BCE6E563A440F277037D812DEB33A0F4A13945D898C296");

	private static readonly BigInteger Gy = ParseHexUnsigned("4FE342E2FE1A7F9B8EE7EB4A7C0F9E162BCE33576B315ECECBB6406837BF51F5");

	private static readonly BigInteger N = ParseHexUnsigned("FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632551");

	public static void GenerateEphemeralKeyPair(out byte[] privScalar32, out byte[] pubSpki91)
	{
		byte[] array = HostCryptoPrimitives.CreateNewEcdsaP256PrivateBlob();
		pubSpki91 = HostCryptoPrimitives.ExportPublicSpkiFromCngBlob(array);
		privScalar32 = new byte[32];
		Buffer.BlockCopy(array, 72, privScalar32, 0, 32);
		Array.Clear(array, 0, array.Length);
	}

	public static byte[] DeriveSharedSecretBigEndian(byte[] myPrivScalar32, byte[] peerSpki91)
	{
		HostCryptoPrimitives.ValidateP256Spki(peerSpki91);
		byte[] array = new byte[32];
		byte[] array2 = new byte[32];
		Buffer.BlockCopy(peerSpki91, 27, array, 0, 32);
		Buffer.BlockCopy(peerSpki91, 59, array2, 0, 32);
		BigInteger bigInteger = FromBigEndianUnsigned(myPrivScalar32);
		BigInteger bigInteger2 = FromBigEndianUnsigned(array);
		BigInteger bigInteger3 = FromBigEndianUnsigned(array2);
		if (bigInteger <= BigInteger.Zero || bigInteger >= N)
		{
			throw new ProtocolException("E_SIG_INVALID", "Invalid local ECDH scalar");
		}
		if (!IsOnCurve(bigInteger2, bigInteger3))
		{
			throw new ProtocolException("E_SIG_INVALID", "Peer ECDH public point is not on P-256");
		}
		ScalarMultiply(bigInteger, bigInteger2, bigInteger3, out var outX, out var _);
		return ToBigEndian32(outX);
	}

	private static bool IsOnCurve(BigInteger x, BigInteger y)
	{
		if (x < BigInteger.Zero || x >= P || y < BigInteger.Zero || y >= P)
		{
			return false;
		}
		BigInteger bigInteger = Mod(y * y);
		BigInteger bigInteger2 = Mod(Mod(x * x * x) - Mod(3 * x) + B);
		return bigInteger == bigInteger2;
	}

	private static void ScalarMultiply(BigInteger k, BigInteger px, BigInteger py, out BigInteger outX, out BigInteger outY)
	{
		bool rInf = true;
		BigInteger rx = BigInteger.Zero;
		BigInteger ry = BigInteger.Zero;
		BigInteger rx2 = px;
		BigInteger ry2 = py;
		for (int i = 0; i < 256; i++)
		{
			if (((k >> i) & BigInteger.One) == BigInteger.One)
			{
				PointAdd(rInf, rx, ry, qInf: false, rx2, ry2, out rInf, out rx, out ry);
			}
			PointDouble(pInf: false, rx2, ry2, out rx2, out ry2);
		}
		if (rInf)
		{
			throw new ProtocolException("E_SIG_INVALID", "ECDH resulted in point at infinity");
		}
		outX = rx;
		outY = ry;
	}

	private static void PointAdd(bool pInf, BigInteger x1, BigInteger y1, bool qInf, BigInteger x2, BigInteger y2, out bool rInf, out BigInteger rx, out BigInteger ry)
	{
		if (pInf)
		{
			rInf = qInf;
			rx = x2;
			ry = y2;
		}
		else if (qInf)
		{
			rInf = pInf;
			rx = x1;
			ry = y1;
		}
		else if (x1 == x2)
		{
			if (Mod(y1 + y2) == BigInteger.Zero)
			{
				rInf = true;
				rx = BigInteger.Zero;
				ry = BigInteger.Zero;
			}
			else
			{
				rInf = false;
				PointDouble(pInf: false, x1, y1, out rx, out ry);
			}
		}
		else
		{
			BigInteger bigInteger = Mod(Mod(y2 - y1) * ModInverse(Mod(x2 - x1)));
			rx = Mod(bigInteger * bigInteger - x1 - x2);
			ry = Mod(bigInteger * (x1 - rx) - y1);
			rInf = false;
		}
	}

	private static void PointDouble(bool pInf, BigInteger x, BigInteger y, out BigInteger rx, out BigInteger ry)
	{
		if (pInf || y == BigInteger.Zero)
		{
			rx = BigInteger.Zero;
			ry = BigInteger.Zero;
			return;
		}
		BigInteger bigInteger = Mod(3 * Mod(x * x) - 3);
		BigInteger bigInteger2 = ModInverse(Mod(2 * y));
		BigInteger bigInteger3 = Mod(bigInteger * bigInteger2);
		rx = Mod(bigInteger3 * bigInteger3 - 2 * x);
		ry = Mod(bigInteger3 * (x - rx) - y);
	}

	private static BigInteger Mod(BigInteger v)
	{
		BigInteger bigInteger = v % P;
		if (!(bigInteger < BigInteger.Zero))
		{
			return bigInteger;
		}
		return bigInteger + P;
	}

	private static BigInteger ModInverse(BigInteger a)
	{
		return BigInteger.ModPow(Mod(a), P - 2, P);
	}

	private static BigInteger FromBigEndianUnsigned(byte[] be)
	{
		byte[] array = new byte[be.Length + 1];
		for (int i = 0; i < be.Length; i++)
		{
			array[i] = be[be.Length - 1 - i];
		}
		array[be.Length] = 0;
		return new BigInteger(array);
	}

	private static byte[] ToBigEndian32(BigInteger v)
	{
		byte[] array = v.ToByteArray();
		byte[] array2 = new byte[32];
		int num = Math.Min(32, array.Length);
		for (int i = 0; i < num; i++)
		{
			array2[31 - i] = array[i];
		}
		return array2;
	}

	private static BigInteger ParseHexUnsigned(string hex)
	{
		byte[] array = new byte[hex.Length / 2];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
		}
		return FromBigEndianUnsigned(array);
	}
}
