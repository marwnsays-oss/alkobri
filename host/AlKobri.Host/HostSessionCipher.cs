using System;

namespace AlKobri.Host;

public sealed class HostSessionCipher : IDisposable
{
	public const int MaxWirePacketBytes = 524288;

	private const byte ProtoVersion = 1;

	private const byte DirH2V = 1;

	private const byte DirV2H = 2;

	private readonly object _sync = new object();

	private ManagedAes256Gcm _txGcm;

	private ManagedAes256Gcm _rxGcm;

	private readonly byte[] _txIvPrefix;

	private readonly byte[] _rxIvPrefix;

	private uint _txEpoch = 1u;

	private ulong _txSeq;

	private uint _rxCurrentEpoch = 1u;

	private bool _hasRxSeq;

	private ulong _rxMaxSeq;

	private ulong _rxWindow;

	public long LatePacketsAccepted;

	public long ReplaysDropped;

	private bool _disposed;

	public HostSessionCipher(byte[] sharedSecretZ, byte[] nonceH, byte[] nonceV, string sessionId)
	{
		byte[] array = new byte[32];
		Buffer.BlockCopy(nonceH, 0, array, 0, 16);
		Buffer.BlockCopy(nonceV, 0, array, 16, 16);
		byte[] array2 = HostCryptoPrimitives.HkdfSha256(sharedSecretZ, array, "alkobri-v1-h2v:" + sessionId, 36);
		byte[] array3 = HostCryptoPrimitives.HkdfSha256(sharedSecretZ, array, "alkobri-v1-v2h:" + sessionId, 36);
		byte[] array4 = new byte[32];
		_txIvPrefix = new byte[4];
		Buffer.BlockCopy(array2, 0, array4, 0, 32);
		Buffer.BlockCopy(array2, 32, _txIvPrefix, 0, 4);
		byte[] array5 = new byte[32];
		_rxIvPrefix = new byte[4];
		Buffer.BlockCopy(array3, 0, array5, 0, 32);
		Buffer.BlockCopy(array3, 32, _rxIvPrefix, 0, 4);
		_txGcm = new ManagedAes256Gcm(array4);
		_rxGcm = new ManagedAes256Gcm(array5);
		Array.Clear(array4, 0, 32);
		Array.Clear(array5, 0, 32);
		Array.Clear(array2, 0, 36);
		Array.Clear(array3, 0, 36);
	}

	public byte[] Seal(byte[] plaintext)
	{
		lock (_sync)
		{
			EnsureAlive();
			if (14 + plaintext.Length + 16 > 524288)
			{
				throw new ProtocolException("E_PAYLOAD_TOO_LARGE", "Outgoing packet exceeds 512 KiB");
			}
			if (_txSeq >= 281474976710655L)
			{
				throw new ProtocolException("E_HOST_STOPPED", "Sequence limit reached");
			}
			ulong v = _txSeq++;
			byte[] array = new byte[14]
			{
				1, 1, 0, 0, 0, 0, 0, 0, 0, 0,
				0, 0, 0, 0
			};
			WireFrameCodec.WriteU32Be(array, 2, _txEpoch);
			WireFrameCodec.WriteU64Be(array, 6, v);
			byte[] array2 = new byte[12];
			Buffer.BlockCopy(_txIvPrefix, 0, array2, 0, 4);
			WireFrameCodec.WriteU64Be(array2, 4, v);
			byte[] array3 = _txGcm.EncryptWithTag(array2, array, plaintext);
			byte[] array4 = new byte[14 + array3.Length];
			Buffer.BlockCopy(array, 0, array4, 0, 14);
			Buffer.BlockCopy(array3, 0, array4, 14, array3.Length);
			return array4;
		}
	}

	public byte[] Open(byte[] wire)
	{
		lock (_sync)
		{
			EnsureAlive();
			if (wire == null || wire.Length < 30 || wire.Length > 524288)
			{
				throw new ProtocolException("E_SIG_INVALID", "Invalid wire frame size");
			}
			if (wire[0] != 1)
			{
				throw new ProtocolException("E_PROTO_VERSION", "Unsupported wire version");
			}
			if (wire[1] != 2)
			{
				throw new ProtocolException("E_SIG_INVALID", "Unexpected direction");
			}
			uint num = WireFrameCodec.ReadU32Be(wire, 2);
			ulong num2 = WireFrameCodec.ReadU64Be(wire, 6);
			if (num < _rxCurrentEpoch)
			{
				throw new ProtocolException("E_STALE_EPOCH", "Packet from retired epoch");
			}
			if (_hasRxSeq && num2 <= _rxMaxSeq)
			{
				ulong num3 = _rxMaxSeq - num2;
				if (num3 >= 64)
				{
					ReplaysDropped++;
					throw new ProtocolException("E_REPLAY_DETECTED", "Packet too old for replay window");
				}
				if ((_rxWindow & (ulong)(1L << (int)num3)) != 0)
				{
					ReplaysDropped++;
					throw new ProtocolException("E_REPLAY_DETECTED", "Duplicate packet seq");
				}
			}
			byte[] array = new byte[14];
			Buffer.BlockCopy(wire, 0, array, 0, 14);
			byte[] array2 = new byte[12];
			Buffer.BlockCopy(_rxIvPrefix, 0, array2, 0, 4);
			WireFrameCodec.WriteU64Be(array2, 4, num2);
			byte[] result = _rxGcm.DecryptAndVerify(array2, array, wire, 14, wire.Length - 14);
			_rxCurrentEpoch = num;
			if (!_hasRxSeq)
			{
				_rxMaxSeq = num2;
				_rxWindow = 1uL;
				_hasRxSeq = true;
			}
			else if (num2 > _rxMaxSeq)
			{
				ulong num4 = num2 - _rxMaxSeq;
				_rxWindow = ((num4 >= 64) ? 1 : ((_rxWindow << (int)num4) | 1));
				_rxMaxSeq = num2;
			}
			else
			{
				_rxWindow |= (ulong)(1L << (int)(_rxMaxSeq - num2));
				LatePacketsAccepted++;
			}
			return result;
		}
	}

	private void EnsureAlive()
	{
		if (_disposed)
		{
			throw new ProtocolException("E_HOST_STOPPED", "Session cipher disposed");
		}
	}

	public void Dispose()
	{
		lock (_sync)
		{
			if (!_disposed)
			{
				_disposed = true;
				Array.Clear(_txIvPrefix, 0, _txIvPrefix.Length);
				Array.Clear(_rxIvPrefix, 0, _rxIvPrefix.Length);
				if (_txGcm != null)
				{
					_txGcm.Dispose();
					_txGcm = null;
				}
				if (_rxGcm != null)
				{
					_rxGcm.Dispose();
					_rxGcm = null;
				}
			}
		}
	}
}
