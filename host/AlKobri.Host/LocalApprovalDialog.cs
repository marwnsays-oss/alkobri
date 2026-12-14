using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace AlKobri.Host;

public sealed class LocalApprovalDialog : Form
{
	private readonly Timer _timer;

	private readonly Button _btnReject;

	private int _secondsRemaining;

	public LocalApprovalDialog(bool isPairing, string assistantLabel, string peerId, string sasDigits)
	{
		FormClosedEventHandler val = null;
		_secondsRemaining = 45;
		using (Graphics screenGraphics = Graphics.FromHwnd(IntPtr.Zero))
		{
			Theme.S = Math.Max(1f, screenGraphics.DpiX / 96f);
		}
		((Control)this).Text = (isPairing ? "وصلة — تأكيد إقران مساعد جديد" : "وصلة — طلب جلسة تحكم عن بُعد");
		((Form)this).FormBorderStyle = (FormBorderStyle)3;
		((Form)this).MaximizeBox = false;
		((Form)this).MinimizeBox = false;
		((Form)this).StartPosition = (FormStartPosition)1;
		((Form)this).TopMost = true;
		((Control)this).RightToLeft = (RightToLeft)1;
		((Form)this).RightToLeftLayout = false;
		((Control)this).BackColor = Theme.WindowBg;
		((Control)this).ForeColor = Theme.TextPrimary;
		((Control)this).Font = Theme.Regular(9.5f);
		int pad = Theme.Px(26f);
		int width = Theme.Px(540f);
		int bodyTop = Theme.Px(74f);
		int bodyHeight = isPairing ? Theme.Px(124f) : Theme.Px(94f);
		int buttonH = Theme.Px(44f);
		int height = bodyTop + bodyHeight + Theme.Px(24f) + buttonH + Theme.Px(28f);
		((Form)this).Size = new Size(width, height);
		((Form)this).MaximizeBox = false;

		Label title = new Label();
		((Control)title).BackColor = Color.Transparent;
		((Control)title).ForeColor = Theme.TextPrimary;
		((Control)title).Font = Theme.Bold(13f);
		title.TextAlign = (ContentAlignment)64;
		((Control)title).Text = (isPairing ? "تأكيد إقران مساعد جديد" : "طلب جلسة تحكم");
		((Control)title).Bounds = new Rectangle(pad, Theme.Px(20f), width - pad * 2, Theme.Px(28f));
		Label subtitle = new Label();
		((Control)subtitle).BackColor = Color.Transparent;
		((Control)subtitle).ForeColor = Theme.TextSecondary;
		((Control)subtitle).Font = Theme.Regular(8.75f);
		subtitle.TextAlign = (ContentAlignment)64;
		((Control)subtitle).Text = "لن يبدأ أي تحكم إلا بموافقتك الآن";
		((Control)subtitle).Bounds = new Rectangle(pad, Theme.Px(46f), width - pad * 2, Theme.Px(20f));

		string text = (isPairing ? $"يطلب «{assistantLabel}» الاقتران بجهازك.\r\nهوية المساعد: {peerId.Substring(0, Math.Min(16, peerId.Length))}...\r\nرمز التحقق البصري (SAS): {sasDigits}\r\n\r\nتأكد من تطابق رمز SAS في واجهة المساعد قبل الموافقة." : $"يطلب المساعد المقترن «{assistantLabel}» بدء جلسة عرض وتحكم الآن.\r\nهوية المساعد: {peerId.Substring(0, Math.Min(16, peerId.Length))}...\r\n\r\nهل تسمح ببدء هذه الجلسة؟");
		Label body = new Label();
		((Control)body).Text = text;
		((Control)body).Font = Theme.Regular(10f);
		((Control)body).ForeColor = Theme.TextPrimary;
		((Control)body).BackColor = Theme.CardBg;
		((Control)body).Bounds = new Rectangle(pad, bodyTop, width - pad * 2, bodyHeight);

		PillButton allow = new PillButton(isPairing ? "موافقة وحفظ الاقتران" : "السماح بالجلسة", PillKind.Primary);
		allow.DialogResult = (DialogResult)1;
		((Control)allow).Font = Theme.Bold(9.75f);
		int buttonTop = bodyTop + bodyHeight + Theme.Px(24f);
		int buttonW = (width - pad * 2 - Theme.Px(12f)) / 2;
		((Control)allow).Bounds = new Rectangle(pad, buttonTop, buttonW, buttonH);

		PillButton reject = new PillButton("رفض (45 ث)", PillKind.Destructive);
		reject.DialogResult = (DialogResult)2;
		((Control)reject).Font = Theme.Bold(9.75f);
		_btnReject = reject;
		((Control)_btnReject).Bounds = new Rectangle(pad + buttonW + Theme.Px(12f), buttonTop, buttonW, buttonH);

		((Control)this).Controls.Add((Control)title);
		((Control)this).Controls.Add((Control)subtitle);
		((Control)this).Controls.Add((Control)body);
		((Control)this).Controls.Add((Control)allow);
		((Control)this).Controls.Add((Control)_btnReject);
		((Form)this).AcceptButton = (IButtonControl)(object)_btnReject;
		((Form)this).CancelButton = (IButtonControl)(object)_btnReject;
		Timer val7 = new Timer();
		val7.Interval = 1000;
		_timer = val7;
		_timer.Tick += delegate
		{
			_secondsRemaining--;
			if (_secondsRemaining <= 0)
			{
				_timer.Stop();
				((Form)this).DialogResult = (DialogResult)2;
				((Form)this).Close();
			}
			else
			{
				((Control)_btnReject).Text = $"رفض ({_secondsRemaining} ث)";
			}
		};
		((Form)this).Shown += delegate
		{
			((Control)_btnReject).Focus();
			_timer.Start();
		};
		if (val == null)
		{
			val = (FormClosedEventHandler)delegate
			{
				_timer.Stop();
				((Component)(object)_timer).Dispose();
			};
		}
		((Form)this).FormClosed += val;
	}
}
