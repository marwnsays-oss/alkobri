using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AlKobri.Host
{
	/// <summary>
	/// Status strip that still behaves like the original Label (BackColor / ForeColor /
	/// Text are assigned by UpdateStatusBanner) but paints as a rounded, centred pill.
	/// </summary>
	internal sealed class StatusStripLabel : Label
	{
		public int Radius { get; set; }

		public StatusStripLabel()
		{
			Radius = Theme.Px(10f);
			AutoSize = false;
			TextAlign = ContentAlignment.MiddleCenter;
			Font = Theme.Bold(9.75f);
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			Color parent = (Parent != null && Parent.BackColor.A == 255) ? Parent.BackColor : Theme.CardBg;
			using (SolidBrush back = new SolidBrush(parent))
			{
				g.FillRectangle(back, ClientRectangle);
			}
			Rectangle box = new Rectangle(0, 0, Width - 1, Height - 1);
			using (GraphicsPath path = Theme.RoundedRect(box, Radius))
			using (SolidBrush brush = new SolidBrush(BackColor))
			{
				g.FillPath(brush, path);
			}
			TextRenderer.DrawText(g, Text, Font, box, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
		}
	}
}
