using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;

namespace AlKobri.Host
{
	internal static class DarkScroll
	{
		[DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
		private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

		public static void Apply(Control control)
		{
			if (control == null)
			{
				return;
			}
			try
			{
				SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
			}
			catch (Exception)
			{
			}
		}
	}

	/// <summary>
	/// Palette, type scale and drawing helpers for the redesigned host UI.
	/// Visual only: nothing here touches protocol, crypto or session logic.
	/// </summary>
	internal static class Theme
	{
		/// <summary>UI scale factor (device DPI / 96). Set once from the form.</summary>
		public static float S = 1f;

		public static int Px(float v)
		{
			return (int)Math.Round(v * S);
		}

		// Surfaces — Stitch reference: near-black page, warm charcoal cards.
		public static readonly Color WindowBg = Color.FromArgb(10, 9, 11);
		public static readonly Color ChromeBg = Color.FromArgb(31, 30, 33);
		public static readonly Color CardBg = Color.FromArgb(28, 27, 29);
		public static readonly Color CardBorder = Color.FromArgb(42, 42, 46);
		public static readonly Color Separator = Color.FromArgb(46, 46, 51);
		public static readonly Color FieldBg = Color.FromArgb(31, 30, 34);
		public static readonly Color RowBg = Color.FromArgb(20, 19, 22);
		public static readonly Color HoverBg = Color.FromArgb(38, 37, 41);
		public static readonly Color SelectedBg = Color.FromArgb(27, 42, 63);
		public static readonly Color AccentSoft = Color.FromArgb(16, 36, 61);
		public static readonly Color ControlBorder = Color.FromArgb(51, 51, 58);

		// Text.
		public static readonly Color TextPrimary = Color.FromArgb(245, 245, 247);
		public static readonly Color TextSecondary = Color.FromArgb(138, 138, 146);
		public static readonly Color TextTertiary = Color.FromArgb(107, 107, 115);
		public static readonly Color TextDisabled = Color.FromArgb(90, 90, 96);
		public static readonly Color TextValue = Color.FromArgb(199, 199, 207);

		// Accents.
		public static readonly Color Accent = Color.FromArgb(10, 132, 255);
		public static readonly Color AccentHover = Color.FromArgb(50, 150, 255);
		public static readonly Color AccentText = Color.FromArgb(77, 163, 255);
		public static readonly Color Destructive = Color.FromArgb(255, 59, 48);
		public static readonly Color DestructiveHover = Color.FromArgb(255, 92, 92);
		public static readonly Color Success = Color.FromArgb(48, 209, 88);
		public static readonly Color SuccessBg = Color.FromArgb(18, 37, 26);
		public static readonly Color SuccessBorder = Color.FromArgb(36, 81, 47);
		public static readonly Color Warning = Color.FromArgb(255, 159, 10);
		public static readonly Color WarningHover = Color.FromArgb(255, 178, 60);
		public static readonly Color Gold = Color.FromArgb(255, 214, 10);
		public static readonly Color SidebarBg = Color.FromArgb(17, 16, 19);
		public static readonly Color PanelAlt = Color.FromArgb(31, 30, 34);
		public static readonly Color Line = Color.FromArgb(38, 38, 41);

		public static Font Regular(float pt)
		{
			return new Font("Segoe UI", pt, FontStyle.Regular, GraphicsUnit.Point);
		}

		public static Font Bold(float pt)
		{
			return new Font("Segoe UI", pt, FontStyle.Bold, GraphicsUnit.Point);
		}

		public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
		{
			GraphicsPath path = new GraphicsPath();
			if (radius <= 0)
			{
				path.AddRectangle(bounds);
				return path;
			}
			int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
			if (d <= 1)
			{
				path.AddRectangle(bounds);
				return path;
			}
			Rectangle arc = new Rectangle(bounds.X, bounds.Y, d, d);
			path.AddArc(arc, 180f, 90f);
			arc.X = bounds.Right - d;
			path.AddArc(arc, 270f, 90f);
			arc.Y = bounds.Bottom - d;
			path.AddArc(arc, 0f, 90f);
			arc.X = bounds.X;
			path.AddArc(arc, 90f, 90f);
			path.CloseFigure();
			return path;
		}

		public static Color Mix(Color a, Color b, float t)
		{
			t = Math.Max(0f, Math.Min(1f, t));
			return Color.FromArgb(
				(int)Math.Round(a.R + (b.R - a.R) * t),
				(int)Math.Round(a.G + (b.G - a.G) * t),
				(int)Math.Round(a.B + (b.B - a.B) * t));
		}
	}
}
