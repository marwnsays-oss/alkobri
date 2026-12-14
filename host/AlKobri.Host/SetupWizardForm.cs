using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace AlKobri.Host;

public sealed class SetupWizardForm : Form
{
	private readonly bool _preview;

	private readonly string _roomId;

	private readonly Panel[] _pages = (Panel[])(object)new Panel[4];

	private readonly Button _btnNext;

	private readonly Button _btnBack;

	private readonly Label _lblStep;

	private TextBox _txtEmail;

	private Label _lblEmailErr;

	private Label _lblCopied;

	private Label[] _deviceLines;

	private bool _deviceDone;

	private int _page;

	public bool Completed;

	public SetupWizardForm(string roomId, bool preview)
	{
		//IL_008f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0099: Expected O, but got Unknown
		//IL_00c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c6: Expected O, but got Unknown
		//IL_0120: Unknown result type (might be due to invalid IL or missing references)
		//IL_0126: Expected O, but got Unknown
		_roomId = roomId;
		_preview = preview;
		((Control)this).Text = "الكوبري بواسطة مينا عطا — الإعداد الأول";
		((Form)this).Size = new Size(640, 640);
		((Form)this).FormBorderStyle = (FormBorderStyle)1;
		((Form)this).MaximizeBox = false;
		((Form)this).StartPosition = (FormStartPosition)1;
		((Control)this).RightToLeft = (RightToLeft)1;
		((Form)this).RightToLeftLayout = true;
		((Control)this).BackColor = Color.FromArgb(15, 23, 42);
		((Control)this).ForeColor = Color.White;
		((Control)this).Font = new Font("Segoe UI", 10.5f);
		try
		{
			((Form)this).Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
		}
		catch
		{
		}
		((Control)this).Controls.Add((Control)(object)MakeHeader());
		Label val = new Label();
		((Control)val).Bounds = new Rectangle(20, 100, 585, 22);
		((Control)val).ForeColor = Color.FromArgb(148, 163, 184);
		val.TextAlign = (ContentAlignment)64;
		_lblStep = val;
		((Control)this).Controls.Add((Control)(object)_lblStep);
		for (int i = 0; i < 4; i++)
		{
			Panel[] pages = _pages;
			int num = i;
			Panel val2 = new Panel();
			((Control)val2).Bounds = new Rectangle(20, 128, 585, 380);
			((Control)val2).Visible = false;
			((Control)val2).BackColor = Color.FromArgb(15, 23, 42);
			pages[num] = val2;
			((Control)this).Controls.Add((Control)(object)_pages[i]);
		}
		BuildPage1();
		BuildPage2();
		BuildPage3();
		BuildPage4();
		_btnNext = Btn("التالي", new Rectangle(20, 530, 200, 44), Color.FromArgb(14, 165, 233));
		((Control)_btnNext).ForeColor = Color.Black;
		((Control)_btnNext).Click += delegate
		{
			OnNext();
		};
		_btnBack = Btn("رجوع", new Rectangle(505, 530, 100, 44), Color.FromArgb(51, 65, 85));
		((Control)_btnBack).Click += delegate
		{
			if (_page > 0)
			{
				ShowPage(_page - 1);
			}
		};
		((Control)this).Controls.Add((Control)(object)_btnNext);
		((Control)this).Controls.Add((Control)(object)_btnBack);
		ShowPage(0);
	}

	private static Button Btn(string t, Rectangle r, Color c)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Expected O, but got Unknown
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_0043: Expected O, but got Unknown
		Button val = new Button();
		((Control)val).Text = t;
		((Control)val).Bounds = r;
		((Control)val).BackColor = c;
		((Control)val).ForeColor = Color.White;
		((ButtonBase)val).FlatStyle = (FlatStyle)0;
		((Control)val).Font = new Font("Segoe UI", 11f, (FontStyle)1);
		Button val2 = val;
		((ButtonBase)val2).FlatAppearance.BorderSize = 0;
		return val2;
	}

	private static Label Lbl(string t, int y, int h, float size, Color col, bool bold)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Expected O, but got Unknown
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_0041: Expected O, but got Unknown
		Label val = new Label();
		((Control)val).Text = t;
		((Control)val).Bounds = new Rectangle(0, y, 585, h);
		((Control)val).ForeColor = col;
		((Control)val).Font = new Font("Segoe UI", size, (FontStyle)(bold ? 1 : 0));
		return val;
	}

	private Panel MakeHeader()
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Expected O, but got Unknown
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_003f: Expected O, but got Unknown
		//IL_00ac: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b3: Expected O, but got Unknown
		//IL_00f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0101: Expected O, but got Unknown
		//IL_0113: Unknown result type (might be due to invalid IL or missing references)
		//IL_011a: Expected O, but got Unknown
		//IL_016b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0175: Expected O, but got Unknown
		//IL_01a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ad: Expected O, but got Unknown
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_008f: Expected O, but got Unknown
		Panel val = new Panel();
		((Control)val).Bounds = new Rectangle(0, 0, 640, 96);
		((Control)val).BackColor = Color.FromArgb(30, 41, 59);
		Panel val2 = val;
		PictureBox val3 = new PictureBox();
		((Control)val3).Bounds = new Rectangle(12, 8, 80, 80);
		val3.SizeMode = (PictureBoxSizeMode)4;
		((Control)val3).BackColor = Color.Transparent;
		PictureBox val4 = val3;
		try
		{
			using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo-tight.png");
			if (stream != null)
			{
				Image val5 = Image.FromStream(stream);
				try
				{
					val4.Image = (Image)new Bitmap(val5);
				}
				finally
				{
					((IDisposable)val5)?.Dispose();
				}
			}
		}
		catch
		{
		}
		Label val6 = new Label();
		((Control)val6).Bounds = new Rectangle(100, 6, 528, 42);
		((Control)val6).BackColor = Color.Transparent;
		((Control)val6).ForeColor = Color.White;
		val6.TextAlign = (ContentAlignment)32;
		((Control)val6).Font = new Font("Segoe UI", 20f, (FontStyle)1);
		((Control)val6).Text = "الكوبري";
		Label val7 = val6;
		Label val8 = new Label();
		((Control)val8).Bounds = new Rectangle(100, 50, 528, 26);
		((Control)val8).BackColor = Color.Transparent;
		((Control)val8).ForeColor = Color.FromArgb(250, 204, 21);
		val8.TextAlign = (ContentAlignment)32;
		((Control)val8).Font = new Font("Segoe UI", 9f, (FontStyle)1);
		((Control)val8).Text = "";
		Label credit = val8;
		string creditText = "صمم هذا البرنامج (الكوبري) بواسطة مينا عطا — لدعمي عبر انستا باي: 00201221737865";
		((Control)credit).Paint += (PaintEventHandler)delegate(object s, PaintEventArgs a)
		{
			//IL_0000: Unknown result type (might be due to invalid IL or missing references)
			//IL_0006: Expected O, but got Unknown
			//IL_002e: Unknown result type (might be due to invalid IL or missing references)
			//IL_0034: Expected O, but got Unknown
			StringFormat val9 = new StringFormat();
			val9.Alignment = (StringAlignment)1;
			val9.LineAlignment = (StringAlignment)1;
			val9.FormatFlags = (StringFormatFlags)1;
			val9.SetDigitSubstitution(0, (StringDigitSubstitute)1);
			SolidBrush val10 = new SolidBrush(((Control)credit).ForeColor);
			try
			{
				a.Graphics.DrawString(creditText, ((Control)credit).Font, (Brush)(object)val10, (RectangleF)((Control)credit).ClientRectangle, val9);
			}
			finally
			{
				((IDisposable)val10)?.Dispose();
			}
		};
		((Control)val2).Controls.Add((Control)(object)val4);
		((Control)val2).Controls.Add((Control)(object)val7);
		((Control)val2).Controls.Add((Control)(object)credit);
		return val2;
	}

	private void BuildPage1()
	{
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Expected O, but got Unknown
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Expected O, but got Unknown
		Panel val = _pages[0];
		((Control)val).Controls.Add((Control)(object)Lbl("أهل\u064bا بيك في الكوبري", 10, 36, 18f, Color.White, bold: true));
		Control.ControlCollection controls = ((Control)val).Controls;
		Label val2 = new Label();
		((Control)val2).Bounds = new Rectangle(0, 60, 585, 220);
		((Control)val2).ForeColor = Color.FromArgb(226, 232, 240);
		((Control)val2).Font = new Font("Segoe UI", 12f);
		((Control)val2).Text = "الكوبري بيخل\u0651ي المساعد الذكي بتاعك يشوف شاشة جهازك ويتحكم فيه.\r\n\r\n• أول إقران محتاج موافقتك أنت من على الجهاز، ومطابقة رقم التأكيد، مرة واحدة بس.\r\n• بعدها الإقران المحفوظ بيرجع يتصل لوحده من غير نافذة موافقة جديدة طول ما البرنامج مفتوح، وتقدر تمسحه في أي وقت.\r\n• الشريط الأحمر أو قفل البرنامج = قطع كل حاجة فور\u064bا.\r\n• كل حاجة متشفرة من الطرف للطرف، وكله مجاني من غير أي كارت.\r\n\r\nهنجهزه في 3 خطوات سهلة. دوس «التالي».";
		controls.Add((Control)(object)val2);
	}

	private void BuildPage2()
	{
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Expected O, but got Unknown
		//IL_00c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cf: Expected O, but got Unknown
		//IL_010f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0119: Expected O, but got Unknown
		Panel val = _pages[1];
		((Control)val).Controls.Add((Control)(object)Lbl("الخطوة 1: تجهيز الجهاز", 10, 36, 16f, Color.White, bold: true));
		Control.ControlCollection controls = ((Control)val).Controls;
		Label val2 = new Label();
		((Control)val2).Bounds = new Rectangle(0, 52, 585, 50);
		((Control)val2).ForeColor = Color.FromArgb(148, 163, 184);
		((Control)val2).Text = "ده بيحصل لوحده على جهازك بس، ومفيش حاجة بتخرج على الإنترنت.";
		controls.Add((Control)(object)val2);
		string[] array = new string[4] { "إنشاء هوية الجهاز المحمية", "إنشاء غرفة الجهاز", "حفظ الإعدادات المحلية", "تجهيز عنوان الوسيط الخاص بيك" };
		_deviceLines = (Label[])(object)new Label[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			Label[] deviceLines = _deviceLines;
			int num = i;
			Label val3 = new Label();
			((Control)val3).Bounds = new Rectangle(20, 120 + i * 44, 545, 34);
			((Control)val3).ForeColor = Color.FromArgb(148, 163, 184);
			((Control)val3).Font = new Font("Segoe UI", 12f);
			((Control)val3).Text = "…   " + array[i];
			((Control)val3).Tag = array[i];
			deviceLines[num] = val3;
			((Control)val).Controls.Add((Control)(object)_deviceLines[i]);
		}
	}

	private void BuildPage3()
	{
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Expected O, but got Unknown
		//IL_00d6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dc: Expected O, but got Unknown
		//IL_0122: Unknown result type (might be due to invalid IL or missing references)
		//IL_0129: Expected O, but got Unknown
		//IL_0162: Unknown result type (might be due to invalid IL or missing references)
		//IL_0169: Expected O, but got Unknown
		//IL_01bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c6: Expected O, but got Unknown
		//IL_01f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fd: Expected O, but got Unknown
		//IL_0255: Unknown result type (might be due to invalid IL or missing references)
		//IL_025c: Expected O, but got Unknown
		//IL_029c: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a6: Expected O, but got Unknown
		Panel val = _pages[2];
		((Control)val).Controls.Add((Control)(object)Lbl("الخطوة 2: حساب Cloudflare المجاني", 10, 36, 16f, Color.White, bold: true));
		Control.ControlCollection controls = ((Control)val).Controls;
		Label val2 = new Label();
		((Control)val2).Bounds = new Rectangle(0, 50, 585, 70);
		((Control)val2).ForeColor = Color.FromArgb(226, 232, 240);
		((Control)val2).Text = "الوسيط بتاعك بيشتغل على حساب Cloudflare بتاعك أنت (مجاني، من غير كارت). لو معاكش حساب، دوس الزرار وسج\u0651ل.";
		controls.Add((Control)(object)val2);
		Button val3 = Btn("فتح صفحة إنشاء حساب Cloudflare مجاني", new Rectangle(0, 125, 585, 42), Color.FromArgb(249, 115, 22));
		((Control)val3).Click += delegate
		{
			try
			{
				Process.Start("https://dash.cloudflare.com/sign-up");
			}
			catch
			{
			}
		};
		((Control)val).Controls.Add((Control)(object)val3);
		Control.ControlCollection controls2 = ((Control)val).Controls;
		Label val4 = new Label();
		((Control)val4).Bounds = new Rectangle(0, 180, 585, 62);
		((Control)val4).ForeColor = Color.FromArgb(250, 204, 21);
		((Control)val4).Text = "مهم: احفظ الباسورد في مدير كلمات المرور أو في المتصفح. ما تبعتوش لأي حد، ولا للمساعد الذكي نفسه.";
		controls2.Add((Control)(object)val4);
		Control.ControlCollection controls3 = ((Control)val).Controls;
		Label val5 = new Label();
		((Control)val5).Bounds = new Rectangle(0, 252, 585, 26);
		((Control)val5).ForeColor = Color.White;
		((Control)val5).Text = "الإيميل اللي سجلت بيه في Cloudflare:";
		controls3.Add((Control)(object)val5);
		TextBox val6 = new TextBox();
		((Control)val6).Bounds = new Rectangle(0, 280, 585, 30);
		((Control)val6).BackColor = Color.FromArgb(30, 41, 59);
		((Control)val6).ForeColor = Color.White;
		((TextBoxBase)val6).BorderStyle = (BorderStyle)1;
		((Control)val6).RightToLeft = (RightToLeft)0;
		((Control)val6).Font = new Font("Segoe UI", 12f);
		_txtEmail = val6;
		((Control)_txtEmail).TextChanged += delegate
		{
			UpdateNextState();
		};
		((Control)val).Controls.Add((Control)(object)_txtEmail);
		Label val7 = new Label();
		((Control)val7).Bounds = new Rectangle(0, 314, 585, 26);
		((Control)val7).ForeColor = Color.FromArgb(248, 113, 113);
		((Control)val7).Text = "";
		_lblEmailErr = val7;
		((Control)val).Controls.Add((Control)(object)_lblEmailErr);
		Control.ControlCollection controls4 = ((Control)val).Controls;
		Label val8 = new Label();
		((Control)val8).Bounds = new Rectangle(0, 340, 585, 36);
		((Control)val8).ForeColor = Color.FromArgb(148, 163, 184);
		((Control)val8).Font = new Font("Segoe UI", 9f);
		((Control)val8).Text = "الإيميل بس بيعر\u0651ف مساعدك أنهي حساب يستخدم. هتدوس بنفسك على «السماح» في صفحة Cloudflare.";
		controls4.Add((Control)(object)val8);
	}

	private void BuildPage4()
	{
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Expected O, but got Unknown
		//IL_00bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c5: Expected O, but got Unknown
		//IL_00e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ef: Expected O, but got Unknown
		//IL_012c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0136: Expected O, but got Unknown
		//IL_0148: Unknown result type (might be due to invalid IL or missing references)
		//IL_014f: Expected O, but got Unknown
		//IL_0190: Unknown result type (might be due to invalid IL or missing references)
		//IL_019a: Expected O, but got Unknown
		//IL_01c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cb: Expected O, but got Unknown
		//IL_020b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0215: Expected O, but got Unknown
		Panel val = _pages[3];
		((Control)val).Controls.Add((Control)(object)Lbl("الخطوة 3: ابعت الرسالة للمساعد", 10, 36, 16f, Color.White, bold: true));
		Control.ControlCollection controls = ((Control)val).Controls;
		Label val2 = new Label();
		((Control)val2).Bounds = new Rectangle(0, 52, 585, 90);
		((Control)val2).ForeColor = Color.FromArgb(226, 232, 240);
		((Control)val2).Text = "دوس الزرار، وبعدين الصق الرسالة في محادثة الإنستنكت (أو المساعد الذكي) بتاعك. هو هيفهم البرنامج ويجه\u0651ز الباقي ويتصل بجهازك لوحده، وبعد كده كل ما تقوله «اتصل بالكوبري» يتصل.";
		controls.Add((Control)(object)val2);
		Button val3 = Btn("نسخ البرومت للإنستنكت", new Rectangle(0, 160, 585, 56), Color.FromArgb(34, 197, 94));
		((Control)val3).ForeColor = Color.Black;
		((Control)val3).Font = new Font("Segoe UI", 14f, (FontStyle)1);
		((Control)val3).Click += delegate
		{
			try
			{
				Clipboard.SetText(SetupWizardInfo.BuildPrompt(((Control)_txtEmail).Text, _roomId));
				((Control)_lblCopied).Text = "✔ اتنسخ. الصقه في محادثة المساعد.";
			}
			catch
			{
				((Control)_lblCopied).Text = "ماقدرتش أنسخ. جر\u0651ب تاني.";
			}
		};
		((Control)val).Controls.Add((Control)(object)val3);
		Control.ControlCollection controls2 = ((Control)val).Controls;
		Label val4 = new Label();
		((Control)val4).Bounds = new Rectangle(0, 222, 585, 56);
		((Control)val4).ForeColor = Color.FromArgb(203, 213, 225);
		((Control)val4).Font = new Font("Segoe UI", 9.5f);
		((Control)val4).Text = "تقدر تلصق البرومت ده في أي مساعد ذكي بيقدر ينفذ أوامر وينشر على Cloudflare (زي Claude أو ChatGPT أو Antigravity وغيرهم). بس الأفضل تستخدم الإنستنكت، لأنه بيحفظ الأسرار في خزنته الآمنة وبيفضل يراقب الجهاز بعد كده.";
		controls2.Add((Control)(object)val4);
		Label val5 = new Label();
		((Control)val5).Bounds = new Rectangle(0, 282, 585, 28);
		((Control)val5).ForeColor = Color.FromArgb(134, 239, 172);
		((Control)val5).Font = new Font("Segoe UI", 11f, (FontStyle)1);
		((Control)val5).Text = "";
		_lblCopied = val5;
		((Control)val).Controls.Add((Control)(object)_lblCopied);
		Control.ControlCollection controls3 = ((Control)val).Controls;
		Label val6 = new Label();
		((Control)val6).Bounds = new Rectangle(0, 316, 585, 62);
		((Control)val6).ForeColor = Color.FromArgb(148, 163, 184);
		((Control)val6).Font = new Font("Segoe UI", 9f);
		((Control)val6).Text = "الرسالة مفيهاش أي باسورد أو مفتاح سري. بعد ما المساعد يخلص، هيطلب منك تدوس «توليد رمز» في البرنامج، ونافذة موافقة هتظهر على جهازك. دوس «إنهاء» دلوقتي عشان تفتح البرنامج.";
		controls3.Add((Control)(object)val6);
	}

	private void ShowPage(int i)
	{
		_page = i;
		for (int j = 0; j < 4; j++)
		{
			((Control)_pages[j]).Visible = j == i;
		}
		((Control)_lblStep).Text = "صفحة " + (i + 1) + " من 4";
		((Control)_btnBack).Visible = i > 0 && i != 1;
		((Control)_btnNext).Text = ((i == 3) ? "إنهاء" : "التالي");
		if (i == 1 && !_deviceDone)
		{
			RunDeviceSetup();
		}
		UpdateNextState();
	}

	private void UpdateNextState()
	{
		if (_page == 1)
		{
			((Control)_btnNext).Enabled = _deviceDone;
		}
		else if (_page == 2)
		{
			bool flag = SetupWizardInfo.ValidEmail(((Control)_txtEmail).Text);
			((Control)_btnNext).Enabled = flag;
			((Control)_lblEmailErr).Text = ((((Control)_txtEmail).Text.Length > 0 && !flag) ? "اكتب الإيميل بشكل صحيح (مثال: name@gmail.com)" : "");
		}
		else
		{
			((Control)_btnNext).Enabled = true;
		}
	}

	private void RunDeviceSetup()
	{
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Expected O, but got Unknown
		((Control)_btnNext).Enabled = false;
		int step = 0;
		Timer val = new Timer();
		val.Interval = 450;
		Timer t = val;
		t.Tick += delegate
		{
			if (step < _deviceLines.Length)
			{
				((Control)_deviceLines[step]).ForeColor = Color.FromArgb(134, 239, 172);
				((Control)_deviceLines[step]).Text = "✔   " + (string)((Control)_deviceLines[step]).Tag;
				step++;
			}
			else
			{
				t.Stop();
				((Component)(object)t).Dispose();
				_deviceDone = true;
				UpdateNextState();
			}
		};
		if (_preview)
		{
			for (int num = 0; num < _deviceLines.Length; num++)
			{
				((Control)_deviceLines[num]).ForeColor = Color.FromArgb(134, 239, 172);
				((Control)_deviceLines[num]).Text = "✔   " + (string)((Control)_deviceLines[num]).Tag;
			}
			_deviceDone = true;
			UpdateNextState();
			((Component)(object)t).Dispose();
		}
		else
		{
			t.Start();
		}
	}

	private void OnNext()
	{
		if (_page < 3)
		{
			ShowPage(_page + 1);
			return;
		}
		Completed = true;
		((Form)this).Close();
	}

	public void PreviewShowPage(int i, string email)
	{
		if (email != null)
		{
			((Control)_txtEmail).Text = email;
		}
		ShowPage(i);
	}

	public void PreviewClickCopy()
	{
		((Control)_lblCopied).Text = "✔ اتنسخ. الصقه في محادثة المساعد.";
	}
}
