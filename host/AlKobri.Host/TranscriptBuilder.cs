using System.IO;
using System.Text;

namespace AlKobri.Host;

public static class TranscriptBuilder
{
	private static readonly byte[] SigDomain = Encoding.ASCII.GetBytes("ALKOBRI-SIG-v1\0");

	private static readonly byte[] PairHmacDomain = Encoding.ASCII.GetBytes("ALKOBRI-PAIR-TOKEN-v1\0");

	public static byte[] U8(byte v)
	{
		return new byte[1] { v };
	}

	public static byte[] U32Be(uint v)
	{
		return new byte[4]
		{
			(byte)(v >> 24),
			(byte)(v >> 16),
			(byte)(v >> 8),
			(byte)v
		};
	}

	public static byte[] U64Be(ulong v)
	{
		return new byte[8]
		{
			(byte)(v >> 56),
			(byte)(v >> 48),
			(byte)(v >> 40),
			(byte)(v >> 32),
			(byte)(v >> 24),
			(byte)(v >> 16),
			(byte)(v >> 8),
			(byte)v
		};
	}

	public static byte[] Utf8(string s)
	{
		return Encoding.UTF8.GetBytes(s ?? string.Empty);
	}

	public static byte[] BuildSigningTranscript(string msgType, params byte[][] fields)
	{
		using MemoryStream memoryStream = new MemoryStream();
		memoryStream.Write(SigDomain, 0, SigDomain.Length);
		byte[] bytes = Encoding.ASCII.GetBytes(msgType + "\0");
		memoryStream.Write(bytes, 0, bytes.Length);
		for (int i = 0; i < fields.Length; i++)
		{
			byte[] array = fields[i] ?? new byte[0];
			byte[] buffer = U32Be((uint)array.Length);
			memoryStream.Write(buffer, 0, 4);
			if (array.Length > 0)
			{
				memoryStream.Write(array, 0, array.Length);
			}
		}
		return memoryStream.ToArray();
	}

	public static byte[] BuildPairTokenHmacInput(string challengeId, byte[] hostSpki, byte[] viewerSpki)
	{
		byte[] field = Utf8(challengeId);
		using MemoryStream memoryStream = new MemoryStream();
		memoryStream.Write(PairHmacDomain, 0, PairHmacDomain.Length);
		WriteField(memoryStream, field);
		WriteField(memoryStream, hostSpki);
		WriteField(memoryStream, viewerSpki);
		return memoryStream.ToArray();
	}

	private static void WriteField(MemoryStream ms, byte[] field)
	{
		byte[] buffer = U32Be((uint)field.Length);
		ms.Write(buffer, 0, 4);
		ms.Write(field, 0, field.Length);
	}

	public static byte[] HostRegister(string roomId, byte[] hostSpki, bool pairingOpen, ulong tsMs)
	{
		return BuildSigningTranscript("host_register", U8(1), Utf8(roomId), hostSpki, U8((byte)(pairingOpen ? 1 : 0)), U64Be(tsMs));
	}

	public static byte[] HostChallenge(string roomId, string challengeId, byte[] nonceH, byte[] hostSpki, byte[] viewerSpki, ulong expiresAtMs)
	{
		return BuildSigningTranscript("host_challenge", U8(1), Utf8(roomId), Utf8(challengeId), nonceH, hostSpki, viewerSpki, U64Be(expiresAtMs));
	}

	public static byte[] PairRequest(string roomId, string challengeId, byte[] nonceH, byte[] nonceV, byte[] hostSpki, byte[] viewerSpki, string viewerLabel, byte[] pairTokenHmac)
	{
		return BuildSigningTranscript("pair_request", U8(1), Utf8(roomId), Utf8(challengeId), nonceH, nonceV, hostSpki, viewerSpki, Utf8(viewerLabel), pairTokenHmac);
	}

	public static byte[] PairConfirm(string roomId, string challengeId, byte[] hostSpki, byte[] viewerSpki, string sas6Digits)
	{
		return BuildSigningTranscript("pair_confirm", U8(1), Utf8(roomId), Utf8(challengeId), hostSpki, viewerSpki, Utf8(sas6Digits));
	}

	public static byte[] SessionRequest(string roomId, string challengeId, byte[] nonceH, byte[] nonceV, byte[] hostSpki, byte[] viewerSpki, byte[] viewerEphemSpki)
	{
		return BuildSigningTranscript("session_request", U8(1), Utf8(roomId), Utf8(challengeId), nonceH, nonceV, hostSpki, viewerSpki, viewerEphemSpki);
	}

	public static byte[] SessionApproved(string roomId, string sessionId, string challengeId, byte[] nonceH, byte[] nonceV, byte[] hostSpki, byte[] viewerSpki, byte[] viewerEphemSpki, byte[] hostEphemSpki, string dtlsFpSha256)
	{
		return BuildSigningTranscript("session_approved", U8(1), Utf8(roomId), Utf8(sessionId), Utf8(challengeId), nonceH, nonceV, hostSpki, viewerSpki, viewerEphemSpki, hostEphemSpki, Utf8(dtlsFpSha256 ?? string.Empty));
	}

	public static byte[] SessionEnd(string sessionId, string reasonCode, ulong tsMs)
	{
		return BuildSigningTranscript("session_end", U8(1), Utf8(sessionId), Utf8(reasonCode), U64Be(tsMs));
	}

	public static byte[] SasV1(string roomId, byte[] nonceH, byte[] nonceV, byte[] hostSpki, byte[] viewerSpki)
	{
		return BuildSigningTranscript("sas_v1", Utf8(roomId), nonceH, nonceV, hostSpki, viewerSpki);
	}
}
