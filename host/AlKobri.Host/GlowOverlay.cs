using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AlKobri.Host
{
	/// <summary>
	/// Shows the "an assistant is controlling this screen" chrome and nothing else:
	/// a soft glowing line hugging all four edges of the desktop. No pill, no text:
	/// the only stop control is the app window itself.
	///
	/// Purely presentational. It never touches the session itself: the stop button
	/// reports back to MainWindowForm, which runs the same StopActiveSession path as
	/// every other stop control. Call <see cref="Sync"/> from the place that already
	/// knows whether a session is live.
	/// </summary>
	internal static class ControlGlow
	{
		private static GlowEdgeForm _edge;

		private static bool _exitHooked;

		private static string _lastError;

		/// <summary>A control session is attached right now (not merely connected).</summary>
		private static bool _attached;

		private static long _lastActivityMs;

		private static Timer _idle;

		private static EventHandler _onStop;

		/// <summary>
		/// How long the chrome stays up after the last control command. The chrome follows
		/// real work on this machine, not the connection: no command for this long and it
		/// goes away by itself.
		/// </summary>
		private const int IdleMs = 20000;

		/// <summary>Why the chrome could not be shown, for the host log. Null when fine.</summary>
		public static string LastError
		{
			get { return _lastError; }
		}

		public static bool IsVisible
		{
			get { return _edge != null && !_edge.IsDisposed && _edge.Visible; }
		}

		/// <summary>
		/// Shows or hides the chrome to match the session state. Safe to call as often
		/// as the caller likes: it only builds the windows on the transition and never
		/// throws into the host.
		/// </summary>
		public static void Sync(bool sessionActive, EventHandler onStop)
		{
			_onStop = onStop;
			if (!sessionActive)
			{
				_attached = false;
				StopIdle();
				Hide();
				return;
			}
			if (_attached)
			{
				return;
			}
			_attached = true;
			NotifyActivity();
		}

		/// <summary>
		/// Called for every control command the host receives. Brings the chrome back if it
		/// had idled out and pushes the idle deadline forward.
		/// </summary>
		public static void NotifyActivity()
		{
			if (!_attached)
			{
				return;
			}
			_lastActivityMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			if (_edge == null || _edge.IsDisposed)
			{
				Show(_onStop);
			}
			StartIdle();
		}

		private static void StartIdle()
		{
			try
			{
				if (_idle == null)
				{
					_idle = new Timer();
					_idle.Interval = 1000;
					_idle.Tick += delegate
					{
						if (_attached && DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - _lastActivityMs > IdleMs)
						{
							StopIdle();
							Hide();
						}
					};
				}
				_idle.Start();
			}
			catch
			{
			}
		}

		private static void StopIdle()
		{
			try
			{
				if (_idle != null)
				{
					_idle.Stop();
				}
			}
			catch
			{
			}
		}

		public static void Hide()
		{
			GlowEdgeForm edge = _edge;
			_edge = null;
			if (edge != null)
			{
				try
				{
					edge.Hide();
					edge.Dispose();
				}
				catch
				{
				}
			}
		}

		private static void Show(EventHandler onStop)
		{
			try
			{
				HookApplicationExit();
				_edge = new GlowEdgeForm();
				_edge.Show();
				_lastError = null;
			}
			catch (Exception ex)
			{
				_lastError = ex.GetType().Name + ": " + ex.Message;
				Hide();
			}
		}

		private static void HookApplicationExit()
		{
			if (_exitHooked)
			{
				return;
			}
			_exitHooked = true;
			try
			{
				Application.ApplicationExit += delegate { Hide(); };
			}
			catch
			{
			}
		}
	}

	/// <summary>
	/// The frame: a 3px (DPI-scaled) line around the whole virtual screen, blue at the
	/// middle of each edge and violet where the edges meet. The window's region is only
	/// the frame itself, so it cannot cover or tint anything on the desktop, and it is
	/// click-through, never focused and absent from alt-tab.
	/// </summary>
	internal sealed class GlowEdgeForm : Form
	{
		/// <summary>The light itself: bright blue, not a tint.</summary>
		internal static Color EdgeBlue = Color.FromArgb(0x2E, 0x7B, 0xFF);

		/// <summary>How far the light reaches inward from the screen edge, at 96 DPI.</summary>
		internal const int GlowPx = 150;

		/// <summary>Softer intensity: alpha at the very edge of the screen.</summary>
		internal const int GlowPeakSoft = 170;

		/// <summary>Stronger intensity: alpha at the very edge of the screen.</summary>
		internal const int GlowPeakStrong = 240;

		private int _peak = GlowPeakStrong;

		private double _falloff = 2.2;

		internal static string LastRenderError;

		private int _glow = GlowPx;

		/// <summary>
		/// Intensity is one word in %LOCALAPPDATA%\AlKobri\glow.txt: "strong" (default) or "soft".
		/// Nothing else changes between them.
		/// </summary>
		private static bool IsSoft()
		{
			try
			{
				string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AlKobri", "glow.txt");
				if (!File.Exists(path))
				{
					return false;
				}
				return File.ReadAllText(path).Trim().ToLowerInvariant().StartsWith("soft");
			}
			catch
			{
				return false;
			}
		}

		public GlowEdgeForm()
		{
			FormBorderStyle = FormBorderStyle.None;
			ShowInTaskbar = false;
			TopMost = true;
			StartPosition = FormStartPosition.Manual;
			MinimizeBox = false;
			MaximizeBox = false;
			ControlBox = false;
			ShowIcon = false;
			AutoScaleMode = AutoScaleMode.None;
			SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
			FitToDesktop();
			try
			{
				Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
			}
			catch
			{
			}
		}

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams cp = base.CreateParams;
				cp.ExStyle |= 0x00080000; // WS_EX_LAYERED - per-pixel alpha, so the glow really fades
				cp.ExStyle |= 0x00000020; // WS_EX_TRANSPARENT - mouse falls through
				cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW - no alt-tab entry
				cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE - never takes focus
				return cp;
			}
		}

		protected override bool ShowWithoutActivation
		{
			get { return true; }
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			Render();
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			Render();
		}

		/// <summary>All painting goes through the layered bitmap, never through WM_PAINT.</summary>
		protected override void OnPaint(PaintEventArgs e)
		{
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				try
				{
					Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
				}
				catch
				{
				}
			}
			base.Dispose(disposing);
		}

		private void OnDisplaySettingsChanged(object sender, EventArgs e)
		{
			FitToDesktop();
			Render();
		}

		private void FitToDesktop()
		{
			Rectangle screen = SystemInformation.VirtualScreen;
			double scale = (double)DeviceDpi / 96.0;
			_glow = Math.Max(24, (int)Math.Round((double)GlowPx * scale));
			if (IsSoft())
			{
				_peak = GlowPeakSoft;
				_falloff = 2.6;
			}
			else
			{
				_peak = GlowPeakStrong;
				_falloff = 2.2;
			}
			Bounds = screen;
		}

		/// <summary>Bright at the edge, gone by the inner boundary, with no line where it ends.</summary>
		private int AlphaAt(int i)
		{
			double t = (double)i / (double)Math.Max(1, _glow);
			double f = Math.Pow(1.0 - t, _falloff);
			return (int)Math.Round((double)_peak * f);
		}

		private static Color With(Color c, int a)
		{
			return Color.FromArgb(a, c.R, c.G, c.B);
		}

		private void Render()
		{
			if (!IsHandleCreated)
			{
				return;
			}
			int w = Width;
			int h = Height;
			if (w <= _glow * 2 || h <= _glow * 2)
			{
				return;
			}
			try
			{
				using (Bitmap bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
				{
					using (Graphics g = Graphics.FromImage(bmp))
					{
						g.Clear(Color.Transparent);
						g.SmoothingMode = SmoothingMode.None;
						DrawHorizontalBand(g, w, 0, true);
						DrawHorizontalBand(g, w, h - _glow, false);
						DrawVerticalBand(g, h, 0, true);
						DrawVerticalBand(g, h, w - _glow, false);
					}
					PushLayered(bmp, w, h);
				}
				LastRenderError = null;
			}
			catch (Exception ex)
			{
				LastRenderError = ex.GetType().Name + ": " + ex.Message;
			}
		}

		private void DrawHorizontalBand(Graphics g, int w, int y0, bool atTop)
		{
			for (int i = 0; i < _glow; i++)
			{
				int a = AlphaAt(i);
				if (a <= 0)
				{
					continue;
				}
				int y = (atTop ? y0 + i : y0 + (_glow - 1 - i));
				Rectangle r = new Rectangle(0, y, w, 1);
				using (SolidBrush br = new SolidBrush(With(EdgeBlue, a)))
				{
					g.FillRectangle(br, r);
				}
			}
		}

		private void DrawVerticalBand(Graphics g, int h, int x0, bool atLeft)
		{
			int span = h - _glow * 2;
			for (int i = 0; i < _glow; i++)
			{
				int a = AlphaAt(i);
				if (a <= 0)
				{
					continue;
				}
				int x = (atLeft ? x0 + i : x0 + (_glow - 1 - i));
				Rectangle r = new Rectangle(x, _glow, 1, span);
				using (SolidBrush br = new SolidBrush(With(EdgeBlue, a)))
				{
					g.FillRectangle(br, r);
				}
			}
		}

		private void PushLayered(Bitmap bmp, int w, int h)
		{
			IntPtr screenDc = GetDC(IntPtr.Zero);
			IntPtr memDc = CreateCompatibleDC(screenDc);
			IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
			IntPtr old = SelectObject(memDc, hBmp);
			try
			{
				SIZE size = new SIZE { cx = w, cy = h };
				POINT src = new POINT { x = 0, y = 0 };
				POINT dst = new POINT { x = Left, y = Top };
				BLENDFUNCTION bf = new BLENDFUNCTION
				{
					BlendOp = 0,
					BlendFlags = 0,
					SourceConstantAlpha = 255,
					AlphaFormat = 1
				};
				UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref bf, 2);
			}
			finally
			{
				SelectObject(memDc, old);
				DeleteObject(hBmp);
				DeleteDC(memDc);
				ReleaseDC(IntPtr.Zero, screenDc);
			}
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct POINT
		{
			public int x;

			public int y;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct SIZE
		{
			public int cx;

			public int cy;
		}

		[StructLayout(LayoutKind.Sequential, Pack = 1)]
		private struct BLENDFUNCTION
		{
			public byte BlendOp;

			public byte BlendFlags;

			public byte SourceConstantAlpha;

			public byte AlphaFormat;
		}

		[DllImport("user32.dll")]
		private static extern IntPtr GetDC(IntPtr hWnd);

		[DllImport("user32.dll")]
		private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

		[DllImport("user32.dll", SetLastError = true)]
		private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

		[DllImport("gdi32.dll")]
		private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

		[DllImport("gdi32.dll")]
		private static extern bool DeleteDC(IntPtr hdc);

		[DllImport("gdi32.dll")]
		private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObj);

		[DllImport("gdi32.dll")]
		private static extern bool DeleteObject(IntPtr hObj);
	}
}
