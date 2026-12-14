using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AlKobri.Host
{
	/// <summary>Rounded input well that hosts a borderless TextBox or ComboBox.</summary>
	internal sealed class FieldBox : Panel
	{
		public int Radius { get; set; }

		public Control Editor { get; private set; }

		public FieldBox()
		{
			Radius = Theme.Px(8f);
			BackColor = Theme.FieldBg;
			SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		}

		public void Host(Control editor)
		{
			Editor = editor;
			editor.BackColor = Theme.FieldBg;
			editor.ForeColor = Theme.TextPrimary;
			editor.Font = Theme.Regular(9.25f);
			Controls.Add(editor);
			editor.Location = new Point(Theme.Px(11f), Math.Max(Theme.Px(3f), (Height - editor.Height) / 2));
			editor.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
			editor.Width = Math.Max(Theme.Px(40f), Width - Theme.Px(22f));
			Resize += delegate
			{
				editor.Width = Math.Max(Theme.Px(40f), Width - Theme.Px(22f));
				editor.Top = Math.Max(Theme.Px(3f), (Height - editor.Height) / 2);
			};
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
			using (GraphicsPath path = Theme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), Radius))
			using (SolidBrush brush = new SolidBrush(BackColor))
			{
				g.FillPath(brush, path);
			}
		}
	}
}
