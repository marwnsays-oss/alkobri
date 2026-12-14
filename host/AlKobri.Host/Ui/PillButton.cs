using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AlKobri.Host
{
	internal enum PillKind
	{
		Primary,
		Secondary,
		Destructive,
		Warning,
		Ghost
	}

	/// <summary>
	/// Flat rounded button in the Apple settings idiom. Keeps the Button contract
	/// (Text / Enabled / Click) so the existing update paths keep working unchanged.
	/// </summary>
	internal sealed class PillButton : Button
	{
		private readonly PillKind _kind;
		private bool _hover;
		private bool _down;

		public int Radius { get; set; }

		public PillButton(string text, PillKind kind)
		{
			_kind = kind;
			Radius = Theme.Px(9f);
			Text = text;
			FlatStyle = FlatStyle.Flat;
			FlatAppearance.BorderSize = 0;
			UseVisualStyleBackColor = false;
			BackColor = Color.Transparent;
			ForeColor = Theme.TextPrimary;
			Font = Theme.Bold(9.25f);
			Cursor = Cursors.Hand;
			TabStop = false;
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
		}

		protected override void OnMouseEnter(EventArgs e)
		{
			_hover = true;
			Invalidate();
			base.OnMouseEnter(e);
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			_hover = false;
			_down = false;
			Invalidate();
			base.OnMouseLeave(e);
		}

		protected override void OnMouseDown(MouseEventArgs mevent)
		{
			_down = true;
			Invalidate();
			base.OnMouseDown(mevent);
		}

		protected override void OnMouseUp(MouseEventArgs mevent)
		{
			_down = false;
			Invalidate();
			base.OnMouseUp(mevent);
		}

		protected override void OnEnabledChanged(EventArgs e)
		{
			Invalidate();
			base.OnEnabledChanged(e);
		}

		protected override void OnTextChanged(EventArgs e)
		{
			Invalidate();
			base.OnTextChanged(e);
		}

		private void ResolveColors(out Color fill, out Color text)
		{
			if (!Enabled)
			{
				fill = (_kind == PillKind.Ghost) ? Color.Transparent : Theme.FieldBg;
				text = Theme.TextDisabled;
				return;
			}
			switch (_kind)
			{
			case PillKind.Primary:
				fill = _hover ? Theme.AccentHover : Theme.Accent;
				text = Color.White;
				break;
			case PillKind.Destructive:
				fill = _hover ? Theme.DestructiveHover : Theme.Destructive;
				text = Color.White;
				break;
			case PillKind.Warning:
				fill = _hover ? Theme.WarningHover : Theme.Warning;
				text = Color.FromArgb(28, 28, 30);
				break;
			case PillKind.Ghost:
				fill = _hover ? Theme.HoverBg : Color.Transparent;
				text = Theme.Accent;
				break;
			default:
				fill = _hover ? Color.FromArgb(66, 66, 70) : Theme.FieldBg;
				text = Theme.TextPrimary;
				break;
			}
			if (_down && fill.A > 0)
			{
				fill = Theme.Mix(fill, Color.Black, 0.14f);
			}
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
			Color fill;
			Color text;
			ResolveColors(out fill, out text);
			Rectangle box = new Rectangle(0, 0, Width - 1, Height - 1);
			if (fill.A > 0)
			{
				using (GraphicsPath path = Theme.RoundedRect(box, Radius))
				using (SolidBrush brush = new SolidBrush(fill))
				{
					g.FillPath(brush, path);
				}
			}
			TextRenderer.DrawText(g, Text, Font, box, text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
		}
	}
}
