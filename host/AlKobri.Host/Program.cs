using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace AlKobri.Host;

public static class Program
{
	public static string PostUpdateFile;

	public static bool AutoListen;

	private static bool IsElevatedProcess()
	{
		try
		{
			using WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent();
			return new WindowsPrincipal(ntIdentity).IsInRole(WindowsBuiltInRole.Administrator);
		}
		catch
		{
			return true;
		}
	}

	[STAThread]
	public static int Main(string[] args)
	{
		NativeInputExecutor.EnablePerMonitorDpiAwareness();
		if (args != null && args.Length > 0 && args[0] == "--self-test")
		{
			return RunOfflineSelfTest();
		}
		if (args != null && args.Length > 3 && args[0] == "--updater-selftest")
		{
			return Updater.SelfTest(args[1], args[2], args[3]);
		}
		if (args != null && args.Length > 1 && args[0] == "--wizard-shots")
		{
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			return WizardShots(args[1]);
		}
		if (args != null && args.Length > 1 && args[0] == "--updater-hold")
		{
			Thread.Sleep(int.Parse(args[1]) * 1000);
			return 0;
		}
		if (args != null && args.Length > 1 && args[0] == "--post-update")
		{
			PostUpdateFile = args[1];
			Updater.CleanupOldBestEffort();
		}
		else
		{
			Updater.CleanupOldBestEffort();
			if (Updater.TryUpdateAtStartup())
			{
				return 0;
			}
		}
		if ((args == null || args.Length <= 0 || !(args[0] == "--elevated")) && !IsElevatedProcess())
		{
			try
			{
				ProcessStartInfo processStartInfo = new ProcessStartInfo(Updater.SelfPath(), "--elevated");
				processStartInfo.Verb = "runas";
				processStartInfo.UseShellExecute = true;
				Process.Start(processStartInfo);
				return 0;
			}
			catch (Win32Exception)
			{
			}
			catch
			{
			}
		}
		AutoListen = true;
		Application.EnableVisualStyles();
		Application.SetCompatibleTextRenderingDefault(false);
		if (!SetupWizardInfo.IsDone())
		{
			RunFirstRunWizard();
		}
		Application.Run((Form)(object)new MainWindowForm());
		return 0;
	}

	private static void RunFirstRunWizard()
	{
		try
		{
			DpapiHostStore dpapiHostStore = new DpapiHostStore(null);
			PersistedHostState persistedHostState = dpapiHostStore.LoadOrCreate(HostCryptoPrimitives.CreateNewEcdsaP256PrivateBlob, () => Base64Url.Encode(HostCryptoPrimitives.RandomBytes(16)));
			if (string.IsNullOrEmpty(persistedHostState.RelayBaseUrl) || persistedHostState.RelayBaseUrl.StartsWith("ws://127.0.0.1"))
			{
				persistedHostState.RelayBaseUrl = SetupWizardInfo.RelayWssUrl(persistedHostState.RoomId);
				dpapiHostStore.Save(persistedHostState);
			}
			SetupWizardForm setupWizardForm = new SetupWizardForm(persistedHostState.RoomId, preview: false);
			Application.Run((Form)(object)setupWizardForm);
			if (setupWizardForm.Completed)
			{
				SetupWizardInfo.MarkDone(null);
			}
		}
		catch
		{
		}
	}

	private static int WizardShots(string dir)
	{
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_006e: Expected O, but got Unknown
		Directory.CreateDirectory(dir);
		SetupWizardForm setupWizardForm = new SetupWizardForm("AbCdEfGhIjKlMnOpQrStUw", preview: true);
		((Control)setupWizardForm).Show();
		string[] array = new string[4] { null, null, "user@example.com", null };
		for (int i = 0; i < 4; i++)
		{
			setupWizardForm.PreviewShowPage(i, array[i]);
			if (i == 3)
			{
				setupWizardForm.PreviewClickCopy();
			}
			Application.DoEvents();
			Thread.Sleep(300);
			Application.DoEvents();
			Bitmap val = new Bitmap(((Control)setupWizardForm).Width, ((Control)setupWizardForm).Height);
			try
			{
				((Control)setupWizardForm).DrawToBitmap(val, new Rectangle(0, 0, ((Control)setupWizardForm).Width, ((Control)setupWizardForm).Height));
				((Image)val).Save(Path.Combine(dir, "wizard-" + (i + 1) + ".png"), ImageFormat.Png);
			}
			finally
			{
				((IDisposable)val)?.Dispose();
			}
		}
		File.WriteAllText(Path.Combine(dir, "prompt.txt"), SetupWizardInfo.BuildPrompt("user@example.com", "AbCdEfGhIjKlMnOpQrStUw"), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		File.WriteAllText(Path.Combine(dir, "relay.txt"), SetupWizardInfo.RelayWssUrl("AbCdEfGhIjKlMnOpQrStUw"));
		((Form)setupWizardForm).Close();
		return 0;
	}

	private static int RunOfflineSelfTest()
	{
		byte[] array = HostCryptoPrimitives.CreateNewEcdsaP256PrivateBlob();
		byte[] array2 = HostCryptoPrimitives.ExportPublicSpkiFromCngBlob(array);
		byte[] transcript = TranscriptBuilder.HostRegister("room_selftest_123456", array2, pairingOpen: true, 1700000000000uL);
		byte[] sig = HostCryptoPrimitives.SignTranscript(array, transcript);
		if (!HostCryptoPrimitives.VerifyTranscript(array2, transcript, sig))
		{
			return 2;
		}
		P256EcdhMath.GenerateEphemeralKeyPair(out var privScalar, out var pubSpki);
		P256EcdhMath.GenerateEphemeralKeyPair(out var privScalar2, out var pubSpki2);
		byte[] array3 = P256EcdhMath.DeriveSharedSecretBigEndian(privScalar, pubSpki2);
		byte[] b = P256EcdhMath.DeriveSharedSecretBigEndian(privScalar2, pubSpki);
		if (!HostCryptoPrimitives.FixedTimeEquals(array3, b))
		{
			return 3;
		}
		byte[] nonceH = HostCryptoPrimitives.RandomBytes(16);
		byte[] nonceV = HostCryptoPrimitives.RandomBytes(16);
		using (ManagedAes256Gcm managedAes256Gcm = new ManagedAes256Gcm(array3))
		{
			byte[] iv = HostCryptoPrimitives.RandomBytes(12);
			byte[] bytes = Encoding.ASCII.GetBytes("AAD-TEST-14BYT");
			byte[] bytes2 = Encoding.UTF8.GetBytes("اختبار تشفير الكوبري");
			byte[] array4 = managedAes256Gcm.EncryptWithTag(iv, bytes, bytes2);
			byte[] b2 = managedAes256Gcm.DecryptAndVerify(iv, bytes, array4, 0, array4.Length);
			if (!HostCryptoPrimitives.FixedTimeEquals(bytes2, b2))
			{
				return 7;
			}
		}
		using (HostSessionCipher hostSessionCipher = new HostSessionCipher(array3, nonceH, nonceV, "selftest_sid"))
		{
			byte[] array5 = hostSessionCipher.Seal(WireFrameCodec.EncodeScreenMeta(1u, 0, 0, 1920, 1080, 125, 0, 1));
			if (array5.Length != 51)
			{
				return 8;
			}
		}
		List<WinInputStruct[]> calls = new List<WinInputStruct[]>();
		using (NativeInputExecutor nativeInputExecutor = new NativeInputExecutor(null, delegate(WinInputStruct[] batch)
		{
			calls.Add(batch);
			return (uint)batch.Length;
		}, () => true))
		{
			nativeInputExecutor.ResumeInput();
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			dictionary["cmd_id"] = 1;
			dictionary["op"] = "mouse_click";
			dictionary["x"] = 960;
			dictionary["y"] = 540;
			dictionary["button"] = "left";
			dictionary["count"] = 1;
			Rectangle captureBounds = new Rectangle(-1920, 0, 1920, 1080);
			Rectangle virtualBounds = new Rectangle(-1920, 0, 3840, 1080);
			InputExecutionResult inputExecutionResult = nativeInputExecutor.ExecuteCommand(dictionary, captureBounds, virtualBounds);
			if (inputExecutionResult.AckStatus != 0 || calls.Count != 1)
			{
				return 4;
			}
			WinInputStruct winInputStruct = calls[0][0];
			if (winInputStruct.U.Mi.DwFlags != 49153)
			{
				return 5;
			}
			int num = (int)((long)winInputStruct.U.Mi.Dx * 3840L / 65536);
			int num2 = (int)((long)winInputStruct.U.Mi.Dy * 1080L / 65536);
			if (num != 960 || num2 != 540)
			{
				return 6;
			}
		}
		return 0;
	}
}
