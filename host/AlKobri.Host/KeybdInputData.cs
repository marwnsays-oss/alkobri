using System;

namespace AlKobri.Host;

public struct KeybdInputData
{
	public ushort WVk;

	public ushort WScan;

	public uint DwFlags;

	public uint Time;

	public IntPtr DwExtraInfo;
}
