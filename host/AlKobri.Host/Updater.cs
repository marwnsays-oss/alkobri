using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AlKobri.Host;

public static class Updater
{
	public const string Version = "4.1.1";

	public const string DefaultManifestUrl = "https://github.com/mina-26-ata/alkobri-temp-e2e/releases/download/wizard/manifest.json";

	public const string DefaultSignatureUrl = "https://github.com/mina-26-ata/alkobri-temp-e2e/releases/download/wizard/manifest.sig";

	public const string PublicKeySpkiBase64 = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE8xq9qvHkOLfXQwaAJwn84zwlp7y+He1PCXr/TIq+b/Uezju6UalfPDHj2Li/fnw4PX6+eoMpB0u2QQqlayjhdQ==";

	public const int ResultUpdatedAndRelaunched = 0;

	public const int ResultRolledBack = 20;

	public const int ResultRefusedAnotherRunning = 30;

	public const int ResultVerifyFailed = 40;

	public const int ResultNoUpdate = 50;

	public const int ResultError = 60;

	public const int ResultDeclined = 70;

	public static string LastMessage = "";

	public static string SelfPath()
	{
		return Process.GetCurrentProcess().MainModule.FileName;
	}

	public static void CleanupOldBestEffort()
	{
		try
		{
			string path = SelfPath();
			string old = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + ".old.exe");
			if (!File.Exists(old))
			{
				return;
			}
			ThreadPool.QueueUserWorkItem(delegate
			{
				for (int i = 0; i < 20; i++)
				{
					try
					{
						File.Delete(old);
						break;
					}
					catch
					{
						Thread.Sleep(1000);
					}
				}
			});
		}
		catch
		{
		}
	}

	public static bool TryUpdateAtStartup()
	{
		try
		{
			UpdaterOptions updaterOptions = new UpdaterOptions();
			updaterOptions.ExePath = SelfPath();
			int num = Run(updaterOptions);
			return num == 0;
		}
		catch
		{
			return false;
		}
	}

	public static int Run(UpdaterOptions o)
	{
		//IL_00d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00db: Expected O, but got Unknown
		//IL_01e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_01eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ee: Invalid comparison between Unknown and I4
		string exePath = o.ExePath;
		string directoryName = Path.GetDirectoryName(exePath);
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(exePath);
		string text = Path.Combine(directoryName, fileNameWithoutExtension + ".new.exe");
		string text2 = Path.Combine(directoryName, fileNameWithoutExtension + ".old.exe");
		try
		{
			try
			{
				ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
			}
			catch
			{
			}
			if (AnotherCopyRunning(exePath))
			{
				LastMessage = "another copy is running; update skipped";
				return 30;
			}
			byte[] array = Fetch(o.ManifestSource, o.AllowFileSources, 65536, 8000);
			byte[] raw = Fetch(o.SignatureSource, o.AllowFileSources, 256, 8000);
			byte[] publicSpki = Convert.FromBase64String(o.PublicKeySpkiBase64);
			byte[] sig = DecodeSig(raw);
			if (!HostCryptoPrimitives.VerifyTranscript(publicSpki, array, sig))
			{
				LastMessage = "manifest signature invalid";
				return 40;
			}
			JavaScriptSerializer val = new JavaScriptSerializer();
			Dictionary<string, object> dictionary = val.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(array));
			string text3 = Convert.ToString(dictionary["version"]);
			string source = Convert.ToString(dictionary["url"]);
			string text4 = Convert.ToString(dictionary["sha256"]).ToLowerInvariant();
			long num = Convert.ToInt64(dictionary["size"]);
			if (num <= 0 || num > 62914560)
			{
				LastMessage = "bad size";
				return 40;
			}
			Version version = new Version(o.CurrentVersion);
			Version version2 = new Version(text3);
			if (version2 <= version)
			{
				LastMessage = "up to date";
				return 50;
			}
			if (!o.AutoYes)
			{
				DialogResult val2 = MessageBox.Show("يوجد إصدار أحدث من الكوبري (" + text3 + "). هل تريد التحديث الآن؟ (يستغرق ثوان\u064d ويعيد تشغيل البرنامج)\r\nA newer version (" + text3 + ") is available. Update now?", "الكوبري - تحديث", (MessageBoxButtons)4, (MessageBoxIcon)32, (MessageBoxDefaultButton)0, (MessageBoxOptions)1572864);
				if ((int)val2 != 6)
				{
					LastMessage = "declined";
					return 70;
				}
			}
			byte[] array2 = Fetch(source, o.AllowFileSources, (int)num + 1, 120000);
			if (array2.Length != num)
			{
				LastMessage = "size mismatch";
				return 40;
			}
			string text5 = Hex(SHA256.Create().ComputeHash(array2));
			if (text5 != text4)
			{
				LastMessage = "hash mismatch";
				return 40;
			}
			if (array2.Length < 2 || array2[0] != 77 || array2[1] != 90)
			{
				LastMessage = "not an exe";
				return 40;
			}
			if (File.Exists(text))
			{
				File.Delete(text);
			}
			File.WriteAllBytes(text, array2);
			if (File.Exists(text2))
			{
				try
				{
					File.Delete(text2);
				}
				catch
				{
				}
			}
			File.Move(exePath, text2);
			try
			{
				File.Move(text, exePath);
			}
			catch
			{
				File.Move(text2, exePath);
				throw;
			}
			string text6 = Path.Combine(Path.GetTempPath(), "alkobri-health-" + Guid.NewGuid().ToString("N") + ".ok");
			ProcessStartInfo processStartInfo = new ProcessStartInfo(exePath, "--post-update \"" + text6 + "\" --updated-from " + o.CurrentVersion);
			processStartInfo.WorkingDirectory = directoryName;
			processStartInfo.UseShellExecute = false;
			Process process = Process.Start(processStartInfo);
			int num2 = 0;
			while (num2 < o.HealthTimeoutMs && !File.Exists(text6))
			{
				Thread.Sleep(200);
				num2 += 200;
				if (process.HasExited && !File.Exists(text6))
				{
					break;
				}
			}
			if (File.Exists(text6))
			{
				try
				{
					File.Delete(text6);
				}
				catch
				{
				}
				LastMessage = "updated to " + text3;
				return 0;
			}
			try
			{
				if (!process.HasExited)
				{
					process.Kill();
				}
				process.WaitForExit(5000);
			}
			catch
			{
			}
			try
			{
				File.Delete(exePath);
			}
			catch
			{
			}
			File.Move(text2, exePath);
			LastMessage = "new version not healthy; rolled back";
			return 20;
		}
		catch (Exception ex)
		{
			LastMessage = "error: " + ex.Message;
			try
			{
				if (!File.Exists(exePath) && File.Exists(text2))
				{
					File.Move(text2, exePath);
				}
				if (File.Exists(text))
				{
					File.Delete(text);
				}
			}
			catch
			{
			}
			return 60;
		}
	}

	private static bool AnotherCopyRunning(string exe)
	{
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(exe);
		int id = Process.GetCurrentProcess().Id;
		Process[] processesByName = Process.GetProcessesByName(fileNameWithoutExtension);
		foreach (Process process in processesByName)
		{
			if (process.Id == id)
			{
				continue;
			}
			try
			{
				if (string.Equals(process.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			catch
			{
				return true;
			}
		}
		return false;
	}

	private static byte[] DecodeSig(byte[] raw)
	{
		string s = Encoding.ASCII.GetString(raw).Trim();
		return Convert.FromBase64String(s);
	}

	private static string Hex(byte[] b)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (byte b2 in b)
		{
			stringBuilder.Append(b2.ToString("x2"));
		}
		return stringBuilder.ToString();
	}

	private static byte[] Fetch(string source, bool allowFile, int maxBytes, int timeoutMs)
	{
		if (allowFile && !source.StartsWith("http", StringComparison.OrdinalIgnoreCase))
		{
			byte[] array = File.ReadAllBytes(source);
			if (array.Length > maxBytes)
			{
				throw new InvalidDataException("too large");
			}
			return array;
		}
		if (!source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidDataException("https required");
		}
		HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(source);
		httpWebRequest.Timeout = timeoutMs;
		httpWebRequest.ReadWriteTimeout = timeoutMs;
		httpWebRequest.UserAgent = "alkobri-updater";
		httpWebRequest.AllowAutoRedirect = true;
		using WebResponse webResponse = httpWebRequest.GetResponse();
		using Stream stream = webResponse.GetResponseStream();
		using MemoryStream memoryStream = new MemoryStream();
		byte[] array2 = new byte[81920];
		int count;
		while ((count = stream.Read(array2, 0, array2.Length)) > 0)
		{
			memoryStream.Write(array2, 0, count);
			if (memoryStream.Length > maxBytes)
			{
				throw new InvalidDataException("too large");
			}
		}
		return memoryStream.ToArray();
	}

	public static int SelfTest(string work, string goodExe, string badExe)
	{
		Directory.CreateDirectory(work);
		string self = SelfPath();
		byte[] priv = HostCryptoPrimitives.CreateNewEcdsaP256PrivateBlob();
		byte[] inArray = HostCryptoPrimitives.ExportPublicSpkiFromCngBlob(priv);
		string pub = Convert.ToBase64String(inArray);
		int fails = 0;
		Action<string, bool> action = delegate(string what, bool ok)
		{
			Console.WriteLine((ok ? "PASS " : "FAIL ") + what);
			if (!ok)
			{
				fails++;
			}
		};
		Func<string, string, string, string> func = delegate(string tag, string newExe, string ver)
		{
			string text12 = Path.Combine(work, tag);
			if (Directory.Exists(text12))
			{
				Directory.Delete(text12, recursive: true);
			}
			Directory.CreateDirectory(text12);
			string destFileName = Path.Combine(text12, "app.exe");
			File.Copy(self, destFileName);
			if (newExe != null)
			{
				byte[] array = File.ReadAllBytes(newExe);
				string text13 = Hex(SHA256.Create().ComputeHash(array));
				string s = "{\"version\":\"" + ver + "\",\"url\":\"" + newExe.Replace("\\", "\\\\") + "\",\"sha256\":\"" + text13 + "\",\"size\":" + array.Length + "}";
				byte[] bytes2 = Encoding.UTF8.GetBytes(s);
				File.WriteAllBytes(Path.Combine(text12, "manifest.json"), bytes2);
				File.WriteAllText(Path.Combine(text12, "manifest.sig"), Convert.ToBase64String(HostCryptoPrimitives.SignTranscript(priv, bytes2)));
			}
			return text12;
		};
		Func<string, UpdaterOptions> func2 = (string d) => new UpdaterOptions
		{
			CurrentVersion = "4.0.0",
			ExePath = Path.Combine(d, "app.exe"),
			ManifestSource = Path.Combine(d, "manifest.json"),
			SignatureSource = Path.Combine(d, "manifest.sig"),
			PublicKeySpkiBase64 = pub,
			AutoYes = true,
			AllowFileSources = true,
			HealthTimeoutMs = 8000
		};
		Func<string, string> func3 = (string p) => Hex(SHA256.Create().ComputeHash(File.ReadAllBytes(p)));
		string text = func("t1", goodExe, "4.0.1");
		string text2 = func3(Path.Combine(text, "app.exe"));
		int num = Run(func2(text));
		action("happy path returns UpdatedAndRelaunched (got " + num + " " + LastMessage + ")", num == 0);
		action("app.exe now equals the new exe", func3(Path.Combine(text, "app.exe")) == func3(goodExe));
		action("old exe kept as app.old.exe", File.Exists(Path.Combine(text, "app.old.exe")) && func3(Path.Combine(text, "app.old.exe")) == text2);
		string text3 = func("t2", badExe, "4.0.1");
		string text4 = func3(Path.Combine(text3, "app.exe"));
		int num2 = Run(func2(text3));
		action("unhealthy update rolls back (got " + num2 + " " + LastMessage + ")", num2 == 20);
		action("app.exe restored byte for byte", func3(Path.Combine(text3, "app.exe")) == text4);
		action("no leftover .new/.old", !File.Exists(Path.Combine(text3, "app.new.exe")) && !File.Exists(Path.Combine(text3, "app.old.exe")));
		string text5 = func("t3", goodExe, "4.0.1");
		string text6 = func3(Path.Combine(text5, "app.exe"));
		ProcessStartInfo processStartInfo = new ProcessStartInfo(Path.Combine(text5, "app.exe"), "--updater-hold 30");
		processStartInfo.UseShellExecute = false;
		Process process = Process.Start(processStartInfo);
		Thread.Sleep(1500);
		int num3 = Run(func2(text5));
		try
		{
			process.Kill();
		}
		catch
		{
		}
		action("refuses while another copy runs (got " + num3 + ")", num3 == 30);
		action("exe untouched after refusal", func3(Path.Combine(text5, "app.exe")) == text6);
		string text7 = func("t4", goodExe, "4.0.1");
		string contents = File.ReadAllText(Path.Combine(text7, "manifest.json")).Replace("4.0.1", "9.9.9");
		File.WriteAllText(Path.Combine(text7, "manifest.json"), contents);
		string text8 = func3(Path.Combine(text7, "app.exe"));
		int num4 = Run(func2(text7));
		action("tampered manifest rejected (got " + num4 + ")", num4 == 40);
		action("exe untouched after tamper", func3(Path.Combine(text7, "app.exe")) == text8);
		string text9 = func("t5", goodExe, "4.0.1");
		string text10 = File.ReadAllText(Path.Combine(text9, "manifest.json"));
		byte[] bytes = Encoding.UTF8.GetBytes(text10.Replace(func3(goodExe), new string('0', 64)));
		File.WriteAllBytes(Path.Combine(text9, "manifest.json"), bytes);
		File.WriteAllText(Path.Combine(text9, "manifest.sig"), Convert.ToBase64String(HostCryptoPrimitives.SignTranscript(priv, bytes)));
		string text11 = func3(Path.Combine(text9, "app.exe"));
		int num5 = Run(func2(text9));
		action("hash mismatch rejected (got " + num5 + ")", num5 == 40);
		action("exe untouched after hash mismatch", func3(Path.Combine(text9, "app.exe")) == text11);
		string arg = func("t6", goodExe, "4.0.0");
		int num6 = Run(func2(arg));
		action("same version is a no-op (got " + num6 + ")", num6 == 50);
		string arg2 = func("t7", goodExe, "4.0.1");
		UpdaterOptions updaterOptions = func2(arg2);
		byte[] cngBlob = HostCryptoPrimitives.CreateNewEcdsaP256PrivateBlob();
		updaterOptions.PublicKeySpkiBase64 = Convert.ToBase64String(HostCryptoPrimitives.ExportPublicSpkiFromCngBlob(cngBlob));
		int num7 = Run(updaterOptions);
		action("wrong signing key rejected (got " + num7 + ")", num7 == 40);
		Console.WriteLine((fails == 0) ? "UPDATER SELFTEST OK" : ("UPDATER SELFTEST FAILED: " + fails));
		if (fails != 0)
		{
			return 1;
		}
		return 0;
	}
}
