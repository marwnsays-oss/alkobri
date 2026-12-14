using System;

namespace AlKobri.Host;

public struct MouseInputData
{
	public int Dx;

	public int Dy;

	public uint MouseData;

	public uint DwFlags;

	public uint Time;

	public IntPtr DwExtraInfo;
}
