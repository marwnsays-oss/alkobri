using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AlKobri.Host
{
	/// <summary>Status chip used in the top bar (dot + label, optional hairline border).</summary>
	internal sealed class PillLabel : Control
	{
		public PillLabel()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
			BackColor = Color.Transparent;
			FillColor = Theme.SuccessBg;
			BorderColor = Theme.SuccessBorder;
			DotColor = Theme.Success;
			ForeColor = Theme.Success;
			Font = Theme.Bold(8f);
			Height = Theme.Px(28f);
			ShowBorder = true;
		}

		public Color FillColor { get; set; }

		public Color BorderColor { get; set; }

		public Color DotColor { get; set; }

		public bool ShowBorder { get; set; }

		public int PreferredWidth()
		{
			Size size = TextRenderer.MeasureText(Text ?? string.Empty, Font);
			return size.Width + Theme.Px(34f);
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
			using (GraphicsPath path = Theme.RoundedRect(box, Height / 2))
			{
				using (SolidBrush brush = new SolidBrush(FillColor))
				{
					g.FillPath(brush, path);
				}
				if (ShowBorder)
				{
					using (Pen pen = new Pen(BorderColor))
					{
						g.DrawPath(pen, path);
					}
				}
			}
			int d = Theme.Px(6f);
			using (SolidBrush dotBrush = new SolidBrush(DotColor))
			{
				g.FillEllipse(dotBrush, Theme.Px(12f), (Height - d) / 2, d, d);
			}
			TextRenderer.DrawText(g, Text ?? string.Empty, Font, new Rectangle(Theme.Px(24f), 0, Width - Theme.Px(30f), Height), ForeColor, TextFormatFlags.RightToLeft | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
		}
	}
}
