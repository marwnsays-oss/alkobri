using System;
using System.Drawing;
using System.Windows.Forms;

namespace AlKobri.Host
{
	/// <summary>
	/// Owner-drawn list that reads as a stack of settings rows. Keeps the ListBox
	/// contract (Items / SelectedItem / SelectedIndex) used by the existing logic.
	/// </summary>
	internal sealed class RowListBox : ListBox
	{
		public RowListBox()
		{
			BorderStyle = BorderStyle.None;
			DrawMode = DrawMode.OwnerDrawFixed;
			BackColor = Theme.CardBg;
			ForeColor = Theme.TextPrimary;
			Font = Theme.Regular(9.25f);
			IntegralHeight = false;
			ItemHeight = Theme.Px(34f);
			SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		}

		protected override void OnDrawItem(DrawItemEventArgs e)
		{
			if (e.Index < 0)
			{
				return;
			}
			Graphics g = e.Graphics;
			bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
			Rectangle r = e.Bounds;
			using (SolidBrush back = new SolidBrush(selected ? Theme.SelectedBg : Theme.CardBg))
			{
				g.FillRectangle(back, r);
			}
			string text = Convert.ToString(Items[e.Index]) ?? string.Empty;
			Rectangle textRect = new Rectangle(r.X + Theme.Px(4f), r.Y, r.Width - Theme.Px(8f), r.Height);
			TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
			if (RightToLeft == RightToLeft.Yes)
			{
				flags |= TextFormatFlags.Right;
			}
			TextRenderer.DrawText(g, text, Font, textRect, selected ? Theme.TextPrimary : Theme.TextSecondary, flags);
			using (Pen pen = new Pen(Theme.Separator))
			{
				g.DrawLine(pen, r.X, r.Bottom - 1, r.Right, r.Bottom - 1);
			}
		}
	}
}
