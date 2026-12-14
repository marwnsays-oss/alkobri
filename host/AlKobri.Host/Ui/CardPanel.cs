using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AlKobri.Host
{
	/// <summary>Rounded, hairline-bordered settings card that hosts its rows.</summary>
	internal sealed class CardPanel : Panel
	{
		public int Radius { get; set; }

		public bool ShowBorder { get; set; }

		public CardPanel()
		{
			Radius = Theme.Px(16f);
			ShowBorder = true;
			BackColor = Theme.CardBg;
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			Color outer = (Parent != null && Parent.BackColor.A == 255) ? Parent.BackColor : Theme.WindowBg;
			using (SolidBrush back = new SolidBrush(outer))
			{
				g.FillRectangle(back, ClientRectangle);
			}
			Rectangle box = new Rectangle(0, 0, Width - 1, Height - 1);
			using (GraphicsPath path = Theme.RoundedRect(box, Radius))
			{
				using (SolidBrush brush = new SolidBrush(BackColor))
				{
					g.FillPath(brush, path);
				}
				if (ShowBorder)
				{
					using (Pen pen = new Pen(Theme.CardBorder))
					{
						g.DrawPath(pen, path);
					}
				}
			}
		}
	}
}
