using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AlKobri.Host
{
	/// <summary>Rounded brand tile with the spark mark (top bar and drawer header).</summary>
	internal sealed class LogoTile : Control
	{
		public LogoTile()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
			BackColor = Color.Transparent;
			Size = new Size(Theme.Px(40f), Theme.Px(40f));
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			Color outer = (Parent != null) ? Parent.BackColor : Theme.WindowBg;
			using (SolidBrush back = new SolidBrush(outer))
			{
				g.FillRectangle(back, ClientRectangle);
			}
			Rectangle box = new Rectangle(0, 0, Width - 1, Height - 1);
			using (GraphicsPath path = Theme.RoundedRect(box, Theme.Px(12f)))
			{
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(18, 32, 58)))
				{
					g.FillPath(brush, path);
				}
				using (Pen pen = new Pen(Color.FromArgb(38, 64, 110)))
				{
					g.DrawPath(pen, path);
				}
			}
			float inset = Width * 0.26f;
			Icons.Draw(g, IconKind.Star, new RectangleF(inset, inset, Width - inset * 2, Height - inset * 2), Theme.Accent, 1.4f);
		}
	}
}
