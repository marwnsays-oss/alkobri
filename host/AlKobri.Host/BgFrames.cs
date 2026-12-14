using System;
using System.Text;

namespace AlKobri.Host;

public static class BgFrames
{
	public const byte MsgFsRequest = 32;

	public const byte MsgFsResult = 33;

	public const int WirePacketCap = 524288;

	public const int InnerFrameMax = 458752;

	public const int HeaderLen = 10;

	public const int MaxMetaBytes = 8192;

	public const int ChunkPayloadMax = 262144;

	public static byte[] EncodeRequest(uint reqId, byte op, BgObject meta, byte[] payload)
	{
		return Build(32, reqId, op, meta, payload);
	}

	public static byte[] EncodeResult(uint reqId, byte status, BgObject meta, byte[] payload)
	{
		return Build(33, reqId, status, meta, payload);
	}

	private static byte[] Build(byte type, uint reqId, byte code, BgObject meta, byte[] payload)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(BgJson.Write((meta == null) ? new BgObject() : meta));
		if (bytes.Length > 8192)
		{
			throw new BgFrameException("E_META_TOO_LARGE", "meta too large");
		}
		byte[] array = ((payload == null) ? new byte[0] : payload);
		long num = 10L + (long)bytes.Length + array.Length;
		if (num > 458752)
		{
			throw new BgFrameException("E_FRAME_TOO_LARGE", "frame " + num + " > " + 458752);
		}
		byte[] array2 = new byte[num];
		array2[0] = type;
		array2[1] = (byte)(reqId >> 24);
		array2[2] = (byte)(reqId >> 16);
		array2[3] = (byte)(reqId >> 8);
		array2[4] = (byte)reqId;
		array2[5] = code;
		array2[6] = (byte)(bytes.Length >> 24);
		array2[7] = (byte)(bytes.Length >> 16);
		array2[8] = (byte)(bytes.Length >> 8);
		array2[9] = (byte)bytes.Length;
		Buffer.BlockCopy(bytes, 0, array2, 10, bytes.Length);
		Buffer.BlockCopy(array, 0, array2, 10 + bytes.Length, array.Length);
		return array2;
	}

	public static BgFrame Decode(byte[] b)
	{
		if (b == null || b.Length < 10)
		{
			throw new BgFrameException("E_BAD_FRAME", "short frame");
		}
		if (b.Length > 458752)
		{
			throw new BgFrameException("E_FRAME_TOO_LARGE", "frame too large");
		}
		byte b2 = b[0];
		if (b2 != 32 && b2 != 33)
		{
			throw new BgFrameException("E_BAD_FRAME", "unknown type");
		}
		uint reqId = (uint)((b[1] << 24) | (b[2] << 16) | (b[3] << 8) | b[4]);
		long num = (long)(((ulong)b[6] << 24) | ((ulong)b[7] << 16) | ((ulong)b[8] << 8) | b[9]);
		if (num > 8192 || 10 + num > b.Length)
		{
			throw new BgFrameException("E_BAD_FRAME", "bad meta length");
		}
		BgObject meta;
		try
		{
			string s = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(b, 10, (int)num);
			meta = BgJson.ParseObject(s);
		}
		catch (BgJsonException)
		{
			throw new BgFrameException("E_BAD_FRAME", "meta not valid JSON");
		}
		catch (ArgumentException)
		{
			throw new BgFrameException("E_BAD_FRAME", "meta not valid UTF-8");
		}
		int num2 = 10 + (int)num;
		byte[] array = new byte[b.Length - num2];
		Buffer.BlockCopy(b, num2, array, 0, array.Length);
		BgFrame bgFrame = new BgFrame();
		bgFrame.Type = b2;
		bgFrame.ReqId = reqId;
		bgFrame.Code = b[5];
		bgFrame.Meta = meta;
		bgFrame.Payload = array;
		return bgFrame;
	}
}
