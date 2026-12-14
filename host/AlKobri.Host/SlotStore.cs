using System;
using System.IO.MemoryMappedFiles;

namespace AlKobri.Host;

public sealed class SlotStore : IDisposable
{
	private readonly MemoryMappedViewAccessor _view;

	private readonly byte[] _buf;

	public SlotStore(MemoryMappedViewAccessor view, byte[] buf)
	{
		_view = view;
		_buf = buf;
	}

	public int ReadInt32(int o)
	{
		if (_view == null)
		{
			return BitConverter.ToInt32(_buf, o);
		}
		return _view.ReadInt32(o);
	}

	public long ReadInt64(int o)
	{
		if (_view == null)
		{
			return BitConverter.ToInt64(_buf, o);
		}
		return _view.ReadInt64(o);
	}

	public uint ReadUInt32(int o)
	{
		if (_view == null)
		{
			return BitConverter.ToUInt32(_buf, o);
		}
		return _view.ReadUInt32(o);
	}

	public ushort ReadUInt16(int o)
	{
		if (_view == null)
		{
			return BitConverter.ToUInt16(_buf, o);
		}
		return _view.ReadUInt16(o);
	}

	private void Put(int o, byte[] b)
	{
		Buffer.BlockCopy(b, 0, _buf, o, b.Length);
	}

	public void Write(int o, int v)
	{
		if (_view != null)
		{
			_view.Write(o, v);
		}
		else
		{
			Put(o, BitConverter.GetBytes(v));
		}
	}

	public void Write(int o, uint v)
	{
		if (_view != null)
		{
			_view.Write(o, v);
		}
		else
		{
			Put(o, BitConverter.GetBytes(v));
		}
	}

	public void Write(int o, long v)
	{
		if (_view != null)
		{
			_view.Write(o, v);
		}
		else
		{
			Put(o, BitConverter.GetBytes(v));
		}
	}

	public void Write(int o, ushort v)
	{
		if (_view != null)
		{
			_view.Write(o, v);
		}
		else
		{
			Put(o, BitConverter.GetBytes(v));
		}
	}

	public void Dispose()
	{
		if (_view != null)
		{
			_view.Dispose();
		}
	}
}
