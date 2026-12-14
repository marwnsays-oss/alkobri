using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AlKobri.Host
{
	/// <summary>Round hairline icon button (copy / plus / close).</summary>
	internal sealed class IconButton : Control
	{
		private bool _hover;

		public IconButton(IconKind kind)
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
			BackColor = Color.Transparent;
			Kind = kind;
			IconColor = Theme.TextSecondary;
			Cursor = Cursors.Hand;
			Size = new Size(Theme.Px(26f), Theme.Px(26f));
		}

		public IconKind Kind { get; set; }

		public Color IconColor { get; set; }

		protected override void OnMouseEnter(EventArgs e)
		{
			_hover = true;
			Invalidate();
			base.OnMouseEnter(e);
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			_hover = false;
			Invalidate();
			base.OnMouseLeave(e);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			Color outer = (Parent != null) ? Parent.BackColor : Theme.CardBg;
			using (SolidBrush back = new SolidBrush(outer))
			{
				g.FillRectangle(back, ClientRectangle);
			}
			Rectangle box = new Rectangle(0, 0, Width - 1, Height - 1);
			using (GraphicsPath path = Theme.RoundedRect(box, Math.Min(Width, Height) / 2))
			{
				using (SolidBrush brush = new SolidBrush(_hover ? Theme.HoverBg : Theme.RowBg))
				{
					g.FillPath(brush, path);
				}
				using (Pen pen = new Pen(_hover ? Theme.ControlBorder : Theme.Line))
				{
					g.DrawPath(pen, path);
				}
			}
			int inset = Math.Max(Theme.Px(6f), Width / 4);
			RectangleF glyph = new RectangleF(inset, inset, Width - inset * 2, Height - inset * 2);
			Icons.Draw(g, Kind, glyph, IconColor, Math.Max(1.2f, Width / 14f));
		}
	}
}
