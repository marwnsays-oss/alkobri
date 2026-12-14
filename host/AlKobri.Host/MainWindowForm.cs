using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Media;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Windows.Forms.Layout;

namespace AlKobri.Host;

public sealed class MainWindowForm : Form
{
	private readonly DpapiHostStore _store;

	private readonly PersistedHostState _state;

	private readonly PairingAndHandshakeService _handshake;

	private readonly ITransportChannel _transport;

	private readonly ScreenTileProvider _screenProvider;

	private readonly NativeInputExecutor _inputExecutor;

	private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

	private readonly TextBox _txtRelayUrl;

	private readonly TextBox _txtRelayToken;

	private readonly TextBox _txtRoomId;

	private readonly TextBox _txtPairCode;

	private readonly Button _btnToggleListen;

	private readonly Button _btnStopSession;

	private readonly ListBox _lstPaired;

	private readonly TextBox _txtLog;

	private readonly System.Windows.Forms.Timer _frameTimer;

	private ActiveSessionBannerForm _floatingBanner;

	private ActiveSessionContext _activeSession;

	private volatile BgFsRouter _bgRouter;

	private ListBox _lstBgRoots;

	private SegmentedControl _cmbBgMode;

	private Label _lblBgStatus;

	private bool _listening;

	private volatile bool _wantListening;

	private int _reconnecting;

	private long _reconnectCount;

	private long _rxDropped;

	private long _skippedFrames;

	private int _consecRxFail;

	private SessionIo _io;

	private Label _lblHealth;

	private System.Threading.Timer _watchdog;

	private bool _forceNextKeyframe;

	private long _lastViewerActivityMs;

	private Panel _topBar;

	private Panel _body;

	private Panel _topBarLine;

	private LogoTile _logoTile;

	private Label _lblPageTitle;

	private Label _lblPageSub;

	private PillLabel _pillHost;

	private Badge _badgeSess;

	private Badge _badgeApprove;

	private Label _lblQualityValue;

	private Label _lblLogLast;

	private Label _lblModeNote;

	private CardPanel _cardStatus;

	private CardPanel _cardHost;

	private CardPanel _cardLog;

	private CardPanel _cardPair;

	private CardPanel _cardFiles;

	private Label _secStatus;

	private Label _secHost;

	private Label _secLog;

	private Label _secPair;

	private Label _secFiles;

	private int _gridRightX;

	private int _gridRightW;

	private int _gridLeftX;

	private int _gridLeftW;

	private Label _lblSessCard;

	private List<string> _logLines;

	private string _lastLogLine;

	private string _lastLogStamp;

	private int _lastLogCount;

	private Label _lblHeadCredit;

	private Label _lblCredit;

	private PictureBox _picLogo;

	private Label _lblPairedEmpty;

	private Label _lblRootsEmpty;

	public MainWindowForm()
	{
		_store = new DpapiHostStore(null);
		_state = _store.LoadOrCreate(HostCryptoPrimitives.CreateNewEcdsaP256PrivateBlob, () => Base64Url.Encode(HostCryptoPrimitives.RandomBytes(16)));
		_handshake = new PairingAndHandshakeService(_store, _state);
		_transport = new WsTransportChannel();
		_screenProvider = new ScreenTileProvider();
		_inputExecutor = new NativeInputExecutor(null, null, null);

		using (Graphics screenGraphics = Graphics.FromHwnd(IntPtr.Zero))
		{
			Theme.S = Math.Max(1f, screenGraphics.DpiX / 96f);
		}

		((Control)this).Text = "وصلة — v4.1.1 — مضيف مشاركة الشاشة والتحكم";
		try
		{
			base.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
		}
		catch
		{
		}
		if (Program.PostUpdateFile != null)
		{
			((Form)this).Shown += delegate
			{
				try
				{
					File.WriteAllText(Program.PostUpdateFile, "ok");
				}
				catch
				{
				}
			};
		}
		if (Program.AutoListen)
		{
			((Form)this).Shown += delegate
			{
				ToggleListeningAsync();
			};
		}
		((Control)this).RightToLeft = (RightToLeft)1;
		((Form)this).RightToLeftLayout = false;
		((Control)this).BackColor = Theme.WindowBg;
		((Control)this).ForeColor = Theme.TextPrimary;
		((Control)this).Font = Theme.Regular(10.5f);
		((Form)this).FormBorderStyle = (FormBorderStyle)1;
		((Form)this).MaximizeBox = false;
		((Form)this).StartPosition = (FormStartPosition)1;
		DoubleBuffered = true;
		Size wantedSize = new Size(Theme.Px(1180f), Theme.Px(806f));
		Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
		((Form)this).Size = new Size(Math.Min(wantedSize.Width, workingArea.Width - Theme.Px(20f)), Math.Min(wantedSize.Height, workingArea.Height - Theme.Px(40f)));

		_logLines = new List<string>();

		// ---------------- controls (same fields, same handlers) ----------------
		_picLogo = new PictureBox();
		_picLogo.SizeMode = (PictureBoxSizeMode)4;
		((Control)_picLogo).BackColor = Color.Transparent;
		try
		{
			Assembly executingAssembly = Assembly.GetExecutingAssembly();
			using Stream stream = executingAssembly.GetManifestResourceStream("logo-tight.png");
			if (stream != null)
			{
				Image logoImage = Image.FromStream(stream);
				try
				{
					_picLogo.Image = (Image)new Bitmap(logoImage);
				}
				finally
				{
					((IDisposable)logoImage)?.Dispose();
				}
			}
		}
		catch
		{
		}


		_lblHeadCredit = new Label();
		((Control)_lblHeadCredit).BackColor = Color.Transparent;
		((Control)_lblHeadCredit).ForeColor = Theme.TextTertiary;
		_lblHeadCredit.TextAlign = (ContentAlignment)64;
		((Control)_lblHeadCredit).Font = Theme.Regular(8.25f);
		((Control)_lblHeadCredit).Text = "";
		string headCreditText = "صمم هذا البرنامج (وصلة) — مروان سيد";
		((Control)_lblHeadCredit).Paint += (PaintEventHandler)delegate(object headSender, PaintEventArgs headArgs)
		{
			StringFormat val41 = new StringFormat();
			val41.Alignment = (StringAlignment)1;
			val41.LineAlignment = (StringAlignment)1;
			val41.FormatFlags = (StringFormatFlags)1;
			val41.SetDigitSubstitution(0, (StringDigitSubstitute)1);
			SolidBrush val42 = new SolidBrush(((Control)_lblHeadCredit).ForeColor);
			try
			{
				headArgs.Graphics.DrawString(headCreditText, ((Control)_lblHeadCredit).Font, (Brush)(object)val42, (RectangleF)((Control)_lblHeadCredit).ClientRectangle, val41);
			}
			finally
			{
				((IDisposable)val42)?.Dispose();
			}
		};


		_lblPageTitle = new Label();
		((Control)_lblPageTitle).BackColor = Color.Transparent;
		((Control)_lblPageTitle).ForeColor = Theme.TextPrimary;
		_lblPageTitle.TextAlign = (ContentAlignment)64;
		((Control)_lblPageTitle).Font = Theme.Bold(13f);
		((Control)_lblPageTitle).Text = "الشاشة الرئيسية";


		_lblSessCard = new Label();
		((Control)_lblSessCard).BackColor = Color.Transparent;
		((Control)_lblSessCard).ForeColor = Theme.TextSecondary;
		_lblSessCard.TextAlign = (ContentAlignment)64;
		((Control)_lblSessCard).Font = Theme.Regular(10f);
		((Control)_lblSessCard).Text = "بانتظار الاتصال بجهازك.";


		_lblHealth = new Label();
		((Control)_lblHealth).BackColor = Color.Transparent;
		((Control)_lblHealth).ForeColor = Theme.TextTertiary;
		_lblHealth.TextAlign = (ContentAlignment)64;
		_lblHealth.AutoEllipsis = true;
		((Control)_lblHealth).Font = Theme.Regular(8.75f);
		((Control)_lblHealth).Text = "صحة الاتصال: —";

		_btnToggleListen = new PillButton("فتح الاستقبال", PillKind.Primary);
		((Control)_btnToggleListen).Font = Theme.Bold(10f);
		((Control)_btnToggleListen).Click += delegate
		{
			ToggleListeningAsync();
		};
		_btnStopSession = new PillButton("إيقاف فوري", PillKind.Destructive);
		((Control)_btnStopSession).Font = Theme.Bold(10f);
		((Control)_btnStopSession).Enabled = false;
		((Control)_btnStopSession).Click += delegate
		{
			StopActiveSession("E_HOST_STOPPED");
		};

		_txtRelayUrl = MakePlainTextBox();
		((Control)_txtRelayUrl).Text = (string.IsNullOrEmpty(_state.RelayBaseUrl) ? "ws://127.0.0.1:8787" : _state.RelayBaseUrl);
		_txtRelayToken = MakePlainTextBox();
		_txtRelayToken.UseSystemPasswordChar = true;
		((Control)_txtRelayToken).Text = _state.RelayToken ?? string.Empty;
		_txtRoomId = MakePlainTextBox();
		((TextBoxBase)_txtRoomId).ReadOnly = true;
		((Control)_txtRoomId).ForeColor = Theme.Accent;
		((Control)_txtRoomId).Text = _state.RoomId;
		Button btnCopyRoom = new PillButton("نسخ الغرفة", PillKind.Secondary);
		((Control)btnCopyRoom).Click += delegate
		{
			CopyTextSafe(((Control)_txtRoomId).Text);
		};

		_txtPairCode = MakePlainTextBox();
		((TextBoxBase)_txtPairCode).ReadOnly = true;
		((Control)_txtPairCode).ForeColor = Theme.Success;
		((Control)_txtPairCode).Font = new Font("Consolas", 11f, (FontStyle)1, GraphicsUnit.Point);
		Button btnGenerate = new PillButton("توليد رمز", PillKind.Secondary);
		((Control)btnGenerate).Click += delegate
		{
			GeneratePairingCode();
		};
		Button btnCopyCode = new PillButton("نسخ الرمز", PillKind.Secondary);
		((Control)btnCopyCode).Click += delegate
		{
			CopyTextSafe(((Control)_txtPairCode).Text);
		};
		_lstPaired = new RowListBox();
		((Control)_lstPaired).RightToLeft = (RightToLeft)1;
		_lblPairedEmpty = new Label();
		((Control)_lblPairedEmpty).BackColor = Color.Transparent;
		((Control)_lblPairedEmpty).ForeColor = Theme.TextTertiary;
		((Control)_lblPairedEmpty).Font = Theme.Regular(9f);
		_lblPairedEmpty.TextAlign = (ContentAlignment)32;
		((Control)_lblPairedEmpty).Text = "لا يوجد مساعدون مقترنون بعد — ولّد رمز اقتران وشاركه مع مساعدك.";
		Button btnRevoke = new PillButton("إلغاء الاقتران", PillKind.Secondary);
		((Control)btnRevoke).Click += delegate
		{
			RevokeSelectedPeer();
		};

		_lblBgStatus = new Label();
		((Control)_lblBgStatus).BackColor = Color.Transparent;
		((Control)_lblBgStatus).ForeColor = Theme.TextSecondary;
		_lblBgStatus.TextAlign = (ContentAlignment)64;
		((Control)_lblBgStatus).Font = Theme.Regular(10f);
		((Control)_lblBgStatus).Text = "وضع الملفات في الخلفية: متوقف";
		_cmbBgMode = new SegmentedControl();
		((Control)_cmbBgMode).RightToLeft = (RightToLeft)1;
		_cmbBgMode.Items.Add("قراءة فقط");
		_cmbBgMode.Items.Add("قراءة وكتابة");
		_cmbBgMode.Items.Add("كامل");
		_cmbBgMode.SetItemEnabled(2, false);
		_cmbBgMode.SelectedIndex = 0;
		_lstBgRoots = new RowListBox();
		((Control)_lstBgRoots).RightToLeft = (RightToLeft)0;
		_lblRootsEmpty = new Label();
		((Control)_lblRootsEmpty).BackColor = Color.Transparent;
		((Control)_lblRootsEmpty).ForeColor = Theme.TextTertiary;
		((Control)_lblRootsEmpty).Font = Theme.Regular(9f);
		_lblRootsEmpty.TextAlign = (ContentAlignment)32;
		((Control)_lblRootsEmpty).Text = "لم تُضف أي مجلدات — أضف مجلدًا واحدًا على الأقل قبل تفعيل الوضع.";
		Button btnAddRoot = new PillButton("إضافة مجلد", PillKind.Secondary);
		((Control)btnAddRoot).Click += delegate
		{
			AddBackgroundRoot();
		};
		Button btnRemoveRoot = new PillButton("إزالة المحدد", PillKind.Secondary);
		((Control)btnRemoveRoot).Click += delegate
		{
			RemoveSelectedBackgroundRoot();
		};
		Button btnWholeDevice = new PillButton("تفعيل كل الجهاز", PillKind.Warning);
		((Control)btnWholeDevice).Click += delegate
		{
			EnableWholeDeviceMode();
		};
		Button btnDisableBg = new PillButton("إيقاف وضع الملفات", PillKind.Secondary);
		((Control)btnDisableBg).Click += delegate
		{
			DisableBackgroundMode();
		};

		_txtLog = new TextBox();
		((TextBoxBase)_txtLog).Multiline = true;
		((TextBoxBase)_txtLog).ReadOnly = true;
		_txtLog.ScrollBars = (ScrollBars)2;
		((TextBoxBase)_txtLog).BorderStyle = (BorderStyle)0;
		((Control)_txtLog).BackColor = Theme.CardBg;
		((Control)_txtLog).ForeColor = Theme.TextSecondary;
		((Control)_txtLog).Font = new Font("Consolas", 8.75f, (FontStyle)0, GraphicsUnit.Point);

		_lblCredit = new Label();
		((Control)_lblCredit).BackColor = Color.Transparent;
		((Control)_lblCredit).ForeColor = Theme.TextTertiary;
		((Control)_lblCredit).Visible = false;


		_frameTimer = new System.Windows.Forms.Timer();
		_frameTimer.Interval = 85;
		_frameTimer.Tick += delegate
		{
			OnFrameTick();
		};

		_topBar = new Panel();
		((Control)_topBar).BackColor = Theme.WindowBg;
		_topBarLine = new Panel();
		((Control)_topBarLine).BackColor = Theme.Line;
		_body = new Panel();
		((Control)_body).BackColor = Theme.WindowBg;
		((Panel)_body).AutoScroll = true;

		_logoTile = new LogoTile();

		_lblPageSub = new Label();
		((Control)_lblPageSub).BackColor = Color.Transparent;
		((Control)_lblPageSub).ForeColor = Color.FromArgb(139, 139, 154);
		_lblPageSub.TextAlign = (ContentAlignment)64;
		((Control)_lblPageSub).Font = Theme.Regular(8.25f);
		((Control)_lblPageSub).Text = "مضيف مشاركة الشاشة والتحكم";

		_pillHost = new PillLabel();
		((Control)_pillHost).Text = "المضيف متوقف";

		_badgeSess = new Badge();
		((Control)_badgeSess).Text = "متوقفة";
		_badgeSess.ShowDot = true;
		_badgeSess.ForeColor = Theme.TextSecondary;
		_badgeSess.DotColor = Theme.TextTertiary;
		_badgeSess.FillColor = Theme.RowBg;
		_badgeSess.BorderColor = Theme.Line;

		_badgeApprove = new Badge();
		((Control)_badgeApprove).Text = "دائماً مطلوبة";
		_badgeApprove.ShowDot = false;
		_badgeApprove.Icon = IconKind.Lock;
		_badgeApprove.ForeColor = Theme.TextValue;
		_badgeApprove.FillColor = Theme.RowBg;
		_badgeApprove.BorderColor = Theme.Line;

		_lblQualityValue = new Label();
		((Control)_lblQualityValue).BackColor = Color.Transparent;
		((Control)_lblQualityValue).ForeColor = Theme.TextValue;
		_lblQualityValue.TextAlign = (ContentAlignment)16;
		((Control)_lblQualityValue).Font = Theme.Regular(8.25f);
		((Control)_lblQualityValue).Text = "غير متصلة";

		_lblModeNote = new Label();
		((Control)_lblModeNote).BackColor = Color.Transparent;
		((Control)_lblModeNote).ForeColor = Theme.TextTertiary;
		_lblModeNote.TextAlign = (ContentAlignment)16;
		((Control)_lblModeNote).Font = Theme.Regular(7f);
		((Control)_lblModeNote).Text = "«كامل» محتاج دعم في المضيف — مش متاح دلوقتي";

		_lblLogLast = new Label();
		((Control)_lblLogLast).BackColor = Color.Transparent;
		((Control)_lblLogLast).ForeColor = Theme.TextTertiary;
		_lblLogLast.TextAlign = (ContentAlignment)16;
		((Control)_lblLogLast).Font = Theme.Regular(7.5f);
		((Control)_lblLogLast).Text = "آخر أمر: —";

		BuildUi(btnCopyRoom, btnGenerate, btnCopyCode, btnRevoke, btnAddRoot, btnRemoveRoot, btnWholeDevice, btnDisableBg);
		WireEvents();
		RefreshPairedList();
		_watchdog = new System.Threading.Timer(OnWatchdog, null, 3000, 3000);
	}

	private static TextBox MakePlainTextBox()
	{
		TextBox textBox = new TextBox();
		((TextBoxBase)textBox).BorderStyle = (BorderStyle)0;
		((Control)textBox).RightToLeft = (RightToLeft)0;
		((Control)textBox).Font = Theme.Regular(10f);
		((Control)textBox).ForeColor = Theme.TextPrimary;
		((Control)textBox).BackColor = Theme.FieldBg;
		return textBox;
	}

	private sealed class RowParts
	{
		public CardPanel Card;

		public Label Title;

		public Label Desc;

		public Control Value;

		public Control[] Extras;

		public int Index;

		public int Height;

		public bool Divider;

		public bool FullWidth;

		public Panel Line;
	}

	private List<RowParts> _rows;

	private static Label MakeLabel(string text, Font font, Color color, ContentAlignment align)
	{
		Label label = new Label();
		label.BackColor = Color.Transparent;
		label.ForeColor = color;
		label.Font = font;
		label.Text = text;
		label.TextAlign = align;
		label.RightToLeft = RightToLeft.Yes;
		label.AutoEllipsis = true;
		return label;
	}

	private Label MakeSectionLabel(string text)
	{
		return MakeLabel(text, Theme.Regular(8f), Theme.TextTertiary, ContentAlignment.MiddleRight);
	}

	private Label MakeRowTitle(string text)
	{
		return MakeLabel(text, Theme.Bold(9.5f), Theme.TextPrimary, ContentAlignment.MiddleRight);
	}

	private Label MakeRowDesc(string text)
	{
		return MakeLabel(text, Theme.Regular(7f), Theme.TextSecondary, ContentAlignment.MiddleRight);
	}

	private void StyleValueBox(TextBox box, float size, Color color)
	{
		((Control)box).BackColor = Theme.CardBg;
		((Control)box).ForeColor = color;
		((Control)box).Font = Theme.Regular(size);
		((TextBoxBase)box).ReadOnly = true;
	}

	private RowParts AddRow(CardPanel card, string title, Label desc, Control value, int height, bool divider, Control[] extras)
	{
		RowParts row = new RowParts();
		row.Card = card;
		row.Title = MakeRowTitle(title);
		row.Desc = desc;
		row.Value = value;
		row.Extras = extras;
		row.Height = height;
		row.Divider = divider;
		row.FullWidth = false;
		int count = 0;
		for (int i = 0; i < _rows.Count; i++)
		{
			if (_rows[i].Card == card)
			{
				count++;
			}
		}
		row.Index = count;
		((Control)card).Controls.Add((Control)row.Title);
		if (row.Desc != null)
		{
			((Control)card).Controls.Add((Control)row.Desc);
		}
		if (value != null)
		{
			((Control)card).Controls.Add(value);
		}
		if (extras != null)
		{
			for (int j = 0; j < extras.Length; j++)
			{
				((Control)card).Controls.Add(extras[j]);
			}
		}
		if (divider)
		{
			row.Line = new Panel();
			((Control)row.Line).BackColor = Theme.Separator;
			((Control)card).Controls.Add((Control)row.Line);
		}
		_rows.Add(row);
		return row;
	}

	/// <summary>Builds the whole window once: top bar + two-column card grid (no sidebar, per the Stitch reference).</summary>
	private void BuildUi(Button btnCopyRoom, Button btnGenerate, Button btnCopyCode, Button btnRevoke, Button btnAddRoot, Button btnRemoveRoot, Button btnWholeDevice, Button btnDisableBg)
	{
		((Form)this).SizeChanged += delegate
		{
			LayoutUi();
		};
		((Control)this).Controls.Add((Control)_body);
		((Control)this).Controls.Add((Control)_topBar);
		((Control)_topBar).Controls.Add((Control)_logoTile);
		((Control)_topBar).Controls.Add((Control)_lblPageTitle);
		((Control)_topBar).Controls.Add((Control)_lblPageSub);
		((Control)_topBar).Controls.Add((Control)_pillHost);
		((Control)_topBar).Controls.Add((Control)_btnStopSession);
		((Control)_topBar).Controls.Add((Control)_topBarLine);
		((Control)_lblPageTitle).Font = Theme.Bold(12f);
		((Control)_lblPageTitle).Text = "وصلة — إعدادات المضيف";
		((Control)_btnStopSession).Font = Theme.Bold(8.5f);

		_rows = new List<RowParts>();

		_secStatus = MakeSectionLabel("الحالة والتحكم");
		_secHost = MakeSectionLabel("المضيف والوسيط");
		_secLog = MakeSectionLabel("السجل");
		_secPair = MakeSectionLabel("القرار والصلاحيات");
		_secFiles = MakeSectionLabel("الملفات والتحكم");
		_cardStatus = new CardPanel();
		_cardHost = new CardPanel();
		_cardLog = new CardPanel();
		_cardPair = new CardPanel();
		_cardFiles = new CardPanel();

		((Control)_body).Controls.Add((Control)_secStatus);
		((Control)_body).Controls.Add((Control)_cardStatus);
		((Control)_body).Controls.Add((Control)_secHost);
		((Control)_body).Controls.Add((Control)_cardHost);
		((Control)_body).Controls.Add((Control)_secLog);
		((Control)_body).Controls.Add((Control)_cardLog);
		((Control)_body).Controls.Add((Control)_secPair);
		((Control)_body).Controls.Add((Control)_cardPair);
		((Control)_body).Controls.Add((Control)_secFiles);
		((Control)_body).Controls.Add((Control)_cardFiles);
		((Control)_body).Controls.Add((Control)_lblHeadCredit);
		((Control)_body).Controls.Add((Control)_lblLogLast);
		((Control)_lblHeadCredit).Font = Theme.Regular(7.5f);
		_lblHeadCredit.TextAlign = (ContentAlignment)16;

		// ---- card 1: الحالة والتحكم ----
		((Control)_lblSessCard).Font = Theme.Regular(7f);
		((Control)_lblSessCard).ForeColor = Theme.TextSecondary;
		_lblSessCard.TextAlign = (ContentAlignment)64;
		((Control)_lblHealth).Font = Theme.Regular(7f);
		((Control)_lblHealth).ForeColor = Theme.TextSecondary;
		_lblHealth.TextAlign = (ContentAlignment)64;
		AddRow(_cardStatus, "حالة الجلسة", (Label)_lblSessCard, (Control)_badgeSess, Theme.Px(54f), true, null);
		AddRow(_cardStatus, "جودة الاتصال", (Label)_lblHealth, (Control)_lblQualityValue, Theme.Px(54f), true, null);
		AddRow(_cardStatus, "الموافقة اليدوية قبل التحكم", MakeRowDesc("كل جلسة بتحتاج موافقة على الجهاز"), (Control)_badgeApprove, Theme.Px(54f), false, null);

		// ---- card 2: المضيف والوسيط ----
		StyleValueBox(_txtRelayUrl, 8.25f, Theme.TextValue);
		StyleValueBox(_txtRoomId, 8.25f, Theme.TextValue);
		StyleValueBox(_txtRelayToken, 8.25f, Theme.TextValue);
		((Control)btnCopyRoom).Text = "نسخ";
		((Control)btnCopyRoom).Font = Theme.Bold(7.5f);
		AddRow(_cardHost, "عنوان الوسيط", null, (Control)_txtRelayUrl, Theme.Px(54f), true, null);
		AddRow(_cardHost, "معرّف الغرفة", null, (Control)_txtRoomId, Theme.Px(54f), true, new Control[] { btnCopyRoom });
		AddRow(_cardHost, "رمز الجلسة", null, (Control)_txtRelayToken, Theme.Px(54f), true, null);
		((Control)_btnToggleListen).Width = Theme.Px(190f);
		((Control)_btnToggleListen).Height = Theme.Px(32f);
		AddRow(_cardHost, "فتح الاستقبال", MakeRowDesc("الاتصال بالوسيط وانتظار طلب موقّع"), (Control)_btnToggleListen, Theme.Px(54f), false, null);

		// ---- card 3: السجل ----
		((Control)_txtLog).BackColor = Theme.CardBg;
		((Control)_txtLog).ForeColor = Color.FromArgb(229, 229, 234);
		((Control)_txtLog).Font = new Font("Consolas", 8f, FontStyle.Regular, GraphicsUnit.Point);
		RowParts logRow = AddRow(_cardLog, "—", null, (Control)_txtLog, Theme.Px(104f), false, null);
		logRow.FullWidth = true;
		((Control)logRow.Title).Visible = false;
		DarkScroll.Apply((Control)_txtLog);

		// ---- card 4: القرار والصلاحيات ----
		((Control)_txtPairCode).BackColor = Theme.CardBg;
		((Control)_txtPairCode).ForeColor = Theme.Accent;
		((Control)_txtPairCode).Font = Theme.Bold(15f);
		((Control)btnCopyCode).Text = "نسخ";
		((Control)btnCopyCode).Font = Theme.Bold(7.5f);
		((Control)btnGenerate).Text = "توليد";
		((Control)btnGenerate).Font = Theme.Bold(7.5f);
		((Control)btnRevoke).Text = "إلغاء";
		((Control)btnRevoke).Font = Theme.Bold(7.5f);
		((Control)_txtPairCode).Width = Theme.Px(150f);
		((Control)_txtPairCode).Height = Theme.Px(30f);
		((Control)btnCopyCode).Width = Theme.Px(58f);
		((Control)btnGenerate).Width = Theme.Px(58f);
		((Control)btnCopyRoom).Width = Theme.Px(58f);
		AddRow(_cardPair, "رمز الإقران المؤقت", MakeRowDesc("صالح لخمس دقائق فقط بعد ذلك يُطلب رمز جديد"), (Control)_txtPairCode, Theme.Px(54f), true, new Control[] { btnCopyCode, btnGenerate });
		RowParts pairedRow = AddRow(_cardPair, "الأجهزة المقترنة", null, (Control)_lstPaired, Theme.Px(96f), false, new Control[] { btnRevoke });
		pairedRow.FullWidth = true;
		((Control)_cardPair).Controls.Add((Control)_lblPairedEmpty);
		((Control)_lblPairedEmpty).Font = Theme.Regular(7.5f);
		((Control)_lblPairedEmpty).ForeColor = Theme.TextTertiary;
		_lblPairedEmpty.TextAlign = (ContentAlignment)32;
		((Control)_lblPairedEmpty).BringToFront();

		// ---- card 5: الملفات والتحكم ----
		((Control)_cmbBgMode).Font = Theme.Bold(7.5f);
		((Control)btnAddRoot).Text = "إضافة مجلد";
		((Control)btnAddRoot).Font = Theme.Bold(7.5f);
		((Control)btnRemoveRoot).Text = "إزالة المحدد";
		((Control)btnRemoveRoot).Font = Theme.Bold(7.5f);
		((Control)btnWholeDevice).Text = "تفعيل كل الجهاز";
		((Control)btnWholeDevice).Font = Theme.Bold(7.5f);
		((Control)btnDisableBg).Text = "إيقاف وضع الملفات";
		((Control)btnDisableBg).Font = Theme.Bold(7.5f);
		((Control)btnRemoveRoot).Width = Theme.Px(122f);
		((Control)btnWholeDevice).Width = Theme.Px(130f);
		((Control)btnDisableBg).Width = Theme.Px(140f);
		((Control)btnAddRoot).Width = Theme.Px(112f);
		((Control)_lblBgStatus).Font = Theme.Regular(7f);
		((Control)_lblBgStatus).ForeColor = Theme.TextSecondary;
		_lblBgStatus.TextAlign = (ContentAlignment)64;
		((Control)_cardFiles).Controls.Add((Control)_lblModeNote);
		AddRow(_cardFiles, "وضع الوصول", (Label)_lblBgStatus, (Control)_cmbBgMode, Theme.Px(104f), true, null);
		AddRow(_cardFiles, "المجلدات المسموح بها", null, (Control)btnAddRoot, Theme.Px(54f), true, null);
		RowParts rootsRow = AddRow(_cardFiles, "المسارات المضافة", null, (Control)_lstBgRoots, Theme.Px(96f), true, null);
		rootsRow.FullWidth = true;
		((Control)_cardFiles).Controls.Add((Control)_lblRootsEmpty);
		((Control)_lblRootsEmpty).Font = Theme.Regular(7.5f);
		((Control)_lblRootsEmpty).ForeColor = Theme.TextTertiary;
		_lblRootsEmpty.TextAlign = (ContentAlignment)32;
		((Control)_lblRootsEmpty).BringToFront();
		RowParts actionsRow = AddRow(_cardFiles, "—", null, null, Theme.Px(46f), false, new Control[] { btnRemoveRoot, btnWholeDevice, btnDisableBg });
		((Control)actionsRow.Title).Visible = false;

		LayoutUi();
	}

	/// <summary>Positions the top bar, the two card columns and every row inside its card.</summary>
	private void LayoutUi()
	{
		if (_topBar == null)
		{
			return;
		}
		int width = ClientSize.Width;
		int height = ClientSize.Height;
		int pad = Theme.Px(22f);
		int topH = Theme.Px(64f);
		int gap = Theme.Px(22f);
		int colGap = Theme.Px(22f);

		((Control)_topBar).Bounds = new Rectangle(0, 0, width, topH);
		((Control)_body).Bounds = new Rectangle(0, topH, width, Math.Max(0, height - topH));
		((Control)_topBarLine).Bounds = new Rectangle(0, topH - 1, width, 1);

		int logo = Theme.Px(40f);
		((Control)_logoTile).Bounds = new Rectangle(width - pad - logo, Theme.Px(12f), logo, logo);
		int titleW = Theme.Px(430f);
		int titleX = width - pad - logo - Theme.Px(12f) - titleW;
		((Control)_lblPageTitle).Bounds = new Rectangle(titleX, Theme.Px(10f), titleW, Theme.Px(22f));
		((Control)_lblPageSub).Bounds = new Rectangle(titleX, Theme.Px(32f), titleW, Theme.Px(16f));

		int pillW = Math.Max(Theme.Px(112f), _pillHost.PreferredWidth());
		((Control)_pillHost).Bounds = new Rectangle(pad, Theme.Px(18f), pillW, Theme.Px(28f));
		((Control)_btnStopSession).Bounds = new Rectangle(pad + pillW + Theme.Px(10f), Theme.Px(15f), Theme.Px(118f), Theme.Px(34f));

		int contentW = width - pad * 2;
		int rightW = (int)Math.Round((double)(contentW - colGap) * 0.57);
		int leftW = contentW - colGap - rightW;
		int rightX = width - pad - rightW;
		int leftX = pad;
		_gridRightX = rightX;
		_gridRightW = rightW;
		_gridLeftX = leftX;
		_gridLeftW = leftW;

		int y = Theme.Px(18f);
		y = LayoutColumn(rightX, rightW, y, new CardPanel[] { _cardStatus, _cardHost, _cardLog }, new Label[] { _secStatus, _secHost, _secLog });
		int leftEnd = LayoutColumn(leftX, leftW, Theme.Px(18f), new CardPanel[] { _cardPair, _cardFiles }, new Label[] { _secPair, _secFiles });

		((Control)_lblLogLast).Bounds = new Rectangle(rightX, y - Theme.Px(20f), Theme.Px(300f), Theme.Px(16f));
		((Control)_lblLogLast).Parent = (Control)_body;

		int bottom = Math.Max(y, leftEnd) - Theme.Px(18f) + Theme.Px(14f);
		((Panel)_body).AutoScrollMinSize = new Size(0, bottom);
		((Control)_lblHeadCredit).Bounds = new Rectangle(leftX, leftEnd + Theme.Px(4f), leftW, Theme.Px(16f));

		LayoutRows();

	}

	private int LayoutColumn(int x, int colW, int top, CardPanel[] cards, Label[] sections)
	{
		int y = top;
		for (int i = 0; i < cards.Length; i++)
		{
			((Control)sections[i]).Bounds = new Rectangle(x, y, colW, Theme.Px(16f));
			y += Theme.Px(20f);
			int h = CardHeight(cards[i]);
			((Control)cards[i]).Bounds = new Rectangle(x, y, colW, h);
			y += h + Theme.Px(18f);
		}
		return y;
	}

	private int CardHeight(CardPanel card)
	{
		int h = Theme.Px(14f) + Theme.Px(14f);
		for (int i = 0; i < _rows.Count; i++)
		{
			if (_rows[i].Card == card)
			{
				h += _rows[i].Height;
			}
		}
		return h;
	}

	private void LayoutRows()
	{
		for (int i = 0; i < _rows.Count; i++)
		{
			RowParts row = _rows[i];
			CardPanel card = row.Card;
			int cw = ((Control)card).Width;
			if (cw <= 0)
			{
				continue;
			}
			int pad = Theme.Px(20f);
			int rowTop = Theme.Px(14f);
			for (int j = 0; j < i; j++)
			{
				if (_rows[j].Card == card)
				{
					rowTop += _rows[j].Height;
				}
			}
			int rowH = row.Height;
			int titleW = Math.Min(Theme.Px(300f), (int)(cw * 0.52f));
			((Control)row.Title).Bounds = new Rectangle(cw - pad - titleW, rowTop + Theme.Px(9f), titleW, Theme.Px(17f));
			if (row.Desc != null)
			{
				((Control)row.Desc).Bounds = new Rectangle(cw - pad - titleW, rowTop + Theme.Px(27f), titleW, Theme.Px(14f));
			}
			int extraGap = Theme.Px(8f);
			int extrasCount = (row.Extras == null) ? 0 : row.Extras.Length;
			int leftCursor = pad;
			for (int k = 0; k < extrasCount; k++)
			{
				Control extra = row.Extras[k];
				int eh = Theme.Px(30f);
				int ew = ((Control)extra).Width;
				if (ew <= 0 || ew > Theme.Px(200f))
				{
					ew = Theme.Px(62f);
				}
				if (!row.FullWidth)
				{
					((Control)extra).Bounds = new Rectangle(leftCursor, rowTop + (rowH - eh) / 2, ew, eh);
				}
				leftCursor += ew + extraGap;
			}
			if (row.Value != null)
			{
				if (row.FullWidth)
				{
					int fh = Math.Max(Theme.Px(28f), rowH - Theme.Px(34f));
					((Control)row.Value).Bounds = new Rectangle(pad, rowTop + Theme.Px(30f), cw - pad * 2, fh);
				}
				else
				{
					int vw = ((Control)row.Value).Width;
					int vh = ((Control)row.Value).Height;
					Badge badgeValue = row.Value as Badge;
					if (badgeValue != null)
					{
						vw = badgeValue.PreferredWidth();
						vh = Theme.Px(26f);
					}
					PillLabel pillValue = row.Value as PillLabel;
					if (pillValue != null)
					{
						vw = pillValue.PreferredWidth();
					}
					int avail = cw - pad - titleW - Theme.Px(8f) - leftCursor;
					if (row.Value == _cmbBgMode)
					{
						((Control)row.Value).Bounds = new Rectangle(pad, rowTop + Theme.Px(48f), cw - pad * 2, Theme.Px(32f));
					}
					else
					{
						if (vw <= 0 || vw > avail)
						{
							vw = Math.Max(Theme.Px(60f), avail);
						}
						((Control)row.Value).Bounds = new Rectangle(leftCursor, rowTop + (rowH - vh) / 2, vw, vh);
					}
				}
			}
			if (row.Line != null)
			{
				((Control)row.Line).Bounds = new Rectangle(0, rowTop + rowH - 1, cw, 1);
			}
			if (row.Value == _lstPaired && _lblPairedEmpty != null)
			{
				((Control)_lblPairedEmpty).Bounds = ((Control)_lstPaired).Bounds;
			}
			if (row.Value == _lstBgRoots && _lblRootsEmpty != null)
			{
				((Control)_lblRootsEmpty).Bounds = ((Control)_lstBgRoots).Bounds;
			}
			if (row.Value == _cmbBgMode && _lblModeNote != null)
			{
				((Control)_lblModeNote).Bounds = new Rectangle(pad, rowTop + Theme.Px(84f), cw - pad * 2, Theme.Px(14f));
			}
			if (row.FullWidth && row.Extras != null)
			{
				// extras of a full-width row sit on the title line, at the far left
				int cursor = pad;
				for (int k = 0; k < row.Extras.Length; k++)
				{
					int eh = Theme.Px(30f);
					int ew = ((Control)row.Extras[k]).Width;
					if (ew <= 0 || ew > Theme.Px(200f))
					{
						ew = Theme.Px(62f);
					}
					((Control)row.Extras[k]).Bounds = new Rectangle(cursor, rowTop + Theme.Px(8f), ew, eh);
					cursor += ew + extraGap;
				}
			}
		}
	}

	/// <summary>
	/// The always-on-top safety chip is kept for the case where the main window is
	/// not on screen (minimised). In normal use the in-window drawer is the only
	/// assistant view.
	/// </summary>
	private void SyncFloatingBanner()
	{
		if (_floatingBanner == null)
		{
			return;
		}
		bool want = ((Form)this).WindowState == FormWindowState.Minimized;
		try
		{
			if (want && !((Control)_floatingBanner).Visible)
			{
				((Control)_floatingBanner).Show();
			}
			else if (!want && ((Control)_floatingBanner).Visible)
			{
				((Control)_floatingBanner).Hide();
			}
		}
		catch
		{
		}
	}

	private void ReportLastCommand(string op)
	{
		string text;
		switch (op)
		{
		case "mouse_move":
			text = "تحريك الماوس";
			break;
		case "mouse_click":
			text = "نقرة ماوس";
			break;
		case "mouse_drag":
			text = "سحب بالماوس";
			break;
		case "mouse_wheel":
			text = "تمرير بعجلة الماوس";
			break;
		case "key_chord":
			text = "ضغطة كيبورد";
			break;
		case "text_type":
			text = "كتابة نص";
			break;
		case "input_batch":
			text = "دفعة إدخال";
			break;
		case "request_keyframe":
			text = "طلب تحديث الشاشة";
			break;
		case "files":
			text = "طلب على الملفات";
			break;
		default:
			text = string.IsNullOrEmpty(op) ? "أمر" : op;
			break;
		}
		string stamp = DateTime.Now.ToString("HH:mm:ss");
		try
		{
			((Control)this).BeginInvoke((Delegate)(MethodInvoker)delegate
			{
				((Control)_lblLogLast).Text = "آخر أمر: " + text + " · " + stamp;
				ControlGlow.NotifyActivity();
			});
		}
		catch
		{
		}
	}

	private void WireEvents()
	{
		//IL_00c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ca: Expected O, but got Unknown
		_handshake.LogMessage = AppendLogThreadSafe;
		_handshake.SendSignalingJson = delegate(string json)
		{
			_transport.SendJsonAsync(json);
		};
		_handshake.PromptLocalUserApproval = PromptApprovalOnUiThread;
		_handshake.SessionEstablished = OnSessionEstablishedOnUiThread;
		_handshake.SessionTerminated = delegate(string viewerSockId)
		{
			//IL_001c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0026: Expected O, but got Unknown
			((Control)this).BeginInvoke((Delegate)(MethodInvoker)delegate
			{
				if (_activeSession != null && (string.IsNullOrEmpty(viewerSockId) || _activeSession.ViewerSocketId == viewerSockId))
				{
					StopActiveSession("E_HOST_STOPPED");
				}
			});
		};
		_transport.JsonMessageReceived += delegate(string text)
		{
			try
			{
				_handshake.HandleSignalingText(text);
			}
			catch (Exception ex)
			{
				AppendLogThreadSafe("خطأ تفاوض: " + ex.Message);
			}
		};
		_transport.BinaryFrameReceived += OnEncryptedBinaryReceived;
		_transport.Disconnected += delegate
		{
			//IL_0008: Unknown result type (might be due to invalid IL or missing references)
			//IL_0012: Expected O, but got Unknown
			((Control)this).BeginInvoke((Delegate)(MethodInvoker)delegate
			{
				if (_listening || _wantListening)
				{
					StopActiveSession("NETWORK_LOST");
					_listening = false;
					UpdateStatusBanner();
					AppendLog("انقطع الاتصال بالوسيط؛ تم إيقاف التحكم وتحرير أي مفاتيح معلقة.");
					if (_wantListening)
					{
						StartReconnectLoop();
					}
				}
			});
		};
		((Form)this).FormClosing += (FormClosingEventHandler)delegate
		{
			_wantListening = false;
			try
			{
				if (_watchdog != null)
				{
					_watchdog.Dispose();
				}
			}
			catch
			{
			}
			_frameTimer.Stop();
			StopActiveSession("E_HOST_STOPPED");
			_transport.Dispose();
			_screenProvider.Dispose();
			_inputExecutor.Dispose();
		};
	}

	private async void ToggleListeningAsync()
	{
		if (_listening || _wantListening)
		{
			_wantListening = false;
			StopActiveSession("E_HOST_STOPPED");
			_listening = false;
			await _transport.CloseCleanAsync();
			UpdateStatusBanner();
			AppendLog("تم إغلاق الاستقبال يدوي\u064bا.");
			return;
		}
		_wantListening = true;
		if (Interlocked.Exchange(ref _reconnecting, 1) != 1)
		{
			bool ok = false;
			try
			{
				((Control)_btnToggleListen).Enabled = false;
				ok = await TryConnectOnceAsync();
			}
			finally
			{
				((Control)_btnToggleListen).Enabled = true;
				Interlocked.Exchange(ref _reconnecting, 0);
			}
			if (!ok && _wantListening)
			{
				StartReconnectLoop();
			}
		}
	}

	private async Task<bool> TryConnectOnceAsync()
	{
		string baseUrl = ((Control)_txtRelayUrl).Text.Trim().TrimEnd(new char[1] { '/' });
		if (string.IsNullOrEmpty(baseUrl))
		{
			return false;
		}
		_state.RelayBaseUrl = baseUrl;
		string relayToken = ((Control)_txtRelayToken).Text.Trim();
		_state.RelayToken = relayToken;
		_store.Save(_state);
		_transport.RelayToken = relayToken;
		string fullUrl = (baseUrl.Contains("/ws/room/") ? baseUrl : $"{baseUrl}/ws/room/{Uri.EscapeDataString(_state.RoomId)}?role=host&v=1");
		try
		{
			using (CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(10.0)))
			{
				await _transport.ConnectAsync(new Uri(fullUrl), cts.Token);
			}
			_listening = true;
			await _transport.SendJsonAsync(_handshake.BuildHostRegisterJson());
			UpdateStatusBanner();
			AppendLog("تم الاتصال بالوسيط في وضع انتظار الطلبات الموق\u0651عة.");
			return true;
		}
		catch (Exception ex)
		{
			string text = ex.Message ?? string.Empty;
			if (!string.IsNullOrEmpty(relayToken))
			{
				text = text.Replace(relayToken, "[REDACTED]");
			}
			AppendLog("فشل الاتصال بالوسيط: " + text);
			return false;
		}
	}

	private async void StartReconnectLoop()
	{
		if (Interlocked.Exchange(ref _reconnecting, 1) == 1)
		{
			return;
		}
		try
		{
			int delayMs = 1000;
			while (_wantListening && !((Control)this).IsDisposed)
			{
				await Task.Delay(delayMs);
				if (_wantListening && !((Control)this).IsDisposed && (!_listening || !_transport.IsOpen))
				{
					if (await TryConnectOnceAsync())
					{
						Interlocked.Increment(ref _reconnectCount);
						AppendLog("تمت إعادة الاتصال بالوسيط تلقائي\u064bا.");
						break;
					}
					delayMs = Math.Min(delayMs * 2, 30000);
					continue;
				}
				break;
			}
		}
		catch (Exception ex)
		{
			AppendLog("خطأ إعادة الاتصال: " + ex.Message);
		}
		finally
		{
			Interlocked.Exchange(ref _reconnecting, 0);
		}
	}

	private void OnWatchdog(object state)
	{
		//IL_005b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0061: Expected O, but got Unknown
		//IL_00d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dc: Expected O, but got Unknown
		//IL_0113: Unknown result type (might be due to invalid IL or missing references)
		//IL_011a: Expected O, but got Unknown
		MethodInvoker val = null;
		MethodInvoker val2 = null;
		MethodInvoker val3 = null;
		try
		{
			if (((Control)this).IsDisposed)
			{
				return;
			}
			long num = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			ActiveSessionContext activeSession = _activeSession;
			SessionIo io = _io;
			if (activeSession != null)
			{
				if (num - _lastViewerActivityMs > 15000)
				{
					AppendLogThreadSafe("المراقب: لا نبضات من المساعد؛ إنهاء الجلسة.");
					if (val == null)
					{
						val = (MethodInvoker)delegate
						{
							StopActiveSession("HEARTBEAT_TIMEOUT");
						};
					}
					((Control)this).BeginInvoke((Delegate)(object)val);
				}
				else if (io != null && io.SendStalledMs > 12000)
				{
					AppendLogThreadSafe("المراقب: الإرسال متوقف أكثر من 12 ثانية؛ إعادة بناء الاتصال.");
					_transport.Abort();
				}
			}
			else if (_wantListening && _listening && !_transport.IsOpen)
			{
				AppendLogThreadSafe("المراقب: الاتصال بالوسيط مفقود؛ إعادة الاتصال.");
				if (val2 == null)
				{
					val2 = (MethodInvoker)delegate
					{
						_listening = false;
						UpdateStatusBanner();
						StartReconnectLoop();
					};
				}
				((Control)this).BeginInvoke((Delegate)(object)val2);
			}
			else if (_wantListening && !_listening && Interlocked.CompareExchange(ref _reconnecting, 0, 0) == 0)
			{
				if (val3 == null)
				{
					val3 = (MethodInvoker)delegate
					{
						StartReconnectLoop();
					};
				}
				((Control)this).BeginInvoke((Delegate)(object)val3);
			}
			UpdateHealthLabel(num, activeSession, io);
		}
		catch
		{
		}
	}

	private void UpdateHealthLabel(long now, ActiveSessionContext sess, SessionIo io)
	{
		//IL_01f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fa: Expected O, but got Unknown
		MethodInvoker val = null;
		string text = ((sess != null) ? "جلسة نشطة" : ((_listening && _transport.IsOpen) ? "في الانتظار (متصل)" : ((!_wantListening) ? "متوقف" : "جاري إعادة الاتصال")));
		long num = ((io != null) ? (io.BulkBytes / 1024) : 0);
		long num2 = 0L;
		long num3 = ((sess != null) ? Math.Max(0L, (now - _lastViewerActivityMs) / 1000) : 0);
		long num4 = Interlocked.Read(ref _skippedFrames) + (io?.DroppedBulk ?? 0);
		string text2 = "صحة الاتصال: " + text + "  |  طابور الإرسال: " + num + " ك.ب  |  لقطات متخطاة: " + num4 + "  |  حزم مرفوضة: " + Interlocked.Read(ref _rxDropped) + "  |  إعادة اتصال: " + Interlocked.Read(ref _reconnectCount) + "  |  آخر نبضة: " + num3 + " ث" + ((num2 > 0) ? "" : "");
		Color col = Color.FromArgb(148, 163, 184);
		if (sess != null && num3 > 5)
		{
			col = Color.FromArgb(250, 204, 21);
		}
		else if (sess != null)
		{
			col = Color.FromArgb(134, 239, 172);
		}
		else if (_wantListening && !_listening)
		{
			col = Color.FromArgb(251, 146, 60);
		}
		try
		{
			if (val == null)
			{
				val = (MethodInvoker)delegate
				{
					((Control)_lblHealth).Text = text2;
					((Control)_lblHealth).ForeColor = col;
				};
			}
			((Control)this).BeginInvoke((Delegate)(object)val);
		}
		catch
		{
		}
	}

	private void GeneratePairingCode()
	{
		if (!_listening)
		{
			AppendLog("افتح الاستقبال أول\u064bا قبل توليد رمز الاقتران.");
			return;
		}
		((Control)_txtPairCode).Text = _handshake.CreatePairingSecretBase64Url();
		AppendLog("تم توليد رمز اقتران مؤقت صالح لمدة 5 دقائق ولمرة واحدة.");
	}

	private void RevokeSelectedPeer()
	{
		int selectedIndex = ((ListControl)_lstPaired).SelectedIndex;
		if (selectedIndex >= 0 && selectedIndex < _state.PairedAssistants.Count)
		{
			PairedAssistantEntry pairedAssistantEntry = _state.PairedAssistants[selectedIndex];
			_state.PairedAssistants.RemoveAt(selectedIndex);
			_store.Save(_state);
			if (_activeSession != null && _activeSession.ViewerPeerId == pairedAssistantEntry.PeerId)
			{
				StopActiveSession("E_UNPAIRED_PEER");
			}
			RefreshPairedList();
			AppendLog("تم إلغاء اقتران المساعد: " + pairedAssistantEntry.Label);
		}
	}

	private bool PromptApprovalOnUiThread(bool isPairing, string label, string peerId, string sas)
	{
		if (((Control)this).InvokeRequired)
		{
			return (bool)((Control)this).Invoke((Delegate)(Func<bool>)(() => ShowApprovalModal(isPairing, label, peerId, sas)));
		}
		return ShowApprovalModal(isPairing, label, peerId, sas);
	}

	private bool ShowApprovalModal(bool isPairing, string label, string peerId, string sas)
	{
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Expected O, but got Unknown
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_0073: Invalid comparison between Unknown and I4
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_005c: Invalid comparison between Unknown and I4
		//IL_0066: Unknown result type (might be due to invalid IL or missing references)
		//IL_0070: Expected O, but got Unknown
		SystemSounds.Exclamation.Play();
		System.Windows.Forms.Timer val = new System.Windows.Forms.Timer();
		val.Interval = 2000;
		val.Tick += delegate
		{
			SystemSounds.Exclamation.Play();
		};
		val.Start();
		try
		{
			LocalApprovalDialog localApprovalDialog = new LocalApprovalDialog(isPairing, label, peerId, sas);
			try
			{
				DialogResult val2 = ((Form)localApprovalDialog).ShowDialog((IWin32Window)(object)this);
				if ((int)val2 == 1)
				{
					((Control)this).BeginInvoke((Delegate)new MethodInvoker(RefreshPairedList));
				}
				return (int)val2 == 1;
			}
			finally
			{
				((IDisposable)(object)localApprovalDialog)?.Dispose();
			}
		}
		finally
		{
			val.Stop();
			((Component)(object)val).Dispose();
		}
	}

	private void OnSessionEstablishedOnUiThread(ActiveSessionContext ctx)
	{
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Expected O, but got Unknown
		((Control)this).BeginInvoke((Delegate)(MethodInvoker)delegate
		{
			StopActiveSession("SUPERSEDED");
			_activeSession = ctx;
			_consecRxFail = 0;
			SessionIo io = _io;
			_io = new SessionIo(_transport, ctx.Cipher, ProcessSessionCommand);
			io?.Dispose();
			_inputExecutor.ResumeInput();
			_forceNextKeyframe = true;
			_lastViewerActivityMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			_floatingBanner = new ActiveSessionBannerForm();
			_floatingBanner.SetAssistantLabel(ctx.ViewerLabel);
			_floatingBanner.StopClicked += delegate
			{
				StopActiveSession("E_HOST_STOPPED");
			};
			SyncFloatingBanner();
			UpdateStatusBanner();
			_frameTimer.Start();
			SendImmediateScreenMetaAndKeyframe();
			AppendLog("بدأت جلسة التحكم بموافقتك المحلية مع: " + ctx.ViewerLabel);
		});
	}

	private void OnFrameTick()
	{
		ActiveSessionContext activeSession = _activeSession;
		SessionIo io = _io;
		if (activeSession == null || io == null)
		{
			return;
		}
		long num = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		if (num - _lastViewerActivityMs > 15000)
		{
			AppendLog("انقطعت نبضات الجلسة؛ تم قطع التحكم تلقائي\u064bا وتحرير المفاتيح.");
			StopActiveSession("HEARTBEAT_TIMEOUT");
			return;
		}
		_inputExecutor.SweepExpiredLeases();
		if (io.Congested)
		{
			Interlocked.Increment(ref _skippedFrames);
			return;
		}
		try
		{
			ScreenFrameCaptureResult screenFrameCaptureResult = _screenProvider.CaptureNext(_forceNextKeyframe);
			bool forceNextKeyframe = _forceNextKeyframe;
			_forceNextKeyframe = false;
			if (screenFrameCaptureResult.DimensionsChanged || forceNextKeyframe)
			{
				byte[] plain = WireFrameCodec.EncodeScreenMeta(screenFrameCaptureResult.FrameId, screenFrameCaptureResult.OriginX, screenFrameCaptureResult.OriginY, screenFrameCaptureResult.Width, screenFrameCaptureResult.Height, screenFrameCaptureResult.DpiPercent, 0, 1);
				io.EnqueueControl(plain);
			}
			if (screenFrameCaptureResult.ChangedTiles.Count > 0)
			{
				List<byte[]> list = WireFrameCodec.EncodeTileChunks(screenFrameCaptureResult.FrameId, forceNextKeyframe, screenFrameCaptureResult.ChangedTiles, 60000);
				for (int i = 0; i < list.Count; i++)
				{
					if (!io.EnqueueBulk(list[i], force: false))
					{
						_forceNextKeyframe = true;
						break;
					}
				}
			}
			byte[] plain2 = WireFrameCodec.EncodeCursorPos(screenFrameCaptureResult.CursorX, screenFrameCaptureResult.CursorY, visible: true);
			io.EnqueueCursor(plain2);
		}
		catch (Exception ex)
		{
			AppendLog("تنبيه التقاط الشاشة: " + ex.Message);
		}
	}

	private void SendImmediateScreenMetaAndKeyframe()
	{
		OnFrameTick();
	}

	private void OnEncryptedBinaryReceived(byte[] wireBytes)
	{
		ActiveSessionContext activeSession = _activeSession;
		SessionIo io = _io;
		if (activeSession == null || io == null)
		{
			return;
		}
		byte[] array;
		try
		{
			array = activeSession.Cipher.Open(wireBytes);
			_consecRxFail = 0;
		}
		catch (ProtocolException ex)
		{
			Interlocked.Increment(ref _rxDropped);
			if (!(ex.Code == "E_REPLAY_DETECTED") && !(ex.Code == "E_STALE_EPOCH") && !(ex.Code == "E_HOST_STOPPED"))
			{
				RegisterBadPacket(ex.Message);
			}
			return;
		}
		catch (Exception ex2)
		{
			Interlocked.Increment(ref _rxDropped);
			RegisterBadPacket(ex2.Message);
			return;
		}
		if (array.Length == 0)
		{
			return;
		}
		_lastViewerActivityMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		switch (array[0])
		{
		case 4:
			try
			{
				ulong echoTsMs = WireFrameCodec.DecodePing(array);
				io.EnqueueControl(WireFrameCodec.EncodePong(echoTsMs, 0u));
				break;
			}
			catch (Exception)
			{
				Interlocked.Increment(ref _rxDropped);
				break;
			}
		case 16:
		case 32:
			io.EnqueueCommand(array);
			break;
		}
	}

	private void RegisterBadPacket(string detail)
	{
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Expected O, but got Unknown
		MethodInvoker val = null;
		int num = Interlocked.Increment(ref _consecRxFail);
		if (num < 5)
		{
			return;
		}
		AppendLogThreadSafe("تم رفض عدة حزم غير صالحة متتالية وإنهاء الجلسة: " + detail);
		if (val == null)
		{
			val = (MethodInvoker)delegate
			{
				StopActiveSession("E_SIG_INVALID");
			};
		}
		((Control)this).BeginInvoke((Delegate)(object)val);
	}

	private void ProcessSessionCommand(byte[] plain)
	{
		SessionIo io = _io;
		if (io == null || plain == null || plain.Length == 0)
		{
			return;
		}
		switch (plain[0])
		{
		case 32:
		{
			BgFsRouter bgRouter = _bgRouter;
			byte[] plain2 = ((bgRouter != null) ? bgRouter.HandleFrame(plain) : BgFrames.EncodeResult(0u, 8, new BgObject().Set("error", "background file mode is not enabled"), null));
			io.EnqueueBulk(plain2, force: true);
			ReportLastCommand("files");
			break;
		}
		case 16:
		{
			string text = Encoding.UTF8.GetString(plain, 1, plain.Length - 1);
			Dictionary<string, object> dictionary = _json.Deserialize<Dictionary<string, object>>(text);
			if (dictionary == null)
			{
				break;
			}
			uint cmdId = Convert.ToUInt32(dictionary["cmd_id"]);
			string text2 = Convert.ToString(dictionary["op"]);
			ReportLastCommand(text2);
			if (text2 == "request_keyframe")
			{
				_forceNextKeyframe = true;
				io.EnqueueControl(WireFrameCodec.EncodeInputAck(cmdId, 0, 0, 0));
				break;
			}
			Rectangle bounds = Screen.PrimaryScreen.Bounds;
			Rectangle virtualScreen = SystemInformation.VirtualScreen;
			InputExecutionResult inputExecutionResult = _inputExecutor.ExecuteCommand(dictionary, bounds, virtualScreen);
			io.EnqueueControl(WireFrameCodec.EncodeInputAck(cmdId, inputExecutionResult.AckStatus, inputExecutionResult.InsertedCount, inputExecutionResult.ExpectedCount));
			if (text2 == "input_batch" && dictionary.TryGetValue("keyframe_after", out var value) && value != null && (Convert.ToString(value) == "true" || Convert.ToString(value) == "True"))
			{
				_forceNextKeyframe = true;
			}
			break;
		}
		}
	}

	private void StopActiveSession(string reasonCode)
	{
		_frameTimer.Stop();
		_inputExecutor.StopInput();
		if (_floatingBanner != null)
		{
			((Form)_floatingBanner).Close();
			((Component)(object)_floatingBanner).Dispose();
			_floatingBanner = null;
		}
		ActiveSessionContext activeSession = _activeSession;
		_activeSession = null;
		SessionIo io = _io;
		_io = null;
		io?.Dispose();
		if (activeSession != null)
		{
			try
			{
				if (reasonCode != "NETWORK_LOST" && reasonCode != "SUPERSEDED")
				{
					string jsonText = _handshake.BuildSessionEndJson(activeSession.ViewerSocketId, activeSession.SessionId, reasonCode);
					_transport.SendJsonAsync(jsonText);
				}
			}
			catch
			{
			}
			activeSession.Cipher.Dispose();
		}
		UpdateStatusBanner();
	}

	private void UpdateStatusBanner()
	{
		ControlGlow.Sync(_activeSession != null, delegate { StopActiveSession("E_HOST_STOPPED"); });
		if (_activeSession != null)
		{
			SetBadge(_badgeSess, "نشطة", Theme.Success, Theme.SuccessBg, Theme.SuccessBorder, true);
			((Control)_lblSessCard).Text = "تحكم نشط: " + _activeSession.ViewerLabel;
			((Control)_lblQualityValue).Text = "متصلة";
			((Control)_lblPageTitle).Text = "وصلة — قيد التحكم";
			SetPill(_pillHost, "قيد التحكم", Theme.Warning, Color.FromArgb(38, 28, 12), Color.FromArgb(74, 52, 20));
			((Control)_btnStopSession).Enabled = true;
			((Control)_btnToggleListen).Text = "إيقاف الاستقبال والاتصال";
		}
		else if (_listening)
		{
			SetBadge(_badgeSess, "في انتظار الطلب", Theme.AccentText, Theme.AccentSoft, Theme.Accent, true);
			((Control)_lblSessCard).Text = "الجهاز متصل بالوسيط وبينتظر طلب موقّع.";
			((Control)_lblQualityValue).Text = "متصلة";
			((Control)_lblPageTitle).Text = "وصلة — إعدادات المضيف";
			SetPill(_pillHost, "المضيف يعمل", Theme.Success, Theme.SuccessBg, Theme.SuccessBorder);
			((Control)_btnStopSession).Enabled = false;
			((Control)_btnToggleListen).Text = "إيقاف الاستقبال";
		}
		else
		{
			SetBadge(_badgeSess, "متوقفة", Theme.TextSecondary, Theme.RowBg, Theme.Line, true);
			((Control)_lblSessCard).Text = "بانتظار الاتصال بجهازك.";
			((Control)_lblQualityValue).Text = "غير متصلة";
			((Control)_lblPageTitle).Text = "وصلة — إعدادات المضيف";
			SetPill(_pillHost, "المضيف متوقف", Theme.TextSecondary, Theme.RowBg, Theme.Line);
			((Control)_btnStopSession).Enabled = false;
			((Control)_btnToggleListen).Text = "فتح الاستقبال";
		}
		((Control)_badgeSess).Width = _badgeSess.PreferredWidth();
		if (_topBar != null)
		{
			LayoutUi();
		}
	}

	private static void SetBadge(Badge badge, string text, Color fore, Color fill, Color border, bool dot)
	{
		((Control)badge).Text = text;
		badge.ForeColor = fore;
		badge.DotColor = fore;
		badge.FillColor = fill;
		badge.BorderColor = border;
		badge.ShowDot = dot;
		badge.Invalidate();
	}

	private static void SetPill(PillLabel pill, string text, Color fore, Color fill, Color border)
	{
		((Control)pill).Text = text;
		pill.ForeColor = fore;
		pill.DotColor = fore;
		pill.FillColor = fill;
		pill.BorderColor = border;
		pill.Invalidate();
	}

	private void RefreshPairedList()
	{
		_lstPaired.Items.Clear();
		if (_lblPairedEmpty != null)
		{
			((Control)_lblPairedEmpty).Visible = _state.PairedAssistants.Count == 0;
		}
		for (int i = 0; i < _state.PairedAssistants.Count; i++)
		{
			PairedAssistantEntry pairedAssistantEntry = _state.PairedAssistants[i];
			_lstPaired.Items.Add((object)$"{pairedAssistantEntry.Label}  [{pairedAssistantEntry.PeerId.Substring(0, Math.Min(12, pairedAssistantEntry.PeerId.Length))}...]");
		}
	}

	private static void CopyTextSafe(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		try
		{
			Clipboard.SetText(text);
		}
		catch
		{
		}
	}

	private void AppendLogThreadSafe(string line)
	{
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Expected O, but got Unknown
		MethodInvoker val = null;
		if (((Control)this).IsDisposed)
		{
			return;
		}
		if (((Control)this).InvokeRequired)
		{
			if (val == null)
			{
				val = (MethodInvoker)delegate
				{
					AppendLog(line);
				};
			}
			((Control)this).BeginInvoke((Delegate)(object)val);
		}
		else
		{
			AppendLog(line);
		}
	}

	private void AppendLog(string line)
	{
		if (_logLines == null)
		{
			_logLines = new List<string>();
		}
		if (_logLines.Count > 0 && _lastLogLine == line)
		{
			_lastLogCount++;
			_logLines[_logLines.Count - 1] = string.Format("[{0}] {1}  (×{2})", _lastLogStamp, line, _lastLogCount);
		}
		else
		{
			_lastLogLine = line;
			_lastLogCount = 1;
			_lastLogStamp = DateTime.Now.ToString("HH:mm:ss");
			_logLines.Add(string.Format("[{0}] {1}", _lastLogStamp, line));
			if (_logLines.Count > 400)
			{
				_logLines.RemoveAt(0);
			}
		}
		((TextBoxBase)_txtLog).Text = string.Join("\r\n", _logLines.ToArray());
		((TextBoxBase)_txtLog).SelectionStart = ((TextBoxBase)_txtLog).TextLength;
		((TextBoxBase)_txtLog).ScrollToCaret();
	}

	private void AddBackgroundRoot()
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Expected O, but got Unknown
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Invalid comparison between Unknown and I4
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bb: Invalid comparison between Unknown and I4
		string text = null;
		FolderBrowserDialog val = new FolderBrowserDialog();
		try
		{
			val.Description = "اختر مجلد مشروع واحد تسمح به لوضع الملفات في الخلفية";
			val.ShowNewFolderButton = false;
			if ((int)((CommonDialog)val).ShowDialog((IWin32Window)(object)this) != 1)
			{
				return;
			}
			text = val.SelectedPath;
		}
		finally
		{
			((IDisposable)val)?.Dispose();
		}
		if (string.IsNullOrEmpty(text) || !Directory.Exists(text))
		{
			AppendLog("وضع الملفات: اختر مجلد\u064bا موجود\u064bا.");
			return;
		}
		bool flag = _cmbBgMode.SelectedIndex == 1;
		string text2 = (flag ? "قراءة + كتابة" : "قراءة فقط");
		DialogResult val2 = MessageBox.Show((IWin32Window)(object)this, "إضافة هذا المجلد لوضع الملفات في الخلفية؟\n\nالمجلد: " + text + "\nالوضع: " + text2 + "\n\nملفات هذا المجلد فقط وما تحته، بدون تشغيل برامج. أي مجلد آخر مرتبط بالمشروع لازم تضيفه بنفسك بشكل منفصل. قبل أي تعديل بتتحفظ نسخة احتياطية في نفس المجلد.", "تأكيد إضافة مجلد", (MessageBoxButtons)4, (MessageBoxIcon)48);
		if ((int)val2 != 6)
		{
			return;
		}
		try
		{
			BgFsRouter bgFsRouter = _bgRouter;
			if (bgFsRouter == null)
			{
				bgFsRouter = new BgFsRouter();
			}
			string text3 = bgFsRouter.AddRoot(text, flag, allowInPlaceEdit: true);
			_bgRouter = bgFsRouter;
			RefreshBackgroundRootsUi();
			AppendLog("تمت إضافة المجلد (" + text2 + "): " + text + " باسم: " + text3);
		}
		catch (Exception ex)
		{
			AppendLog("رفض إضافة المجلد: " + ex.Message);
		}
	}

	private void EnableWholeDeviceMode()
	{
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Invalid comparison between Unknown and I4
		bool flag = _cmbBgMode.SelectedIndex == 1;
		string text = (flag ? "قراءة + كتابة" : "قراءة فقط");
		DialogResult val = MessageBox.Show((IWin32Window)(object)this, "تفعيل وضع الملفات في الخلفية على كل الجهاز؟\n\nالوضع: " + text + "\n\nالمساعد يقدر يوصل لأي ملف في الأقراص الثابتة اللي حسابك ويندوز يسمحله بيها، من غير ما تختار مجلد. بدون تشغيل برامج. قبل أي تعديل بتتحفظ نسخة احتياطية في نفس المجلد، ولا بيتمسح أي ملف تلقائي\u064bا. بيفضل شغال لحد ما تضغط إيقاف أو تقفل البرنامج.", "تأكيد وضع كل الجهاز", (MessageBoxButtons)4, (MessageBoxIcon)48);
		if ((int)val != 6)
		{
			return;
		}
		try
		{
			BgFsRouter bgFsRouter = new BgFsRouter();
			string[] notes;
			string[] array = bgFsRouter.AddAllFixedDrives(flag, allowInPlaceEdit: true, out notes);
			if (array.Length == 0)
			{
				AppendLog("وضع كل الجهاز: مفيش أقراص ثابتة جاهزة.");
				return;
			}
			_bgRouter = bgFsRouter;
			RefreshBackgroundRootsUi();
			((Control)_lblBgStatus).Text = "وضع الملفات في الخلفية: كل الجهاز (" + text + ") — الأقراص: " + string.Join(" ", array);
			AppendLog("تم تفعيل وضع كل الجهاز (" + text + "): " + string.Join(", ", array));
			string[] array2 = notes;
			foreach (string text2 in array2)
			{
				AppendLog("وضع كل الجهاز: " + text2);
			}
		}
		catch (Exception ex)
		{
			AppendLog("رفض وضع كل الجهاز: " + ex.Message);
		}
	}

	private void RemoveSelectedBackgroundRoot()
	{
		BgFsRouter bgRouter = _bgRouter;
		if (bgRouter != null && _lstBgRoots.SelectedItem != null)
		{
			string text = _lstBgRoots.SelectedItem.ToString();
			int num = text.IndexOf(" = ");
			string text2 = ((num > 0) ? text.Substring(0, num) : text);
			bgRouter.RemoveRoot(text2);
			if (bgRouter.Count == 0)
			{
				_bgRouter = null;
			}
			RefreshBackgroundRootsUi();
			AppendLog("تمت إزالة المجلد: " + text2);
		}
	}

	private void RefreshBackgroundRootsUi()
	{
		_lstBgRoots.Items.Clear();
		if (_lblRootsEmpty != null)
		{
			((Control)_lblRootsEmpty).Visible = _bgRouter == null;
		}
		BgFsRouter bgRouter = _bgRouter;
		if (bgRouter == null)
		{
			((Control)_lblBgStatus).Text = "وضع الملفات في الخلفية: متوقف";
			return;
		}
		string[] array = bgRouter.Describe();
		foreach (string text in array)
		{
			_lstBgRoots.Items.Add((object)text);
		}
		((Control)_lblBgStatus).Text = "وضع الملفات في الخلفية: شغ\u0651ال على " + bgRouter.Count + " مجلد";
	}

	private void DisableBackgroundMode()
	{
		_bgRouter = null;
		RefreshBackgroundRootsUi();
		AppendLog("تم إيقاف وضع الملفات في الخلفية لكل المجلدات.");
	}

	private static Button MakeButton(string text, Rectangle bounds, Color back)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Expected O, but got Unknown
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_0043: Expected O, but got Unknown
		Button val = new Button();
		((Control)val).Text = text;
		((Control)val).Bounds = bounds;
		((Control)val).BackColor = back;
		((Control)val).ForeColor = Color.White;
		((ButtonBase)val).FlatStyle = (FlatStyle)0;
		((Control)val).Font = new Font("Segoe UI", 9f, (FontStyle)1);
		Button val2 = val;
		((ButtonBase)val2).FlatAppearance.BorderSize = 0;
		return val2;
	}
}
