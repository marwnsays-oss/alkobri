using System.Collections.Generic;
using System.IO;

namespace AlKobri.Host;

public static class WireFrameCodec
{
	public const byte MsgScreenMeta = 1;

	public const byte MsgFrameTiles = 2;

	public const byte MsgCursorPos = 3;

	public const byte MsgPing = 4;

	public const byte MsgPong = 5;

	public const byte MsgInputAck = 6;

	public const byte MsgInputCmd = 16;

	public static byte[] EncodeScreenMeta(uint frameId, int originX, int originY, ushort captureW, ushort captureH, ushort dpiPercent, byte monitorIdx, byte codec)
	{
		byte[] array = new byte[21];
		array[0] = 1;
		WriteU32Be(array, 1, frameId);
		WriteU32Be(array, 5, (uint)originX);
		WriteU32Be(array, 9, (uint)originY);
		WriteU16Be(array, 13, captureW);
		WriteU16Be(array, 15, captureH);
		WriteU16Be(array, 17, dpiPercent);
		array[19] = monitorIdx;
		array[20] = codec;
		return array;
	}

	public static List<byte[]> EncodeTileChunks(uint frameId, bool isKeyframe, List<ScreenTileRecord> tiles, int maxChunkBytes)
	{
		List<List<ScreenTileRecord>> list = new List<List<ScreenTileRecord>>();
		List<ScreenTileRecord> list2 = new List<ScreenTileRecord>();
		int num = 10;
		for (int i = 0; i < tiles.Count; i++)
		{
			ScreenTileRecord item = tiles[i];
			int num2 = 12 + item.ImageBytes.Length;
			if (list2.Count > 0 && num + num2 > maxChunkBytes)
			{
				list.Add(list2);
				list2 = new List<ScreenTileRecord>();
				num = 10;
			}
			list2.Add(item);
			num += num2;
		}
		if (list2.Count > 0 || list.Count == 0)
		{
			list.Add(list2);
		}
		List<byte[]> list3 = new List<byte[]>(list.Count);
		for (int j = 0; j < list.Count; j++)
		{
			List<ScreenTileRecord> list4 = list[j];
			using MemoryStream memoryStream = new MemoryStream();
			byte[] array = new byte[10] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
			WriteU32Be(array, 1, frameId);
			array[5] = (byte)j;
			array[6] = (byte)list.Count;
			array[7] = (byte)(isKeyframe ? 1 : 0);
			WriteU16Be(array, 8, (ushort)list4.Count);
			memoryStream.Write(array, 0, 10);
			byte[] array2 = new byte[12];
			for (int k = 0; k < list4.Count; k++)
			{
				ScreenTileRecord screenTileRecord = list4[k];
				WriteU16Be(array2, 0, screenTileRecord.X);
				WriteU16Be(array2, 2, screenTileRecord.Y);
				WriteU16Be(array2, 4, screenTileRecord.W);
				WriteU16Be(array2, 6, screenTileRecord.H);
				WriteU32Be(array2, 8, (uint)screenTileRecord.ImageBytes.Length);
				memoryStream.Write(array2, 0, 12);
				memoryStream.Write(screenTileRecord.ImageBytes, 0, screenTileRecord.ImageBytes.Length);
			}
			list3.Add(memoryStream.ToArray());
		}
		return list3;
	}

	public static byte[] EncodeCursorPos(ushort x, ushort y, bool visible)
	{
		byte[] array = new byte[6] { 3, 0, 0, 0, 0, 0 };
		WriteU16Be(array, 1, x);
		WriteU16Be(array, 3, y);
		array[5] = (byte)(visible ? 1 : 0);
		return array;
	}

	public static ulong DecodePing(byte[] payload)
	{
		if (payload == null || payload.Length != 9 || payload[0] != 4)
		{
			throw new InvalidDataException("Invalid PING frame");
		}
		return ReadU64Be(payload, 1);
	}

	public static byte[] EncodePong(ulong echoTsMs, uint queueDepth)
	{
		byte[] array = new byte[13]
		{
			5, 0, 0, 0, 0, 0, 0, 0, 0, 0,
			0, 0, 0
		};
		WriteU64Be(array, 1, echoTsMs);
		WriteU32Be(array, 9, queueDepth);
		return array;
	}

	public static byte[] EncodeInputAck(uint cmdId, byte status, ushort inserted, ushort expected)
	{
		byte[] array = new byte[10] { 6, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
		WriteU32Be(array, 1, cmdId);
		array[5] = status;
		WriteU16Be(array, 6, inserted);
		WriteU16Be(array, 8, expected);
		return array;
	}

	public static void WriteU16Be(byte[] b, int off, ushort v)
	{
		b[off] = (byte)(v >> 8);
		b[off + 1] = (byte)v;
	}

	public static void WriteU32Be(byte[] b, int off, uint v)
	{
		b[off] = (byte)(v >> 24);
		b[off + 1] = (byte)(v >> 16);
		b[off + 2] = (byte)(v >> 8);
		b[off + 3] = (byte)v;
	}

	public static void WriteU64Be(byte[] b, int off, ulong v)
	{
		b[off] = (byte)(v >> 56);
		b[off + 1] = (byte)(v >> 48);
		b[off + 2] = (byte)(v >> 40);
		b[off + 3] = (byte)(v >> 32);
		b[off + 4] = (byte)(v >> 24);
		b[off + 5] = (byte)(v >> 16);
		b[off + 6] = (byte)(v >> 8);
		b[off + 7] = (byte)v;
	}

	public static uint ReadU32Be(byte[] b, int off)
	{
		return (uint)((b[off] << 24) | (b[off + 1] << 16) | (b[off + 2] << 8) | b[off + 3]);
	}

	public static ulong ReadU64Be(byte[] b, int off)
	{
		return ((ulong)ReadU32Be(b, off) << 32) | ReadU32Be(b, off + 4);
	}
}
