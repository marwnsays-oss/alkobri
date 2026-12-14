using System.Runtime.InteropServices;

namespace AlKobri.Host;

[StructLayout(LayoutKind.Explicit)]
public struct WinInputUnion
{
	[FieldOffset(0)]
	public MouseInputData Mi;

	[FieldOffset(0)]
	public KeybdInputData Ki;

	[FieldOffset(0)]
	public HardwareInputData Hi;
}
