using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AlKobri.Host
{
	/// <summary>
	/// RTL segmented picker. Keeps the Items / SelectedIndex surface the background
	/// file mode used from the ComboBox it replaces, and supports disabled segments
	/// so an option the host cannot honour is shown but never selectable.
	/// </summary>
	internal sealed class SegmentedControl : Control
	{
		private readonly List<string> _items = new List<string>();
		private readonly List<bool> _enabled = new List<bool>();
		private int _selectedIndex;
		private int _hover = -1;

		public SegmentedControl()
		{
			BackColor = Theme.RowBg;
			ForeColor = Theme.TextPrimary;
			Font = Theme.Bold(8f);
			Cursor = Cursors.Hand;
			Height = Theme.Px(32f);
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		}

		public IList<string> Items
		{
			get { return _items; }
		}

		public int SelectedIndex
		{
			get { return _selectedIndex; }
			set
			{
				int num = Math.Max(0, Math.Min(_items.Count - 1, value));
				if (num != _selectedIndex)
				{
					_selectedIndex = num;
					Invalidate();
					EventHandler handler = SelectedIndexChanged;
					if (handler != null)
					{
						handler(this, EventArgs.Empty);
					}
				}
			}
		}

		public event EventHandler SelectedIndexChanged;

		public void SetItemEnabled(int index, bool enabled)
		{
			while (_enabled.Count < _items.Count)
			{
				_enabled.Add(true);
			}
			if (index >= 0 && index < _enabled.Count)
			{
				_enabled[index] = enabled;
				Invalidate();
			}
		}

		private bool IsEnabled(int index)
		{
			while (_enabled.Count < _items.Count)
			{
				_enabled.Add(true);
			}
			return index >= 0 && index < _enabled.Count && _enabled[index];
		}

		private Rectangle SegmentBounds(int index)
		{
			if (_items.Count == 0)
			{
				return ClientRectangle;
			}
			int pad = Theme.Px(3f);
			int inner = Width - pad * 2;
			int segW = inner / _items.Count;
			// RTL: index 0 sits on the right edge.
			int right = Width - pad - index * segW;
			return new Rectangle(right - segW, pad, segW, Height - pad * 2);
		}

		private int HitTest(Point p)
		{
			for (int i = 0; i < _items.Count; i++)
			{
				if (SegmentBounds(i).Contains(p))
				{
					return i;
				}
			}
			return -1;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			int hit = HitTest(e.Location);
			if (hit != _hover)
			{
				_hover = hit;
				Cursor = (hit >= 0 && IsEnabled(hit)) ? Cursors.Hand : Cursors.Default;
				Invalidate();
			}
			base.OnMouseMove(e);
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			_hover = -1;
			Invalidate();
			base.OnMouseLeave(e);
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			int hit = HitTest(e.Location);
			if (hit >= 0 && IsEnabled(hit))
			{
				SelectedIndex = hit;
			}
			base.OnMouseDown(e);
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
			using (GraphicsPath path = Theme.RoundedRect(box, Theme.Px(9f)))
			{
				using (SolidBrush brush = new SolidBrush(Theme.RowBg))
				{
					g.FillPath(brush, path);
				}
				using (Pen pen = new Pen(Theme.Line))
				{
					g.DrawPath(pen, path);
				}
			}
			for (int i = 0; i < _items.Count; i++)
			{
				Rectangle seg = SegmentBounds(i);
				bool enabled = IsEnabled(i);
				bool selected = (i == _selectedIndex);
				if (selected || (i == _hover && enabled && !selected))
				{
					using (GraphicsPath path2 = Theme.RoundedRect(seg, Theme.Px(7f)))
					{
						using (SolidBrush brush2 = new SolidBrush(selected ? Theme.AccentSoft : Theme.HoverBg))
						{
							g.FillPath(brush2, path2);
						}
						if (selected)
						{
							using (Pen pen2 = new Pen(Theme.Accent))
							{
								g.DrawPath(pen2, path2);
							}
						}
					}
				}
				Color text = selected ? Theme.AccentText : (enabled ? Theme.TextSecondary : Theme.TextDisabled);
				TextRenderer.DrawText(g, _items[i], Font, seg, text, TextFormatFlags.RightToLeft | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
			}
		}
	}
}
