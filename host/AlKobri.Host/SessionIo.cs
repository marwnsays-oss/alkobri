using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace AlKobri.Host;

public sealed class SessionIo : IDisposable
{
	public const long MaxBulkBytes = 2097152L;

	public const long CongestedBytes = 786432L;

	private const int MaxCursorBacklog = 8;

	private const int MaxPendingCommands = 256;

	private readonly ITransportChannel _transport;

	private readonly HostSessionCipher _cipher;

	private readonly Action<byte[]> _commandHandler;

	private readonly object _lock = new object();

	private readonly Queue<byte[]> _control = new Queue<byte[]>();

	private readonly Queue<byte[]> _bulk = new Queue<byte[]>();

	private readonly AutoResetEvent _signal = new AutoResetEvent(initialState: false);

	private readonly BlockingCollection<byte[]> _commands = new BlockingCollection<byte[]>(256);

	private readonly Thread _writer;

	private readonly Thread _worker;

	private long _bulkBytes;

	private volatile bool _stop;

	private long _sendStartTick;

	public long DroppedBulk;

	public long DroppedCommands;

	public long SendErrors;

	public long SentPackets;

	public long BulkBytes
	{
		get
		{
			lock (_lock)
			{
				return _bulkBytes;
			}
		}
	}

	public bool Congested
	{
		get
		{
			lock (_lock)
			{
				return _bulkBytes > 786432;
			}
		}
	}

	public long SendStalledMs
	{
		get
		{
			long num = Interlocked.Read(ref _sendStartTick);
			if (num == 0)
			{
				return 0L;
			}
			return (uint)(Environment.TickCount - (int)num);
		}
	}

	public SessionIo(ITransportChannel transport, HostSessionCipher cipher, Action<byte[]> commandHandler)
	{
		_transport = transport;
		_cipher = cipher;
		_commandHandler = commandHandler;
		_writer = new Thread(WriterLoop);
		_writer.IsBackground = true;
		_writer.Name = "alkobri-writer";
		_writer.Start();
		_worker = new Thread(CommandLoop);
		_worker.IsBackground = true;
		_worker.Name = "alkobri-commands";
		_worker.Start();
	}

	public void EnqueueControl(byte[] plain)
	{
		if (!_stop && plain != null)
		{
			lock (_lock)
			{
				_control.Enqueue(plain);
			}
			_signal.Set();
		}
	}

	public void EnqueueCursor(byte[] plain)
	{
		if (_stop || plain == null)
		{
			return;
		}
		lock (_lock)
		{
			if (_control.Count > 8)
			{
				return;
			}
			_control.Enqueue(plain);
		}
		_signal.Set();
	}

	public bool EnqueueBulk(byte[] plain, bool force)
	{
		if (_stop || plain == null)
		{
			return true;
		}
		lock (_lock)
		{
			if (!force && _bulkBytes + plain.Length > 2097152)
			{
				DroppedBulk++;
				return false;
			}
			_bulk.Enqueue(plain);
			_bulkBytes += plain.Length;
		}
		_signal.Set();
		return true;
	}

	public void EnqueueCommand(byte[] plain)
	{
		if (!_stop && plain != null)
		{
			bool flag = false;
			try
			{
				flag = _commands.TryAdd(plain);
			}
			catch
			{
				flag = false;
			}
			if (!flag)
			{
				Interlocked.Increment(ref DroppedCommands);
			}
		}
	}

	private void WriterLoop()
	{
		while (!_stop)
		{
			byte[] array = null;
			lock (_lock)
			{
				if (_control.Count > 0)
				{
					array = _control.Dequeue();
				}
				else if (_bulk.Count > 0)
				{
					array = _bulk.Dequeue();
					_bulkBytes -= array.Length;
				}
			}
			if (array == null)
			{
				_signal.WaitOne(200);
				continue;
			}
			try
			{
				byte[] payload = _cipher.Seal(array);
				int tickCount = Environment.TickCount;
				Interlocked.Exchange(ref _sendStartTick, (tickCount == 0) ? 1 : ((uint)tickCount));
				_transport.SendBinaryAsync(payload).GetAwaiter().GetResult();
				Interlocked.Increment(ref SentPackets);
			}
			catch (Exception)
			{
				Interlocked.Increment(ref SendErrors);
				if (_stop)
				{
					break;
				}
				Thread.Sleep(20);
			}
			finally
			{
				Interlocked.Exchange(ref _sendStartTick, 0L);
			}
		}
	}

	private void CommandLoop()
	{
		while (!_stop)
		{
			byte[] item = null;
			try
			{
				if (!_commands.TryTake(out item, 250))
				{
					continue;
				}
			}
			catch (Exception)
			{
				break;
			}
			try
			{
				_commandHandler(item);
			}
			catch (Exception)
			{
				Interlocked.Increment(ref SendErrors);
			}
		}
	}

	public void Dispose()
	{
		_stop = true;
		_signal.Set();
		try
		{
			_commands.CompleteAdding();
		}
		catch
		{
		}
	}
}
