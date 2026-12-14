using System;
using System.Drawing;
using System.Windows.Forms;

namespace AlKobri.Host;

public sealed class ActiveSessionBannerForm : Form
{
	private readonly Label _lblStatus;

	private readonly Button _btnStop;

	public event EventHandler StopClicked;

	public ActiveSessionBannerForm()
	{
		//IL_007c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0086: Expected O, but got Unknown
		//IL_00cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d2: Expected O, but got Unknown
		//IL_00ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f7: Expected O, but got Unknown
		//IL_011f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0125: Expected O, but got Unknown
		//IL_0162: Unknown result type (might be due to invalid IL or missing references)
		//IL_016c: Expected O, but got Unknown
		((Form)this).FormBorderStyle = (FormBorderStyle)0;
		((Form)this).TopMost = true;
		((Form)this).ShowInTaskbar = false;
		((Form)this).StartPosition = (FormStartPosition)0;
		((Control)this).RightToLeft = (RightToLeft)1;
		((Form)this).RightToLeftLayout = true;
		((Control)this).BackColor = Color.FromArgb(127, 29, 29);
		((Control)this).ForeColor = Color.White;
		((Form)this).Size = new Size(250, 39);
		((Control)this).Region = new Region(new Rectangle(0, 13, 250, 26));
		((Form)this).Opacity = 0.6;
		Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
		((Form)this).Location = new Point(workingArea.Right - ((Control)this).Width - 8, workingArea.Bottom - ((Control)this).Height - 8);
		Label val = new Label();
		((Control)val).AutoSize = false;
		val.TextAlign = (ContentAlignment)64;
		((Control)val).Font = new Font("Segoe UI", 8f, (FontStyle)1);
		((Control)val).Bounds = new Rectangle(70, 15, 175, 22);
		((Control)val).Text = "جلسة تحكم نشطة";
		_lblStatus = val;
		Button val2 = new Button();
		((Control)val2).Text = "إيقاف";
		((Control)val2).BackColor = Color.FromArgb(239, 68, 68);
		((Control)val2).ForeColor = Color.White;
		((ButtonBase)val2).FlatStyle = (FlatStyle)0;
		((Control)val2).Font = new Font("Segoe UI", 8f, (FontStyle)1);
		((Control)val2).Bounds = new Rectangle(4, 15, 62, 22);
		_btnStop = val2;
		((ButtonBase)_btnStop).FlatAppearance.BorderSize = 0;
		Button btnStop = _btnStop;
		EventHandler eventHandler = delegate
		{
			this.StopClicked?.Invoke(this, EventArgs.Empty);
		};
		((Control)btnStop).Click += eventHandler;
		((Control)this).MouseEnter += delegate
		{
			((Form)this).Opacity = 1.0;
		};
		((Control)this).MouseLeave += delegate
		{
			if (!((Control)this).ClientRectangle.Contains(((Control)this).PointToClient(Cursor.Position)))
			{
				((Form)this).Opacity = 0.6;
			}
		};
		((Control)_lblStatus).MouseEnter += delegate
		{
			((Form)this).Opacity = 1.0;
		};
		((Control)_btnStop).MouseEnter += delegate
		{
			((Form)this).Opacity = 1.0;
		};
		((Control)this).Controls.Add((Control)(object)_lblStatus);
		((Control)this).Controls.Add((Control)(object)_btnStop);
	}

	public void SetAssistantLabel(string assistantLabel)
	{
		((Control)_lblStatus).Text = $"متصل: {assistantLabel}";
	}
}
