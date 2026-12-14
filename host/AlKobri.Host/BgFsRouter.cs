using System;
using System.Collections.Generic;
using System.IO;

namespace AlKobri.Host;

public class BgFsRouter
{
	private readonly object _lock = new object();

	private readonly List<string> _labels = new List<string>();

	private readonly Dictionary<string, BgFsEngine> _engines = new Dictionary<string, BgFsEngine>(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<string, string> _roots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	public int Count
	{
		get
		{
			lock (_lock)
			{
				return _labels.Count;
			}
		}
	}

	public string[] Describe()
	{
		lock (_lock)
		{
			List<string> list = new List<string>();
			foreach (string label in _labels)
			{
				list.Add(label + " = " + _roots[label]);
			}
			return list.ToArray();
		}
	}

	public string AddRoot(string dir, bool writes, bool allowInPlaceEdit)
	{
		string text = BgPathJail.FullRoot(dir);
		string pathRoot = Path.GetPathRoot(text);
		if (string.Equals(text.TrimEnd('\\', '/'), (pathRoot ?? "").TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
		{
			throw new BgJailException("a whole drive cannot be a project folder");
		}
		lock (_lock)
		{
			foreach (string label in _labels)
			{
				string text2 = _roots[label];
				if (Inside(text, text2) || Inside(text2, text))
				{
					throw new BgJailException("folder overlaps an already approved folder: " + text2);
				}
			}
			BgFsEngine bgFsEngine = new BgFsEngine(text, writes, null, null);
			bgFsEngine.AllowInPlaceEdit = allowInPlaceEdit;
			string text3 = Path.GetFileName(text.TrimEnd('\\', '/'));
			if (string.IsNullOrEmpty(text3) || text3.IndexOfAny(new char[3] { '/', '\\', ':' }) >= 0)
			{
				text3 = "root";
			}
			string text4 = text3;
			int num = 2;
			while (_engines.ContainsKey(text4))
			{
				text4 = text3 + "-" + num;
				num++;
			}
			_labels.Add(text4);
			_engines[text4] = bgFsEngine;
			_roots[text4] = text;
			return text4;
		}
	}

	public string[] AddAllFixedDrives(bool writes, bool allowInPlaceEdit, out string[] notes)
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		lock (_lock)
		{
			_labels.Clear();
			_engines.Clear();
			_roots.Clear();
			DriveInfo[] drives = DriveInfo.GetDrives();
			foreach (DriveInfo driveInfo in drives)
			{
				string text = driveInfo.Name.Substring(0, 1).ToUpperInvariant();
				try
				{
					if (driveInfo.DriveType != DriveType.Fixed || !driveInfo.IsReady)
					{
						continue;
					}
					bool flag = writes;
					BgFsEngine bgFsEngine;
					try
					{
						bgFsEngine = new BgFsEngine(driveInfo.RootDirectory.FullName, flag, null, null, PerUserCtrlDir());
					}
					catch (Exception ex)
					{
						if (!flag)
						{
							throw;
						}
						list2.Add(text + ": read-only (" + ex.Message + ")");
						flag = false;
						bgFsEngine = new BgFsEngine(driveInfo.RootDirectory.FullName, writesEnabled: false, null, null, PerUserCtrlDir());
					}
					bgFsEngine.AllowInPlaceEdit = allowInPlaceEdit && flag;
					_labels.Add(text);
					_engines[text] = bgFsEngine;
					_roots[text] = driveInfo.RootDirectory.FullName;
					list.Add(text);
				}
				catch (Exception ex2)
				{
					list2.Add(text + ": skipped (" + ex2.Message + ")");
				}
			}
		}
		notes = list2.ToArray();
		return list.ToArray();
	}

	private static string PerUserCtrlDir()
	{
		string text = Environment.GetEnvironmentVariable("LOCALAPPDATA");
		if (string.IsNullOrEmpty(text))
		{
			text = Path.GetTempPath();
		}
		return Path.Combine(Path.Combine(text, "AlKobri"), "bg");
	}

	public bool RemoveRoot(string label)
	{
		lock (_lock)
		{
			if (!_engines.ContainsKey(label))
			{
				return false;
			}
			_engines.Remove(label);
			_roots.Remove(label);
			_labels.Remove(label);
			return true;
		}
	}

	private static bool Inside(string child, string parent)
	{
		char directorySeparatorChar = Path.DirectorySeparatorChar;
		string value = parent.TrimEnd('\\', '/') + directorySeparatorChar;
		string text = child.TrimEnd('\\', '/') + directorySeparatorChar;
		return text.StartsWith(value, BgPathJail.PathCmp);
	}

	private static byte[] Err(uint id, byte status, string msg)
	{
		return BgFrames.EncodeResult(id, status, new BgObject().Set("error", msg), null);
	}

	public byte[] HandleFrame(byte[] bytes)
	{
		BgFrame bgFrame;
		try
		{
			bgFrame = BgFrames.Decode(bytes);
		}
		catch (BgFrameException ex)
		{
			return Err(0u, 1, ex.Message);
		}
		if (bgFrame.Type != 32)
		{
			return Err(bgFrame.ReqId, 1, "not a request");
		}
		try
		{
			string text = bgFrame.Meta.GetString("path");
			if (text == null)
			{
				text = "";
			}
			text = text.Replace('\\', '/');
			int num = text.IndexOf('/');
			string text2;
			string text3;
			if (num < 0)
			{
				text2 = text;
				text3 = "";
			}
			else
			{
				text2 = text.Substring(0, num);
				text3 = text.Substring(num + 1);
			}
			BgFsEngine value = null;
			lock (_lock)
			{
				if (text2.Length > 0)
				{
					_engines.TryGetValue(text2, out value);
				}
				if (text2.Length == 0 || (value == null && text3.Length == 0 && bgFrame.Code == 1))
				{
					if (bgFrame.Code != 1)
					{
						return Err(bgFrame.ReqId, 2, "path must start with an approved folder name");
					}
					List<object> list = new List<object>();
					foreach (string label in _labels)
					{
						list.Add(new BgObject().Set("name", label).Set("type", "dir").Set("size", 0L));
					}
					return BgFrames.EncodeResult(bgFrame.ReqId, 0, new BgObject().Set("entries", list).Set("truncated", false), null);
				}
			}
			if (value == null)
			{
				return Err(bgFrame.ReqId, 2, "unknown folder name (not approved)");
			}
			BgObject bgObject = new BgObject();
			for (int i = 0; i < bgFrame.Meta.Items.Count; i++)
			{
				bgObject.Set(bgFrame.Meta.Items[i].Key, (bgFrame.Meta.Items[i].Key == "path") ? text3 : bgFrame.Meta.Items[i].Value);
			}
			byte[] array = value.HandleFrame(BgFrames.EncodeRequest(bgFrame.ReqId, bgFrame.Code, bgObject, bgFrame.Payload));
			BgFrame bgFrame2;
			try
			{
				bgFrame2 = BgFrames.Decode(array);
			}
			catch (BgFrameException)
			{
				return array;
			}
			string text4 = bgFrame2.Meta.GetString("path");
			if (text4 == null)
			{
				return array;
			}
			BgObject bgObject2 = new BgObject();
			for (int j = 0; j < bgFrame2.Meta.Items.Count; j++)
			{
				bgObject2.Set(bgFrame2.Meta.Items[j].Key, (bgFrame2.Meta.Items[j].Key == "path") ? (text2 + "/" + text4) : bgFrame2.Meta.Items[j].Value);
			}
			return BgFrames.EncodeResult(bgFrame2.ReqId, bgFrame2.Code, bgObject2, bgFrame2.Payload);
		}
		catch (Exception)
		{
			return Err(bgFrame.ReqId, 10, "router error");
		}
	}
}
