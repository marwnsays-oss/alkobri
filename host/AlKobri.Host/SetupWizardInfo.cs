using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AlKobri.Host;

public static class SetupWizardInfo
{
	public const string PackageUrl = "https://github.com/mina-26-ata/alkobri-temp-e2e/releases/tag/package-v4.1.0";

	public const string CloudflareSignUpUrl = "https://dash.cloudflare.com/sign-up";

	private static readonly Regex EmailRx = new Regex("^[^\\s@]+@[^\\s@]+\\.[^\\s@]{2,}$", RegexOptions.Compiled);

	public static string SettingsPath()
	{
		return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AlKobri", "setup.json");
	}

	public static bool IsDone()
	{
		try
		{
			return File.Exists(SettingsPath()) && File.ReadAllText(SettingsPath()).Contains("\"done\":true");
		}
		catch
		{
			return false;
		}
	}

	public static void MarkDone(string email)
	{
		string path = SettingsPath();
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		File.WriteAllText(path, "{\"done\":true,\"email\":\"" + (email ?? "").Replace("\\", "").Replace("\"", "") + "\"}");
	}

	public static bool ValidEmail(string s)
	{
		if (!string.IsNullOrEmpty(s) && s.Length <= 254)
		{
			return EmailRx.IsMatch(s.Trim());
		}
		return false;
	}

	public static string Subdomain(string roomId)
	{
		using SHA256 sHA = SHA256.Create();
		byte[] array = sHA.ComputeHash(Encoding.UTF8.GetBytes("alkobri-subdomain-v1:" + roomId));
		StringBuilder stringBuilder = new StringBuilder("alkobri-");
		for (int i = 0; i < 5; i++)
		{
			stringBuilder.Append(array[i].ToString("x2"));
		}
		return stringBuilder.ToString();
	}

	public static string RelayHost(string roomId)
	{
		return "alkobri-relay." + Subdomain(roomId) + ".workers.dev";
	}

	public static string RelayWssUrl(string roomId)
	{
		return "wss://" + RelayHost(roomId);
	}

	public static string BuildPrompt(string email, string roomId)
	{
		string text = Subdomain(roomId);
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("أنا نزلت برنامج «الكوبري» على جهاز الويندوز بتاعي. البرنامج ده بيخليك (كمساعد ذكي بتاعي) تشوف شاشة جهازي وتتحكم فيه، بس أول إقران محتاج موافقتي أنا من على الجهاز، وبعدها الإقران المحفوظ بيرجع يتصل من غير نافذة موافقة جديدة طول ما البرنامج مفتوح، وكل حاجة متشفرة من الطرف للطرف. أنا خلصت إعداد الجهاز، وعايزك تكم\u0651ل الباقي لوحدك على حسابي المجاني في Cloudflare.");
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("بيانات الإعداد:");
		stringBuilder.AppendLine("- إيميل حساب Cloudflare بتاعي: " + email.Trim());
		stringBuilder.AppendLine("- معر\u0651ف الغرفة (Room ID) بتاع جهازي: " + roomId);
		stringBuilder.AppendLine("- اسم النطاق الفرعي المطلوب على workers.dev: " + text);
		stringBuilder.AppendLine("- الوسيط لازم يبقى على الرابط: wss://alkobri-relay." + text + ".workers.dev (البرنامج عندي مظبوط عليه بالفعل)");
		stringBuilder.AppendLine("- حزمة الكوبري (فيها كود الوسيط worker/ والحارس keeper/ وأدوات التحكم controller/): https://github.com/mina-26-ata/alkobri-temp-e2e/releases/tag/package-v4.1.0");
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("اللي عايزك تعمله، بالترتيب:");
		stringBuilder.AppendLine("1. نز\u0651ل الحزمة من اللينك فوق واقرأ ملف اقرأني-README.md جواها عشان تفهم البرنامج.");
		stringBuilder.AppendLine("2. ادخل على حساب Cloudflare بتاعي بالإيميل اللي فوق. أنا بنفسي هدوس Allow/السماح في صفحة تسجيل الدخول أو التفويض اللي هتفتحها. ممنوع تطلب مني الباسورد، وممنوع أبعتهولك في الشات، وممنوع أي حاجة مدفوعة. الخطة المجانية بس، ولو ظهر طلب دفع أو كارت وق\u0651ف فور\u064bا وقولي.");
		stringBuilder.AppendLine("3. سج\u0651ل النطاق الفرعي " + text + " على حسابي (لو الحساب عنده نطاق فرعي تاني بالفعل، قولي وماتعملش حاجة لحد ما نتفق).");
		stringBuilder.AppendLine("4. ارفع الوسيط (relay) باسم alkobri-relay، وارفع الحارس (keeper) على نفس الحساب. ول\u0651د بنفسك كل الأسرار اللازمة (مفتاح الحارس وسر الأوامر)، واحفظها في مكان الأسرار بتاعك أنت بس، ومتعرضهاش في الشات.");
		stringBuilder.AppendLine("5. اتأكد إن الوسيط شغال، وقولي بنتيجة بسيطة. بعدها اطلب مني أدوس «توليد رمز» في برنامج الكوبري عشان تقترن بجهازي (الرمز بيخلص بعد 5 دقايق، فاطلبه وقت ما تكون جاهز).");
		stringBuilder.AppendLine("6. لما الرمز يوصلك: اقترن، وأنا هوافق على نافذة الموافقة اللي هتظهر على جهازي بعد ما أطابق رقم التأكيد (SAS) من الطرفين.");
		stringBuilder.AppendLine("7. من دلوقتي ولما أقولك «اتصل بالكوبري» اتصل بالغرفة بتاعتي وابعت طلب جلسة، والإقران المحفوظ هيتصل من غير نافذة موافقة جديدة طول ما البرنامج مفتوح عندي. قولي كل مرة بتتصل فيها ولما بتقطع. أنا أقدر أقطع كل حاجة في أي لحظة بالشريط الأحمر أو بقفل نافذة البرنامج، وأقدر أمسح الإقران المحفوظ من البرنامج في أي وقت.");
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("قواعد مهمة: الجهاز بتاعي بس. ما تفتحش أي حاجة غير اللي اتفقنا عليها. ما تستخدمش وسيط حد تاني. اقفل أي نافذة CMD فتحتها لما تخلص. وقولي لو أي خطوة وقفت أو محتاج مني حاجة.");
		return stringBuilder.ToString();
	}
}
