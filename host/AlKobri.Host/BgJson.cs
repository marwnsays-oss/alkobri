using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AlKobri.Host;

public static class BgJson
{
	private const int MaxDepth = 8;

	public static BgObject ParseObject(string s)
	{
		int i = 0;
		SkipWs(s, ref i);
		object obj = ParseValue(s, ref i, 0);
		SkipWs(s, ref i);
		if (i != s.Length)
		{
			throw new BgJsonException("trailing data");
		}
		if (!(obj is BgObject result))
		{
			throw new BgJsonException("meta must be an object");
		}
		return result;
	}

	private static void SkipWs(string s, ref int i)
	{
		while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r'))
		{
			i++;
		}
	}

	private static object ParseValue(string s, ref int i, int depth)
	{
		if (depth > 8)
		{
			throw new BgJsonException("too deep");
		}
		if (i >= s.Length)
		{
			throw new BgJsonException("unexpected end");
		}
		char c = s[i];
		switch (c)
		{
		case '{':
		{
			i++;
			BgObject bgObject = new BgObject();
			SkipWs(s, ref i);
			if (i < s.Length && s[i] == '}')
			{
				i++;
				return bgObject;
			}
			while (true)
			{
				SkipWs(s, ref i);
				if (i >= s.Length || s[i] != '"')
				{
					throw new BgJsonException("key expected");
				}
				string key = ParseString(s, ref i);
				SkipWs(s, ref i);
				if (i >= s.Length || s[i] != ':')
				{
					throw new BgJsonException("colon expected");
				}
				i++;
				SkipWs(s, ref i);
				bgObject.Set(key, ParseValue(s, ref i, depth + 1));
				SkipWs(s, ref i);
				if (i >= s.Length)
				{
					throw new BgJsonException("unexpected end");
				}
				if (s[i] != ',')
				{
					break;
				}
				i++;
			}
			if (s[i] == '}')
			{
				i++;
				return bgObject;
			}
			throw new BgJsonException("bad object");
		}
		case '[':
		{
			i++;
			List<object> list = new List<object>();
			SkipWs(s, ref i);
			if (i < s.Length && s[i] == ']')
			{
				i++;
				return list;
			}
			while (true)
			{
				SkipWs(s, ref i);
				list.Add(ParseValue(s, ref i, depth + 1));
				SkipWs(s, ref i);
				if (i >= s.Length)
				{
					throw new BgJsonException("unexpected end");
				}
				if (s[i] != ',')
				{
					break;
				}
				i++;
			}
			if (s[i] == ']')
			{
				i++;
				return list;
			}
			throw new BgJsonException("bad array");
		}
		case '"':
			return ParseString(s, ref i);
		case 't':
			if (string.CompareOrdinal(s, i, "true", 0, 4) == 0)
			{
				i += 4;
				return true;
			}
			break;
		}
		if (c == 'f' && string.CompareOrdinal(s, i, "false", 0, 5) == 0)
		{
			i += 5;
			return false;
		}
		if (c == 'n' && string.CompareOrdinal(s, i, "null", 0, 4) == 0)
		{
			i += 4;
			return null;
		}
		switch (c)
		{
		case '-':
		case '0':
		case '1':
		case '2':
		case '3':
		case '4':
		case '5':
		case '6':
		case '7':
		case '8':
		case '9':
		{
			int num = i;
			if (s[i] == '-')
			{
				i++;
			}
			int num2 = 0;
			while (i < s.Length && s[i] >= '0' && s[i] <= '9')
			{
				i++;
				num2++;
			}
			if (num2 == 0)
			{
				throw new BgJsonException("bad number");
			}
			if (i < s.Length && (s[i] == '.' || s[i] == 'e' || s[i] == 'E'))
			{
				throw new BgJsonException("only integers allowed");
			}
			string text = s.Substring(num, i - num);
			if (num2 > 1 && (text[0] == '0' || (text[0] == '-' && text[1] == '0')))
			{
				throw new BgJsonException("leading zero");
			}
			if (!long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var result))
			{
				throw new BgJsonException("number out of range");
			}
			return result;
		}
		default:
			throw new BgJsonException("unexpected character");
		}
	}

	private static string ParseString(string s, ref int i)
	{
		i++;
		StringBuilder stringBuilder = new StringBuilder();
		while (true)
		{
			if (i >= s.Length)
			{
				throw new BgJsonException("unterminated string");
			}
			char c = s[i++];
			if (c == '"')
			{
				return stringBuilder.ToString();
			}
			if (c < ' ')
			{
				throw new BgJsonException("control character in string");
			}
			if (c != '\\')
			{
				stringBuilder.Append(c);
				continue;
			}
			if (i >= s.Length)
			{
				break;
			}
			switch (s[i++])
			{
			case '"':
				stringBuilder.Append('"');
				break;
			case '\\':
				stringBuilder.Append('\\');
				break;
			case '/':
				stringBuilder.Append('/');
				break;
			case 'b':
				stringBuilder.Append('\b');
				break;
			case 'f':
				stringBuilder.Append('\f');
				break;
			case 'n':
				stringBuilder.Append('\n');
				break;
			case 'r':
				stringBuilder.Append('\r');
				break;
			case 't':
				stringBuilder.Append('\t');
				break;
			case 'u':
			{
				if (i + 4 > s.Length)
				{
					throw new BgJsonException("bad unicode escape");
				}
				if (!int.TryParse(s.Substring(i, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var result))
				{
					throw new BgJsonException("bad unicode escape");
				}
				stringBuilder.Append((char)result);
				i += 4;
				break;
			}
			default:
				throw new BgJsonException("bad escape");
			}
		}
		throw new BgJsonException("bad escape");
	}

	public static string Write(object v)
	{
		StringBuilder stringBuilder = new StringBuilder();
		WriteValue(stringBuilder, v);
		return stringBuilder.ToString();
	}

	private static void WriteValue(StringBuilder sb, object v)
	{
		if (v == null)
		{
			sb.Append("null");
			return;
		}
		if (v is string)
		{
			WriteString(sb, (string)v);
			return;
		}
		if (v is bool)
		{
			sb.Append(((bool)v) ? "true" : "false");
			return;
		}
		if (v is int)
		{
			sb.Append(((int)v).ToString(CultureInfo.InvariantCulture));
			return;
		}
		if (v is long)
		{
			sb.Append(((long)v).ToString(CultureInfo.InvariantCulture));
			return;
		}
		if (v is BgObject bgObject)
		{
			sb.Append('{');
			for (int i = 0; i < bgObject.Items.Count; i++)
			{
				if (i > 0)
				{
					sb.Append(',');
				}
				WriteString(sb, bgObject.Items[i].Key);
				sb.Append(':');
				WriteValue(sb, bgObject.Items[i].Value);
			}
			sb.Append('}');
			return;
		}
		if (v is List<object> list)
		{
			sb.Append('[');
			for (int j = 0; j < list.Count; j++)
			{
				if (j > 0)
				{
					sb.Append(',');
				}
				WriteValue(sb, list[j]);
			}
			sb.Append(']');
			return;
		}
		throw new BgJsonException("unsupported value type " + v.GetType().Name);
	}

	private static void WriteString(StringBuilder sb, string s)
	{
		sb.Append('"');
		foreach (char c in s)
		{
			switch (c)
			{
			case '"':
				sb.Append("\\\"");
				continue;
			case '\\':
				sb.Append("\\\\");
				continue;
			case '\b':
				sb.Append("\\b");
				continue;
			case '\f':
				sb.Append("\\f");
				continue;
			case '\n':
				sb.Append("\\n");
				continue;
			case '\r':
				sb.Append("\\r");
				continue;
			case '\t':
				sb.Append("\\t");
				continue;
			}
			if (c < ' ')
			{
				StringBuilder stringBuilder = sb.Append("\\u");
				int num = c;
				stringBuilder.Append(num.ToString("x4", CultureInfo.InvariantCulture));
			}
			else
			{
				sb.Append(c);
			}
		}
		sb.Append('"');
	}
}
