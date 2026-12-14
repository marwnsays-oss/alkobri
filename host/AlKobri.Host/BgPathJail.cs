using System;
using System.Globalization;
using System.IO;

namespace AlKobri.Host;

public static class BgPathJail
{
	public const string CtrlDir = ".alkobri";

	public const string TempPrefix = ".alkobri-";

	public const int MaxPathChars = 240;

	private static readonly string[] Reserved = new string[23]
	{
		"CON", "PRN", "AUX", "NUL", "CLOCK$", "COM1", "COM2", "COM3", "COM4", "COM5",
		"COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6",
		"LPT7", "LPT8", "LPT9"
	};

	public static StringComparison PathCmp
	{
		get
		{
			if (Path.DirectorySeparatorChar != '\\')
			{
				return StringComparison.Ordinal;
			}
			return StringComparison.OrdinalIgnoreCase;
		}
	}

	public static string[] ParseRelPath(string rel)
	{
		if (rel == null)
		{
			throw new BgJailException("path must be a string");
		}
		if (rel.Length == 0 || rel.Length > 240)
		{
			throw new BgJailException("bad path length");
		}
		if (rel.IndexOf('\0') >= 0)
		{
			throw new BgJailException("NUL in path");
		}
		if (rel.IndexOf('\\') >= 0)
		{
			throw new BgJailException("backslash not allowed, use /");
		}
		if (rel[0] == '/')
		{
			throw new BgJailException("absolute path");
		}
		if (rel.Length >= 2 && rel[1] == ':' && ((rel[0] >= 'A' && rel[0] <= 'Z') || (rel[0] >= 'a' && rel[0] <= 'z')))
		{
			throw new BgJailException("drive letter");
		}
		string[] array = rel.Split(new char[1] { '/' });
		foreach (string text in array)
		{
			if (text.Length == 0)
			{
				throw new BgJailException("empty segment");
			}
			if (text == "." || text == "..")
			{
				throw new BgJailException("dot segment");
			}
			foreach (char c in text)
			{
				if (c < ' ' || c == '<' || c == '>' || c == ':' || c == '"' || c == '|' || c == '?' || c == '*')
				{
					throw new BgJailException("illegal character");
				}
			}
			char c2 = text[text.Length - 1];
			if (c2 == '.' || c2 == ' ')
			{
				throw new BgJailException("trailing dot or space");
			}
			string text2 = text;
			int num = text.IndexOf('.');
			if (num >= 0)
			{
				text2 = text.Substring(0, num);
			}
			text2 = text2.ToUpperInvariant();
			for (int k = 0; k < Reserved.Length; k++)
			{
				if (Reserved[k] == text2)
				{
					throw new BgJailException("reserved device name");
				}
			}
			if (string.Equals(text, ".alkobri", StringComparison.OrdinalIgnoreCase))
			{
				throw new BgJailException("control folder is not addressable");
			}
			if (text.StartsWith(".alkobri-", StringComparison.OrdinalIgnoreCase))
			{
				throw new BgJailException("control file is not addressable");
			}
			int num2 = text.IndexOf('~');
			if (num2 >= 0 && num2 + 1 < text.Length && text[num2 + 1] >= '0' && text[num2 + 1] <= '9')
			{
				throw new BgJailException("8.3 short name pattern");
			}
		}
		return array;
	}

	public static string FullRoot(string rootDir)
	{
		string text = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		if (text.Length == 0)
		{
			char directorySeparatorChar = Path.DirectorySeparatorChar;
			text = directorySeparatorChar.ToString();
		}
		if (text.Length == 2 && text[1] == ':')
		{
			text += Path.DirectorySeparatorChar;
		}
		DirectoryInfo directoryInfo = new DirectoryInfo(text);
		if (!directoryInfo.Exists)
		{
			throw new BgJailException("root is not a directory");
		}
		if ((directoryInfo.Attributes & FileAttributes.ReparsePoint) != (FileAttributes)0)
		{
			throw new BgJailException("root is a link");
		}
		return text;
	}

	public static string DeriveOutputRel(string rel, int n)
	{
		return DeriveSuffixed(rel, ".bg-new", n);
	}

	public static string DeriveBackupRel(string rel, int n)
	{
		return DeriveSuffixed(rel, ".bg-backup", n);
	}

	private static string DeriveSuffixed(string rel, string marker, int n)
	{
		string[] array = ParseRelPath(rel);
		string text = array[array.Length - 1];
		int num = text.LastIndexOf('.');
		string text2 = ((num > 0) ? text.Substring(0, num) : text);
		string text3 = ((num > 0) ? text.Substring(num) : "");
		string text4 = ((n == 0) ? marker : (marker + "-" + (n + 1).ToString(CultureInfo.InvariantCulture)));
		string text5 = text2 + text4 + text3;
		if (text5.Length > 240)
		{
			throw new BgJailException("derived name too long");
		}
		array[array.Length - 1] = text5;
		return string.Join("/", array);
	}

	public static bool Inside(string root, string p)
	{
		if (string.Equals(p, root, PathCmp))
		{
			return true;
		}
		string value = ((root.Length > 0 && root[root.Length - 1] == Path.DirectorySeparatorChar) ? root : (root + Path.DirectorySeparatorChar));
		return p.StartsWith(value, PathCmp);
	}

	public static string ResolveInRoot(string rootFull, string rel)
	{
		string[] array = ParseRelPath(rel);
		string text = rootFull;
		for (int i = 0; i < array.Length; i++)
		{
			text = Path.Combine(text, array[i]);
			bool flag = true;
			FileAttributes fileAttributes;
			try
			{
				fileAttributes = File.GetAttributes(text);
			}
			catch (FileNotFoundException)
			{
				fileAttributes = (FileAttributes)0;
				flag = false;
			}
			catch (DirectoryNotFoundException)
			{
				fileAttributes = (FileAttributes)0;
				flag = false;
			}
			catch (Exception)
			{
				throw new BgJailException("cannot stat path");
			}
			if (!flag)
			{
				for (int j = i + 1; j < array.Length; j++)
				{
					text = Path.Combine(text, array[j]);
				}
				break;
			}
			if ((fileAttributes & FileAttributes.ReparsePoint) != (FileAttributes)0)
			{
				throw new BgJailException("link in path");
			}
		}
		string fullPath = Path.GetFullPath(text);
		if (!Inside(rootFull, fullPath))
		{
			throw new BgJailException("path leaves root");
		}
		return fullPath;
	}
}
