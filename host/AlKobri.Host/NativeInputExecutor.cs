using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;

namespace AlKobri.Host;

public sealed class NativeInputExecutor : IDisposable
{
	private struct KeySpec
	{
		public ushort Vk;

		public ushort Scan;

		public bool Extended;

		public KeySpec(ushort vk, ushort scan, bool ext)
		{
			Vk = vk;
			Scan = scan;
			Extended = ext;
		}
	}

	public const uint InputMouse = 0u;

	public const uint InputKeyboard = 1u;

	public const uint KeyExtended = 1u;

	public const uint KeyUp = 2u;

	public const uint KeyUnicode = 4u;

	public const uint MouseMove = 1u;

	public const uint MouseLeftDown = 2u;

	public const uint MouseLeftUp = 4u;

	public const uint MouseRightDown = 8u;

	public const uint MouseRightUp = 16u;

	public const uint MouseMiddleDown = 32u;

	public const uint MouseMiddleUp = 64u;

	public const uint MouseWheel = 2048u;

	public const uint MouseHWheel = 4096u;

	public const uint MouseVirtualDesk = 16384u;

	public const uint MouseAbsolute = 32768u;

	public const uint MouseAbsVirtualMove = 49153u;

	public const byte AckOk = 0;

	public const byte AckOutOfBounds = 1;

	public const byte AckRateLimited = 2;

	public const byte AckBlockedByUipi = 3;

	public const byte AckDesktopUnavailable = 4;

	public const byte AckPartialRolledBack = 5;

	public const byte AckPartialReleasePending = 6;

	public const byte AckHoldStateError = 7;

	public const byte AckHoldExpired = 8;

	private const int MaxSlots = 16;

	private const int SlotSizeBytes = 24;

	private const uint ProcessQueryLimitedInformation = 4096u;

	private const uint TokenQueryAccess = 8u;

	private const int TokenIntegrityLevelInfo = 25;

	private const int MaxBatchSteps = 96;

	private const int MaxBatchStepWaitMs = 2000;

	private const int MaxBatchTotalWaitMs = 6000;

	private const long BatchButtonLeaseMs = 3000L;

	public static long HoldLeaseMs = 5000L;

	public static long HoldMaxMs = 30000L;

	private readonly Func<WinInputStruct[], uint> _sendFn;

	private readonly Func<bool> _desktopCheckFn;

	private MemoryMappedFile _mmf;

	private SlotStore _accessor;

	private readonly string _mapName;

	private readonly object _gate = new object();

	private volatile bool _inputStopped = true;

	private bool _holdActive;

	private string _holdButton = "left";

	private long _holdBeginMs;

	private long _holdRenewMs;

	private int _holdSlot = -1;

	public string SharedMapName => _mapName;

	public bool InputStopped => _inputStopped;

	[DllImport("user32.dll", SetLastError = true)]
	private static extern uint SendInput(uint nInputs, [In] WinInputStruct[] pInputs, int cbSize);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern IntPtr OpenInputDesktop(uint dwFlags, bool fInherit, uint dwDesiredAccess);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool CloseDesktop(IntPtr hDesktop);

	[DllImport("user32.dll")]
	private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

	[DllImport("user32.dll")]
	private static extern bool SetProcessDPIAware();

	[DllImport("user32.dll")]
	private static extern IntPtr GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

	[DllImport("kernel32.dll")]
	private static extern IntPtr GetCurrentProcess();

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool CloseHandle(IntPtr hObject);

	[DllImport("advapi32.dll", SetLastError = true)]
	private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

	[DllImport("advapi32.dll", SetLastError = true)]
	private static extern bool GetTokenInformation(IntPtr TokenHandle, int TokenInformationClass, IntPtr TokenInformation, uint TokenInformationLength, out uint ReturnLength);

	[DllImport("advapi32.dll")]
	private static extern IntPtr GetSidSubAuthorityCount(IntPtr pSid);

	[DllImport("advapi32.dll")]
	private static extern IntPtr GetSidSubAuthority(IntPtr pSid, int nSubAuthority);

	private static int QueryProcessIntegrityLevel(IntPtr hProcess, bool own)
	{
		IntPtr TokenHandle = IntPtr.Zero;
		try
		{
			if (!OpenProcessToken(hProcess, 8u, out TokenHandle))
			{
				return own ? (-1) : 12288;
			}
			uint ReturnLength = 0u;
			GetTokenInformation(TokenHandle, 25, IntPtr.Zero, 0u, out ReturnLength);
			if (ReturnLength < 8 || ReturnLength > 1024)
			{
				return -1;
			}
			IntPtr intPtr = Marshal.AllocHGlobal((int)ReturnLength);
			try
			{
				if (!GetTokenInformation(TokenHandle, 25, intPtr, ReturnLength, out var _))
				{
					return -1;
				}
				IntPtr intPtr2 = Marshal.ReadIntPtr(intPtr);
				if (intPtr2 == IntPtr.Zero)
				{
					return -1;
				}
				int num = Marshal.ReadByte(GetSidSubAuthorityCount(intPtr2));
				if (num < 1)
				{
					return -1;
				}
				return Marshal.ReadInt32(GetSidSubAuthority(intPtr2, num - 1));
			}
			finally
			{
				Marshal.FreeHGlobal(intPtr);
			}
		}
		catch
		{
			return -1;
		}
		finally
		{
			if (TokenHandle != IntPtr.Zero)
			{
				CloseHandle(TokenHandle);
			}
		}
	}

	private static bool ForegroundOutranksUs()
	{
		IntPtr intPtr = IntPtr.Zero;
		try
		{
			IntPtr foregroundWindow = GetForegroundWindow();
			if (foregroundWindow == IntPtr.Zero)
			{
				return false;
			}
			GetWindowThreadProcessId(foregroundWindow, out var lpdwProcessId);
			if (lpdwProcessId == 0)
			{
				return false;
			}
			intPtr = OpenProcess(4096u, bInheritHandle: false, lpdwProcessId);
			if (intPtr == IntPtr.Zero)
			{
				return false;
			}
			int num = QueryProcessIntegrityLevel(GetCurrentProcess(), own: true);
			if (num < 0)
			{
				return false;
			}
			int num2 = QueryProcessIntegrityLevel(intPtr, own: false);
			if (num2 < 0)
			{
				return false;
			}
			return num2 > num;
		}
		catch
		{
			return false;
		}
		finally
		{
			if (intPtr != IntPtr.Zero)
			{
				CloseHandle(intPtr);
			}
		}
	}

	public NativeInputExecutor(string sharedMapName, Func<WinInputStruct[], uint> customSender, Func<bool> customDesktopCheck)
	{
		_mapName = sharedMapName;
		if (!string.IsNullOrEmpty(sharedMapName))
		{
			_mmf = MemoryMappedFile.CreateOrOpen(sharedMapName, 384L);
			_accessor = new SlotStore(_mmf.CreateViewAccessor(0L, 384L), null);
		}
		else
		{
			_accessor = new SlotStore(null, new byte[384]);
		}
		_sendFn = customSender ?? new Func<WinInputStruct[], uint>(SendViaWin32);
		_desktopCheckFn = customDesktopCheck ?? new Func<bool>(IsInputDesktopAvailable);
	}

	public static void EnablePerMonitorDpiAwareness()
	{
		try
		{
			if (SetProcessDpiAwarenessContext(new IntPtr(-4)))
			{
				return;
			}
		}
		catch
		{
		}
		try
		{
			SetProcessDPIAware();
		}
		catch
		{
		}
	}

	public static void MapPixelToVirtualDeskNormalized(int px, int py, Rectangle captureBounds, Rectangle virtualScreenBounds, out int normDx, out int normDy)
	{
		if (virtualScreenBounds.Width <= 0 || virtualScreenBounds.Height <= 0)
		{
			throw new ArgumentException("Invalid virtual screen bounds");
		}
		long num = (long)captureBounds.Left + (long)px;
		long num2 = (long)captureBounds.Top + (long)py;
		long num3 = num - virtualScreenBounds.Left;
		long num4 = num2 - virtualScreenBounds.Top;
		long num5 = (65536 + 2L * (long)virtualScreenBounds.Width - 1) / (2L * (long)virtualScreenBounds.Width);
		long num6 = (65536 + 2L * (long)virtualScreenBounds.Height - 1) / (2L * (long)virtualScreenBounds.Height);
		long num7 = num3 * 65536 / virtualScreenBounds.Width + num5;
		long num8 = num4 * 65536 / virtualScreenBounds.Height + num6;
		if (num7 < 0)
		{
			num7 = 0L;
		}
		else if (num7 > 65535)
		{
			num7 = 65535L;
		}
		if (num8 < 0)
		{
			num8 = 0L;
		}
		else if (num8 > 65535)
		{
			num8 = 65535L;
		}
		normDx = (int)num7;
		normDy = (int)num8;
	}

	public void ResumeInput()
	{
		lock (_gate)
		{
			_inputStopped = false;
		}
	}

	public void StopInput()
	{
		lock (_gate)
		{
			_inputStopped = true;
			FlushPendingReleases();
		}
	}

	public InputExecutionResult ExecuteCommand(Dictionary<string, object> cmd, Rectangle captureBounds, Rectangle virtualBounds)
	{
		lock (_gate)
		{
			if (_inputStopped)
			{
				InputExecutionResult inputExecutionResult = new InputExecutionResult();
				inputExecutionResult.AckStatus = 4;
				inputExecutionResult.InsertedCount = 0;
				inputExecutionResult.ExpectedCount = 0;
				inputExecutionResult.GeneratedBatch = new WinInputStruct[0];
				return inputExecutionResult;
			}
			if (ForegroundOutranksUs())
			{
				InputExecutionResult inputExecutionResult2 = new InputExecutionResult();
				inputExecutionResult2.AckStatus = 3;
				inputExecutionResult2.InsertedCount = 0;
				inputExecutionResult2.ExpectedCount = 0;
				inputExecutionResult2.GeneratedBatch = new WinInputStruct[0];
				return inputExecutionResult2;
			}
			return ExecuteCommandCore(cmd, captureBounds, virtualBounds);
		}
	}

	private static long NowMs()
	{
		return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
	}

	private static InputExecutionResult HoldResult(byte status, ushort inserted, ushort expected)
	{
		InputExecutionResult inputExecutionResult = new InputExecutionResult();
		inputExecutionResult.AckStatus = status;
		inputExecutionResult.InsertedCount = inserted;
		inputExecutionResult.ExpectedCount = expected;
		inputExecutionResult.GeneratedBatch = new WinInputStruct[0];
		return inputExecutionResult;
	}

	private WinInputStruct HoldReleaseEvent()
	{
		return MakeMouseEvent(0, 0, 0u, (_holdButton == "right") ? 16u : 4u);
	}

	private bool ReleaseHoldLocked()
	{
		if (!_holdActive)
		{
			return true;
		}
		uint num = _sendFn(new WinInputStruct[1] { HoldReleaseEvent() });
		if (num != 1)
		{
			return false;
		}
		ClearSlots((_holdSlot >= 0) ? new List<int> { _holdSlot } : new List<int>());
		_holdSlot = -1;
		_holdActive = false;
		return true;
	}

	private bool TickHoldLocked()
	{
		if (!_holdActive)
		{
			return false;
		}
		long num = NowMs();
		if (num - _holdRenewMs >= HoldLeaseMs || num - _holdBeginMs >= HoldMaxMs)
		{
			ReleaseHoldLocked();
			return true;
		}
		return false;
	}

	private void TouchHoldSlot(long expiresAtMs)
	{
		if (_accessor != null && _holdSlot >= 0)
		{
			_accessor.Write(_holdSlot * 24 + 16, expiresAtMs);
		}
	}

	private InputExecutionResult ExecuteHoldLocked(string op, Dictionary<string, object> cmd, Rectangle captureBounds, Rectangle virtualBounds, bool expired)
	{
		long num = NowMs();
		if (op == "mouse_hold_begin")
		{
			if (_holdActive)
			{
				return HoldResult(7, 0, 0);
			}
			string str = GetStr(cmd, "button");
			if (str != "left" && str != "right")
			{
				return OutOfBoundsResult();
			}
			int num2 = GetInt(cmd, "x", -1);
			int num3 = GetInt(cmd, "y", -1);
			if (!InBounds(num2, num3, captureBounds))
			{
				return OutOfBoundsResult();
			}
			MapPixelToVirtualDeskNormalized(num2, num3, captureBounds, virtualBounds, out var normDx, out var normDy);
			_holdButton = str;
			WinInputStruct[] array = new WinInputStruct[2]
			{
				MakeMouseEvent(normDx, normDy, 0u, 49153u),
				MakeMouseEvent(normDx, normDy, 0u, (str == "right") ? 8u : 2u)
			};
			_holdSlot = WriteSlot(HoldReleaseEvent(), num + HoldLeaseMs);
			uint num4 = _sendFn(array);
			if (num4 == (uint)array.Length)
			{
				_holdActive = true;
				_holdBeginMs = num;
				_holdRenewMs = num;
				return HoldResult(0, (ushort)num4, (ushort)array.Length);
			}
			ClearSlots((_holdSlot >= 0) ? new List<int> { _holdSlot } : new List<int>());
			_holdSlot = -1;
			return HoldResult((byte)((num4 != 0) ? 5 : (_desktopCheckFn() ? 3 : 4)), (ushort)num4, (ushort)array.Length);
		}
		if (!_holdActive)
		{
			return HoldResult((byte)(expired ? 8 : 7), 0, 0);
		}
		if (op == "mouse_hold_renew")
		{
			_holdRenewMs = num;
			TouchHoldSlot(num + HoldLeaseMs);
			return HoldResult(0, 0, 0);
		}
		if (op == "mouse_hold_move")
		{
			int num5 = GetInt(cmd, "x", -1);
			int num6 = GetInt(cmd, "y", -1);
			if (!InBounds(num5, num6, captureBounds))
			{
				return OutOfBoundsResult();
			}
			MapPixelToVirtualDeskNormalized(num5, num6, captureBounds, virtualBounds, out var normDx2, out var normDy2);
			uint num7 = _sendFn(new WinInputStruct[1] { MakeMouseEvent(normDx2, normDy2, 0u, 49153u) });
			if (num7 != 1)
			{
				return HoldResult(4, (ushort)num7, 1);
			}
			_holdRenewMs = num;
			TouchHoldSlot(num + HoldLeaseMs);
			return HoldResult(0, 1, 1);
		}
		if (cmd.ContainsKey("x"))
		{
			int num8 = GetInt(cmd, "x", -1);
			int num9 = GetInt(cmd, "y", -1);
			if (!InBounds(num8, num9, captureBounds))
			{
				return OutOfBoundsResult();
			}
			MapPixelToVirtualDeskNormalized(num8, num9, captureBounds, virtualBounds, out var normDx3, out var normDy3);
			_sendFn(new WinInputStruct[1] { MakeMouseEvent(normDx3, normDy3, 0u, 49153u) });
		}
		return HoldResult((byte)((!ReleaseHoldLocked()) ? 6 : 0), 0, 0);
	}

	private InputExecutionResult ExecuteCommandCore(Dictionary<string, object> cmd, Rectangle captureBounds, Rectangle virtualBounds)
	{
		string str = GetStr(cmd, "op");
		bool expired = TickHoldLocked();
		if (str != null && str.StartsWith("mouse_hold_"))
		{
			return ExecuteHoldLocked(str, cmd, captureBounds, virtualBounds, expired);
		}
		if (_holdActive && str != "request_keyframe")
		{
			return HoldResult(7, 0, 0);
		}
		if (str == "input_batch")
		{
			return ExecuteInputBatchLocked(cmd, captureBounds, virtualBounds);
		}
		List<WinInputStruct> list = new List<WinInputStruct>();
		long leaseMs = 300L;
		switch (str)
		{
		case "mouse_move":
		{
			int num11 = GetInt(cmd, "x", -1);
			int num12 = GetInt(cmd, "y", -1);
			if (!InBounds(num11, num12, captureBounds))
			{
				return OutOfBoundsResult();
			}
			MapPixelToVirtualDeskNormalized(num11, num12, captureBounds, virtualBounds, out var normDx5, out var normDy5);
			list.Add(MakeMouseEvent(normDx5, normDy5, 0u, 49153u));
			break;
		}
		case "mouse_click":
		{
			int num13 = GetInt(cmd, "x", -1);
			int num14 = GetInt(cmd, "y", -1);
			if (!InBounds(num13, num14, captureBounds))
			{
				return OutOfBoundsResult();
			}
			MapPixelToVirtualDeskNormalized(num13, num14, captureBounds, virtualBounds, out var normDx6, out var normDy6);
			string str4 = GetStr(cmd, "button");
			int num15 = ((GetInt(cmd, "count", 1) != 2) ? 1 : 2);
			uint flags3 = ((str4 == "right") ? 8u : ((str4 == "middle") ? 32u : 2u));
			uint flags4 = ((str4 == "right") ? 16u : ((str4 == "middle") ? 64u : 4u));
			List<KeySpec> list2 = ParseMods(cmd);
			for (int l = 0; l < list2.Count; l++)
			{
				list.Add(MakeKeyEvent(list2[l], isUp: false));
			}
			list.Add(MakeMouseEvent(normDx6, normDy6, 0u, 49153u));
			for (int m = 0; m < num15; m++)
			{
				list.Add(MakeMouseEvent(normDx6, normDy6, 0u, flags3));
				list.Add(MakeMouseEvent(normDx6, normDy6, 0u, flags4));
			}
			for (int num16 = list2.Count - 1; num16 >= 0; num16--)
			{
				list.Add(MakeKeyEvent(list2[num16], isUp: true));
			}
			break;
		}
		case "mouse_drag":
		{
			leaseMs = 2000L;
			int num5 = GetInt(cmd, "from_x", -1);
			int num6 = GetInt(cmd, "from_y", -1);
			int num7 = GetInt(cmd, "to_x", -1);
			int num8 = GetInt(cmd, "to_y", -1);
			int num9 = GetInt(cmd, "duration_ms", 250);
			if (!InBounds(num5, num6, captureBounds) || !InBounds(num7, num8, captureBounds))
			{
				return OutOfBoundsResult();
			}
			if (num9 < 50)
			{
				num9 = 50;
			}
			else if (num9 > 1500)
			{
				num9 = 1500;
			}
			string str3 = GetStr(cmd, "button");
			uint flags = ((str3 == "right") ? 8u : 2u);
			uint flags2 = ((str3 == "right") ? 16u : 4u);
			MapPixelToVirtualDeskNormalized(num5, num6, captureBounds, virtualBounds, out var normDx2, out var normDy2);
			MapPixelToVirtualDeskNormalized(num7, num8, captureBounds, virtualBounds, out var normDx3, out var normDy3);
			int num10 = Math.Max(2, Math.Min(16, num9 / 40));
			list.Add(MakeMouseEvent(normDx2, normDy2, 0u, 49153u));
			list.Add(MakeMouseEvent(normDx2, normDy2, 0u, flags));
			for (int j = 1; j <= num10; j++)
			{
				int px = num5 + (num7 - num5) * j / num10;
				int py = num6 + (num8 - num6) * j / num10;
				MapPixelToVirtualDeskNormalized(px, py, captureBounds, virtualBounds, out var normDx4, out var normDy4);
				list.Add(MakeMouseEvent(normDx4, normDy4, 0u, 49153u));
			}
			list.Add(MakeMouseEvent(normDx3, normDy3, 0u, flags2));
			break;
		}
		case "mouse_wheel":
		{
			int num = GetInt(cmd, "x", -1);
			int num2 = GetInt(cmd, "y", -1);
			if (!InBounds(num, num2, captureBounds))
			{
				return OutOfBoundsResult();
			}
			MapPixelToVirtualDeskNormalized(num, num2, captureBounds, virtualBounds, out var normDx, out var normDy);
			int num3 = GetInt(cmd, "dy", 0);
			int num4 = GetInt(cmd, "dx", 0);
			list.Add(MakeMouseEvent(normDx, normDy, 0u, 49153u));
			if (num3 != 0)
			{
				list.Add(MakeMouseEvent(normDx, normDy, (uint)num3, 2048u));
			}
			if (num4 != 0)
			{
				list.Add(MakeMouseEvent(normDx, normDy, (uint)num4, 4096u));
			}
			break;
		}
		case "key_chord":
		{
			string str5 = GetStr(cmd, "key");
			if (!TryMapKeyCode(str5, out var spec))
			{
				return OutOfBoundsResult();
			}
			List<KeySpec> list3 = ParseMods(cmd);
			for (int n = 0; n < list3.Count; n++)
			{
				list.Add(MakeKeyEvent(list3[n], isUp: false));
			}
			list.Add(MakeKeyEvent(spec, isUp: false));
			list.Add(MakeKeyEvent(spec, isUp: true));
			for (int num17 = list3.Count - 1; num17 >= 0; num17--)
			{
				list.Add(MakeKeyEvent(list3[num17], isUp: true));
			}
			break;
		}
		case "text_type":
		{
			string str2 = GetStr(cmd, "text");
			if (string.IsNullOrEmpty(str2) || str2.Length > 512)
			{
				return OutOfBoundsResult();
			}
			foreach (char c in str2)
			{
				switch (c)
				{
				case '\n':
				{
					KeySpec k2 = new KeySpec(13, 28, ext: false);
					list.Add(MakeKeyEvent(k2, isUp: false));
					list.Add(MakeKeyEvent(k2, isUp: true));
					break;
				}
				case '\t':
				{
					KeySpec k = new KeySpec(9, 15, ext: false);
					list.Add(MakeKeyEvent(k, isUp: false));
					list.Add(MakeKeyEvent(k, isUp: true));
					break;
				}
				default:
					list.Add(MakeUnicodeEvent(c, isUp: false));
					list.Add(MakeUnicodeEvent(c, isUp: true));
					break;
				case '\r':
					break;
				}
			}
			break;
		}
		}
		WinInputStruct[] batch = list.ToArray();
		return DispatchCheckedBatch(batch, leaseMs);
	}

	private static bool GetBool(Dictionary<string, object> d, string k)
	{
		if (!d.TryGetValue(k, out var value) || value == null)
		{
			return false;
		}
		if (value is bool)
		{
			return (bool)value;
		}
		return Convert.ToString(value) == "true";
	}

	private InputExecutionResult ExecuteInputBatchLocked(Dictionary<string, object> cmd, Rectangle captureBounds, Rectangle virtualBounds)
	{
		if (!cmd.TryGetValue("steps", out var value) || value == null)
		{
			return OutOfBoundsResult();
		}
		if (!(value is IList { Count: not 0, Count: <=96 } list))
		{
			return OutOfBoundsResult();
		}
		int num = 0;
		Dictionary<string, bool> dictionary = new Dictionary<string, bool>();
		foreach (object item in list)
		{
			if (!(item is Dictionary<string, object> d))
			{
				return OutOfBoundsResult();
			}
			string str = GetStr(d, "op");
			switch (str)
			{
			case "wait":
			{
				int num2 = GetInt(d, "ms", 0);
				if (num2 < 0 || num2 > 2000)
				{
					return OutOfBoundsResult();
				}
				num += num2;
				continue;
			}
			case "mouse_button":
			{
				string str2 = GetStr(d, "button");
				if (str2 != "left" && str2 != "right")
				{
					return OutOfBoundsResult();
				}
				if (GetBool(d, "down"))
				{
					if (dictionary.ContainsKey(str2))
					{
						return OutOfBoundsResult();
					}
					dictionary[str2] = true;
				}
				else
				{
					if (!dictionary.ContainsKey(str2))
					{
						return OutOfBoundsResult();
					}
					dictionary.Remove(str2);
				}
				continue;
			}
			default:
				if (!str.StartsWith("mouse_hold_"))
				{
					continue;
				}
				break;
			case "input_batch":
			case null:
				break;
			}
			return OutOfBoundsResult();
		}
		if (num > 6000 || dictionary.Count != 0)
		{
			return OutOfBoundsResult();
		}
		int num3 = 0;
		int num4 = 0;
		HashSet<string> pressedNow = new HashSet<string>();
		foreach (object item2 in list)
		{
			Dictionary<string, object> dictionary2 = (Dictionary<string, object>)item2;
			string str3 = GetStr(dictionary2, "op");
			if (str3 == "wait")
			{
				Thread.Sleep(GetInt(dictionary2, "ms", 0));
				continue;
			}
			InputExecutionResult inputExecutionResult = ((!(str3 == "mouse_button")) ? ExecuteCommandCore(dictionary2, captureBounds, virtualBounds) : ExecuteMouseButtonLocked(dictionary2, captureBounds, virtualBounds, pressedNow));
			num3 += inputExecutionResult.InsertedCount;
			num4 += inputExecutionResult.ExpectedCount;
			if (inputExecutionResult.AckStatus == 0)
			{
				continue;
			}
			ForceReleaseButtonsLocked(pressedNow);
			InputExecutionResult inputExecutionResult2 = new InputExecutionResult();
			inputExecutionResult2.AckStatus = inputExecutionResult.AckStatus;
			inputExecutionResult2.InsertedCount = (ushort)num3;
			inputExecutionResult2.ExpectedCount = (ushort)num4;
			inputExecutionResult2.GeneratedBatch = new WinInputStruct[0];
			return inputExecutionResult2;
		}
		ForceReleaseButtonsLocked(pressedNow);
		InputExecutionResult inputExecutionResult3 = new InputExecutionResult();
		inputExecutionResult3.AckStatus = 0;
		inputExecutionResult3.InsertedCount = (ushort)num3;
		inputExecutionResult3.ExpectedCount = (ushort)num4;
		inputExecutionResult3.GeneratedBatch = new WinInputStruct[0];
		return inputExecutionResult3;
	}

	private InputExecutionResult ExecuteMouseButtonLocked(Dictionary<string, object> step, Rectangle captureBounds, Rectangle virtualBounds, HashSet<string> pressedNow)
	{
		string str = GetStr(step, "button");
		bool flag = GetBool(step, "down");
		List<WinInputStruct> list = new List<WinInputStruct>();
		if (step.TryGetValue("x", out var value) && value != null)
		{
			int num = GetInt(step, "x", -1);
			int num2 = GetInt(step, "y", -1);
			if (!InBounds(num, num2, captureBounds))
			{
				return OutOfBoundsResult();
			}
			MapPixelToVirtualDeskNormalized(num, num2, captureBounds, virtualBounds, out var normDx, out var normDy);
			list.Add(MakeMouseEvent(normDx, normDy, 0u, 49153u));
		}
		uint flags = ((!(str == "right")) ? (flag ? 2u : 4u) : (flag ? 8u : 16u));
		list.Add(MakeMouseEvent(0, 0, 0u, flags));
		InputExecutionResult inputExecutionResult = DispatchCheckedBatch(list.ToArray(), 3000L);
		if (inputExecutionResult.AckStatus == 0)
		{
			if (flag)
			{
				pressedNow.Add(str);
			}
			else
			{
				pressedNow.Remove(str);
			}
		}
		return inputExecutionResult;
	}

	private void ForceReleaseButtonsLocked(HashSet<string> pressedNow)
	{
		if (pressedNow.Count == 0)
		{
			return;
		}
		List<WinInputStruct> list = new List<WinInputStruct>();
		foreach (string item in pressedNow)
		{
			list.Add(MakeMouseEvent(0, 0, 0u, (item == "right") ? 16u : 4u));
		}
		_sendFn(list.ToArray());
		pressedNow.Clear();
	}

	public InputExecutionResult DispatchCheckedBatch(WinInputStruct[] batch, long leaseMs)
	{
		if (batch == null || batch.Length == 0)
		{
			InputExecutionResult inputExecutionResult = new InputExecutionResult();
			inputExecutionResult.AckStatus = 0;
			inputExecutionResult.InsertedCount = 0;
			inputExecutionResult.ExpectedCount = 0;
			inputExecutionResult.GeneratedBatch = new WinInputStruct[0];
			return inputExecutionResult;
		}
		long expiresAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + leaseMs;
		List<int> indices = PreRegisterDownEvents(batch, expiresAtMs);
		uint num = _sendFn(batch);
		ushort expectedCount = (ushort)batch.Length;
		if (num == batch.Length)
		{
			ClearSlots(indices);
			InputExecutionResult inputExecutionResult2 = new InputExecutionResult();
			inputExecutionResult2.AckStatus = 0;
			inputExecutionResult2.InsertedCount = (ushort)num;
			inputExecutionResult2.ExpectedCount = expectedCount;
			inputExecutionResult2.GeneratedBatch = batch;
			return inputExecutionResult2;
		}
		if (num == 0)
		{
			ClearSlots(indices);
			byte ackStatus = (byte)(_desktopCheckFn() ? 3 : 4);
			InputExecutionResult inputExecutionResult3 = new InputExecutionResult();
			inputExecutionResult3.AckStatus = ackStatus;
			inputExecutionResult3.InsertedCount = 0;
			inputExecutionResult3.ExpectedCount = expectedCount;
			inputExecutionResult3.GeneratedBatch = batch;
			return inputExecutionResult3;
		}
		ClearSlots(indices);
		WinInputStruct[] array = ComputeUnbalancedReleases(batch, (int)num);
		if (array.Length == 0)
		{
			InputExecutionResult inputExecutionResult4 = new InputExecutionResult();
			inputExecutionResult4.AckStatus = 5;
			inputExecutionResult4.InsertedCount = (ushort)num;
			inputExecutionResult4.ExpectedCount = expectedCount;
			inputExecutionResult4.GeneratedBatch = batch;
			return inputExecutionResult4;
		}
		uint num2 = _sendFn(array);
		if (num2 == array.Length)
		{
			InputExecutionResult inputExecutionResult5 = new InputExecutionResult();
			inputExecutionResult5.AckStatus = 5;
			inputExecutionResult5.InsertedCount = (ushort)num;
			inputExecutionResult5.ExpectedCount = expectedCount;
			inputExecutionResult5.GeneratedBatch = batch;
			return inputExecutionResult5;
		}
		long expiresAtMs2 = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		for (int i = (int)num2; i < array.Length; i++)
		{
			WriteSlot(array[i], expiresAtMs2);
		}
		InputExecutionResult inputExecutionResult6 = new InputExecutionResult();
		inputExecutionResult6.AckStatus = 6;
		inputExecutionResult6.InsertedCount = (ushort)num;
		inputExecutionResult6.ExpectedCount = expectedCount;
		inputExecutionResult6.GeneratedBatch = batch;
		return inputExecutionResult6;
	}

	public void FlushPendingReleases()
	{
		lock (_gate)
		{
			ReleaseHoldLocked();
			if (_accessor != null)
			{
				FlushSharedMemory(_accessor, _sendFn, expiredOnly: false);
				if (_holdActive && _holdSlot >= 0 && _accessor != null && _accessor.ReadInt32(_holdSlot * 24) == 0)
				{
					_holdActive = false;
					_holdSlot = -1;
				}
			}
		}
	}

	public void SweepExpiredLeases()
	{
		lock (_gate)
		{
			TickHoldLocked();
			if (_accessor != null)
			{
				FlushSharedMemory(_accessor, _sendFn, expiredOnly: true);
				if (_holdActive && _holdSlot >= 0 && _accessor != null && _accessor.ReadInt32(_holdSlot * 24) == 0)
				{
					_holdActive = false;
					_holdSlot = -1;
				}
			}
		}
	}

	private static void FlushSharedMemory(SlotStore acc, Func<WinInputStruct[], uint> sender, bool expiredOnly)
	{
		long num = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		for (int i = 0; i < 16; i++)
		{
			int num2 = i * 24;
			if (acc.ReadInt32(num2) == 0)
			{
				continue;
			}
			long num3 = acc.ReadInt64(num2 + 16);
			if (!expiredOnly || num >= num3)
			{
				uint num4 = acc.ReadUInt32(num2 + 4);
				ushort wVk = acc.ReadUInt16(num2 + 8);
				ushort wScan = acc.ReadUInt16(num2 + 10);
				uint dwFlags = acc.ReadUInt32(num2 + 12);
				WinInputStruct winInputStruct = new WinInputStruct
				{
					Type = num4
				};
				if (num4 == 1)
				{
					winInputStruct.U.Ki.WVk = wVk;
					winInputStruct.U.Ki.WScan = wScan;
					winInputStruct.U.Ki.DwFlags = dwFlags;
				}
				else
				{
					winInputStruct.U.Mi.DwFlags = dwFlags;
				}
				if (sender(new WinInputStruct[1] { winInputStruct }) == 1)
				{
					acc.Write(num2, 0);
				}
			}
		}
	}

	private List<int> PreRegisterDownEvents(WinInputStruct[] batch, long expiresAtMs)
	{
		List<int> list = new List<int>();
		if (_accessor == null)
		{
			return list;
		}
		for (int i = 0; i < batch.Length; i++)
		{
			if (IsDownEvent(batch[i]))
			{
				int num = WriteSlot(MakeReleaseEvent(batch[i]), expiresAtMs);
				if (num >= 0)
				{
					list.Add(num);
				}
			}
		}
		return list;
	}

	private int WriteSlot(WinInputStruct rel, long expiresAtMs)
	{
		if (_accessor == null)
		{
			return -1;
		}
		for (int i = 0; i < 16; i++)
		{
			int num = i * 24;
			if (_accessor.ReadInt32(num) == 0)
			{
				_accessor.Write(num + 4, rel.Type);
				_accessor.Write(num + 8, (ushort)((rel.Type == 1) ? rel.U.Ki.WVk : 0));
				_accessor.Write(num + 10, (ushort)((rel.Type == 1) ? rel.U.Ki.WScan : 0));
				_accessor.Write(num + 12, (rel.Type == 1) ? rel.U.Ki.DwFlags : rel.U.Mi.DwFlags);
				_accessor.Write(num + 16, expiresAtMs);
				_accessor.Write(num, 1);
				return i;
			}
		}
		return -1;
	}

	private void ClearSlots(List<int> indices)
	{
		if (_accessor != null)
		{
			for (int i = 0; i < indices.Count; i++)
			{
				_accessor.Write(indices[i] * 24, 0);
			}
		}
	}

	public static WinInputStruct[] ComputeUnbalancedReleases(WinInputStruct[] batch, int insertedCount)
	{
		List<string> list = new List<string>();
		Dictionary<string, WinInputStruct> dictionary = new Dictionary<string, WinInputStruct>();
		int num = Math.Min(batch.Length, Math.Max(0, insertedCount));
		for (int i = 0; i < num; i++)
		{
			WinInputStruct winInputStruct = batch[i];
			string text = EventKeyId(winInputStruct);
			if (text == null)
			{
				continue;
			}
			if (IsDownEvent(winInputStruct))
			{
				if (!dictionary.ContainsKey(text))
				{
					list.Add(text);
				}
				dictionary[text] = winInputStruct;
			}
			else if (IsUpEvent(winInputStruct))
			{
				dictionary.Remove(text);
			}
		}
		List<WinInputStruct> list2 = new List<WinInputStruct>();
		for (int num2 = list.Count - 1; num2 >= 0; num2--)
		{
			if (dictionary.TryGetValue(list[num2], out var value))
			{
				list2.Add(MakeReleaseEvent(value));
			}
		}
		return list2.ToArray();
	}

	private static string EventKeyId(WinInputStruct ev)
	{
		if (ev.Type == 1)
		{
			int num = (((ev.U.Ki.DwFlags & 1) != 0) ? 1 : 0);
			int num2 = (((ev.U.Ki.DwFlags & 4) != 0) ? 1 : 0);
			return $"K:{ev.U.Ki.WVk}:{ev.U.Ki.WScan}:{num}:{num2}";
		}
		uint dwFlags = ev.U.Mi.DwFlags;
		if ((dwFlags & 6) != 0)
		{
			return "M:L";
		}
		if ((dwFlags & 0x18) != 0)
		{
			return "M:R";
		}
		if ((dwFlags & 0x60) != 0)
		{
			return "M:M";
		}
		return null;
	}

	private static bool IsDownEvent(WinInputStruct ev)
	{
		if (ev.Type == 1)
		{
			return (ev.U.Ki.DwFlags & 2) == 0;
		}
		return (ev.U.Mi.DwFlags & 0x2A) != 0;
	}

	private static bool IsUpEvent(WinInputStruct ev)
	{
		if (ev.Type == 1)
		{
			return (ev.U.Ki.DwFlags & 2) != 0;
		}
		return (ev.U.Mi.DwFlags & 0x54) != 0;
	}

	private static WinInputStruct MakeReleaseEvent(WinInputStruct down)
	{
		WinInputStruct result = down;
		if (down.Type == 1)
		{
			result.U.Ki.DwFlags = down.U.Ki.DwFlags | 2;
			return result;
		}
		uint dwFlags = down.U.Mi.DwFlags;
		result.U.Mi.DwFlags = (((dwFlags & 2) != 0) ? 4u : (((dwFlags & 8) != 0) ? 16u : 64u));
		return result;
	}

	private static uint SendViaWin32(WinInputStruct[] batch)
	{
		return SendInput((uint)batch.Length, batch, Marshal.SizeOf(typeof(WinInputStruct)));
	}

	private static bool IsInputDesktopAvailable()
	{
		IntPtr intPtr = OpenInputDesktop(0u, fInherit: false, 256u);
		if (intPtr == IntPtr.Zero)
		{
			return false;
		}
		CloseDesktop(intPtr);
		return true;
	}

	private static bool InBounds(int x, int y, Rectangle captureBounds)
	{
		if (x >= 0 && y >= 0 && x < captureBounds.Width)
		{
			return y < captureBounds.Height;
		}
		return false;
	}

	private static InputExecutionResult OutOfBoundsResult()
	{
		InputExecutionResult inputExecutionResult = new InputExecutionResult();
		inputExecutionResult.AckStatus = 1;
		inputExecutionResult.InsertedCount = 0;
		inputExecutionResult.ExpectedCount = 0;
		inputExecutionResult.GeneratedBatch = new WinInputStruct[0];
		return inputExecutionResult;
	}

	private static WinInputStruct MakeMouseEvent(int dx, int dy, uint mouseData, uint flags)
	{
		WinInputStruct result = new WinInputStruct
		{
			Type = 0u
		};
		result.U.Mi.Dx = dx;
		result.U.Mi.Dy = dy;
		result.U.Mi.MouseData = mouseData;
		result.U.Mi.DwFlags = flags;
		return result;
	}

	private static WinInputStruct MakeKeyEvent(KeySpec k, bool isUp)
	{
		uint num = (k.Extended ? 1u : 0u);
		if (isUp)
		{
			num |= 2;
		}
		WinInputStruct result = new WinInputStruct
		{
			Type = 1u
		};
		result.U.Ki.WVk = k.Vk;
		result.U.Ki.WScan = k.Scan;
		result.U.Ki.DwFlags = num;
		return result;
	}

	private static WinInputStruct MakeUnicodeEvent(char ch, bool isUp)
	{
		uint dwFlags = (uint)(4 | (isUp ? 2 : 0));
		WinInputStruct result = new WinInputStruct
		{
			Type = 1u
		};
		result.U.Ki.WVk = 0;
		result.U.Ki.WScan = ch;
		result.U.Ki.DwFlags = dwFlags;
		return result;
	}

	private static List<KeySpec> ParseMods(Dictionary<string, object> cmd)
	{
		List<KeySpec> list = new List<KeySpec>();
		if (!cmd.TryGetValue("mods", out var value) || value == null)
		{
			return list;
		}
		if (!(value is IEnumerable enumerable))
		{
			return list;
		}
		foreach (object item in enumerable)
		{
			switch (Convert.ToString(item))
			{
			case "ctrl":
				list.Add(new KeySpec(162, 29, ext: false));
				break;
			case "alt":
				list.Add(new KeySpec(164, 56, ext: false));
				break;
			case "shift":
				list.Add(new KeySpec(160, 42, ext: false));
				break;
			case "win":
				list.Add(new KeySpec(91, 91, ext: true));
				break;
			}
		}
		return list;
	}

	private static bool TryMapKeyCode(string code, out KeySpec spec)
	{
		spec = new KeySpec(0, 0, ext: false);
		if (string.IsNullOrEmpty(code))
		{
			return false;
		}
		if (code.StartsWith("Key") && code.Length == 4 && code[3] >= 'A' && code[3] <= 'Z')
		{
			spec = new KeySpec(code[3], 0, ext: false);
			return true;
		}
		if (code.StartsWith("Digit") && code.Length == 6 && code[5] >= '0' && code[5] <= '9')
		{
			spec = new KeySpec(code[5], 0, ext: false);
			return true;
		}
		if (code.StartsWith("F") && code.Length >= 2 && code.Length <= 3 && int.TryParse(code.Substring(1), out var result) && result >= 1 && result <= 12)
		{
			spec = new KeySpec((ushort)(111 + result), 0, ext: false);
			return true;
		}
		switch (code)
		{
		case "MetaLeft":
			spec = new KeySpec(91, 91, ext: true);
			return true;
		case "MetaRight":
			spec = new KeySpec(92, 92, ext: true);
			return true;
		case "PrintScreen":
			spec = new KeySpec(44, 55, ext: true);
			return true;
		case "Enter":
			spec = new KeySpec(13, 28, ext: false);
			return true;
		case "Escape":
			spec = new KeySpec(27, 1, ext: false);
			return true;
		case "Tab":
			spec = new KeySpec(9, 15, ext: false);
			return true;
		case "Backspace":
			spec = new KeySpec(8, 14, ext: false);
			return true;
		case "Space":
			spec = new KeySpec(32, 57, ext: false);
			return true;
		case "Insert":
			spec = new KeySpec(45, 82, ext: true);
			return true;
		case "Delete":
			spec = new KeySpec(46, 83, ext: true);
			return true;
		case "Home":
			spec = new KeySpec(36, 71, ext: true);
			return true;
		case "End":
			spec = new KeySpec(35, 79, ext: true);
			return true;
		case "PageUp":
			spec = new KeySpec(33, 73, ext: true);
			return true;
		case "PageDown":
			spec = new KeySpec(34, 81, ext: true);
			return true;
		case "ArrowUp":
			spec = new KeySpec(38, 72, ext: true);
			return true;
		case "ArrowDown":
			spec = new KeySpec(40, 80, ext: true);
			return true;
		case "ArrowLeft":
			spec = new KeySpec(37, 75, ext: true);
			return true;
		case "ArrowRight":
			spec = new KeySpec(39, 77, ext: true);
			return true;
		default:
			return false;
		}
	}

	private static string GetStr(Dictionary<string, object> d, string k)
	{
		if (!d.TryGetValue(k, out var value) || value == null)
		{
			return string.Empty;
		}
		return Convert.ToString(value);
	}

	private static int GetInt(Dictionary<string, object> d, string k, int defVal)
	{
		if (!d.TryGetValue(k, out var value) || value == null)
		{
			return defVal;
		}
		try
		{
			return Convert.ToInt32(value);
		}
		catch
		{
			return defVal;
		}
	}

	public void Dispose()
	{
		FlushPendingReleases();
		if (_accessor != null)
		{
			_accessor.Dispose();
			_accessor = null;
		}
		if (_mmf != null)
		{
			_mmf.Dispose();
			_mmf = null;
		}
	}
}
