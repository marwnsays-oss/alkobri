using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AlKobri.Host
{
	/// <summary>Small pill-shaped status chip (dot + text) used inside card rows.</summary>
	internal sealed class Badge : Control
	{
		private bool _dot = true;

		private IconKind? _icon;

		public Badge()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
			BackColor = Color.Transparent;
			FillColor = Theme.SuccessBg;
			BorderColor = Theme.SuccessBorder;
			ForeColor = Theme.Success;
			Font = Theme.Bold(7.5f);
			DotColor = Theme.Success;
			Height = Theme.Px(28f);
		}

		public Color FillColor { get; set; }

		public Color BorderColor { get; set; }

		public Color DotColor { get; set; }

		public IconKind? Icon
		{
			get { return _icon; }
			set
			{
				_icon = value;
				Invalidate();
			}
		}

		public bool ShowDot
		{
			get { return _dot; }
			set
			{
				_dot = value;
				Invalidate();
			}
		}

		public int PreferredWidth()
		{
			Size size = TextRenderer.MeasureText(Text ?? string.Empty, Font);
			int pad = Theme.Px(12f);
			int glyph = (_dot || _icon.HasValue) ? Theme.Px(14f) : 0;
			return size.Width + pad * 2 + glyph;
		}

		protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
		{
			base.SetBoundsCore(x, y, PreferredWidth(), height, specified);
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
			using (GraphicsPath path = Theme.RoundedRect(box, Height / 2))
			{
				using (SolidBrush brush = new SolidBrush(FillColor))
				{
					g.FillPath(brush, path);
				}
				using (Pen pen = new Pen(BorderColor))
				{
					g.DrawPath(pen, path);
				}
			}
			int textLeft = Theme.Px(12f);
			if (_icon.HasValue)
			{
				int gs = Theme.Px(12f);
				Icons.Draw(g, _icon.Value, new RectangleF(textLeft, (Height - gs) / 2f, gs, gs), ForeColor, 1.2f);
				textLeft += gs + Theme.Px(6f);
			}
			else if (_dot)
			{
				int d = Theme.Px(6f);
				using (SolidBrush dotBrush = new SolidBrush(DotColor))
				{
					g.FillEllipse(dotBrush, textLeft, (Height - d) / 2, d, d);
				}
				textLeft += d + Theme.Px(6f);
			}
			TextRenderer.DrawText(g, Text ?? string.Empty, Font, new Rectangle(textLeft, 0, Width - textLeft - Theme.Px(6f), Height), ForeColor, TextFormatFlags.RightToLeft | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
		}
	}
}
