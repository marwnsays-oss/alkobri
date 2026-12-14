using System;

namespace AlKobri.Host;

public static class Base64Url
{
	public static string Encode(byte[] data)
	{
		if (data == null)
		{
			throw new ArgumentNullException("data");
		}
		string text = Convert.ToBase64String(data);
		return text.Replace('+', '-').Replace('/', '_').TrimEnd(new char[1] { '=' });
	}

	public static byte[] Decode(string text)
	{
		if (text == null)
		{
			throw new ArgumentNullException("text");
		}
		string text2 = text.Replace('-', '+').Replace('_', '/');
		switch (text2.Length % 4)
		{
		case 2:
			text2 += "==";
			break;
		case 3:
			text2 += "=";
			break;
		case 1:
			throw new FormatException("Invalid base64url length");
		}
		return Convert.FromBase64String(text2);
	}
}
