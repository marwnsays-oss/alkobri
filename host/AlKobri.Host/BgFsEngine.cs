using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace AlKobri.Host;

public class BgFsEngine
{
	private class Upload
	{
		public string Id;

		public string Rel;

		public string Abs;

		public string Mode;

		public string FinalHash;

		public string BaseHash;

		public string Part;

		public int Total;

		public int Next;

		public long Size;

		public long Written;

		public bool BaseChanged;
	}

	public const bool ExecutionEnabled = false;

	public const int MaxFileBytes = 5242880;

	public const int MaxListEntries = 1000;

	public bool WritesEnabled;

	public bool AllowInPlaceEdit;

	private readonly string _root;

	private readonly string _ctrl;

	private readonly bool _perFolderStaging;

	private readonly BgFsHooks _hooks;

	private readonly Func<DateTime> _now;

	private Upload _upload;

	public BgFsEngine(string rootDir, bool writesEnabled, BgFsHooks hooks, Func<DateTime> now)
		: this(rootDir, writesEnabled, hooks, now, null)
	{
	}

	public BgFsEngine(string rootDir, bool writesEnabled, BgFsHooks hooks, Func<DateTime> now, string perUserCtrlDir)
	{
		_root = BgPathJail.FullRoot(rootDir);
		_perFolderStaging = perUserCtrlDir != null;
		_ctrl = (_perFolderStaging ? perUserCtrlDir : Path.Combine(_root, ".alkobri"));
		_hooks = ((hooks == null) ? new BgFsHooks() : hooks);
		_now = ((now == null) ? ((Func<DateTime>)(() => DateTime.UtcNow)) : now);
		WritesEnabled = writesEnabled;
		if (!writesEnabled)
		{
			return;
		}
		if (Path.DirectorySeparatorChar == '\\')
		{
			DriveInfo driveInfo = new DriveInfo(Path.GetPathRoot(_root));
			if (driveInfo.DriveType != DriveType.Fixed)
			{
				throw new BgJailException("root must be on a local fixed drive");
			}
			string a;
			try
			{
				a = (driveInfo.IsReady ? driveInfo.DriveFormat : "");
			}
			catch (IOException)
			{
				a = "";
			}
			if (!string.Equals(a, "NTFS", StringComparison.OrdinalIgnoreCase))
			{
				throw new BgJailException("root must be on NTFS for safe replace semantics");
			}
		}
		if (_perFolderStaging)
		{
			try
			{
				Directory.CreateDirectory(_ctrl);
				return;
			}
			catch (Exception)
			{
				return;
			}
		}
		Directory.CreateDirectory(Path.Combine(_ctrl, "staging"));
		CleanStaging();
	}

	private void CleanStaging()
	{
		string path = Path.Combine(_ctrl, "staging");
		if (!Directory.Exists(path))
		{
			return;
		}
		string[] files = Directory.GetFiles(path);
		foreach (string path2 in files)
		{
			try
			{
				File.Delete(path2);
			}
			catch (IOException)
			{
			}
		}
	}

	private static string Sha256Hex(byte[] data)
	{
		using SHA256 sHA = SHA256.Create();
		byte[] array = sHA.ComputeHash(data);
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < array.Length; i++)
		{
			stringBuilder.Append(array[i].ToString("x2"));
		}
		return stringBuilder.ToString();
	}

	private static bool IsHex64(string s)
	{
		if (s == null || s.Length != 64)
		{
			return false;
		}
		for (int i = 0; i < 64; i++)
		{
			char c = s[i];
			if ((c < '0' || c > '9') && (c < 'a' || c > 'f'))
			{
				return false;
			}
		}
		return true;
	}

	private static byte[] ReadAllShared(string abs)
	{
		using FileStream fileStream = new FileStream(abs, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		MemoryStream memoryStream = new MemoryStream();
		fileStream.CopyTo(memoryStream);
		return memoryStream.ToArray();
	}

	private void Log(string op, string path, string status, string msg)
	{
		try
		{
			if (WritesEnabled)
			{
				BgObject bgObject = new BgObject().Set("t", _now().ToString("o")).Set("op", op).Set("path", (path == null) ? "" : path)
					.Set("status", status);
				if (msg != null)
				{
					bgObject.Set("msg", msg);
				}
				File.AppendAllText(Path.Combine(_ctrl, "log.jsonl"), BgJson.Write(bgObject) + "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			}
		}
		catch (Exception)
		{
		}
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
			return BgFrames.EncodeResult(0u, 1, new BgObject().Set("error", ex.Message), null);
		}
		if (bgFrame.Type != 32)
		{
			return BgFrames.EncodeResult(bgFrame.ReqId, 1, new BgObject().Set("error", "not a request"), null);
		}
		string text = ((bgFrame.Code == 1) ? "LIST" : ((bgFrame.Code == 2) ? "STAT" : ((bgFrame.Code == 3) ? "READ" : ((bgFrame.Code == 4) ? "PUT" : null))));
		string path = bgFrame.Meta.GetString("path");
		try
		{
			if (text == null)
			{
				throw new BgOpException(9, "unknown op");
			}
			byte[] outPayload = null;
			Dispatch(bgFrame.Code, bgFrame.Meta, bgFrame.Payload, out var outMeta, out outPayload);
			Log(text, path, "OK", null);
			return BgFrames.EncodeResult(bgFrame.ReqId, 0, outMeta, outPayload);
		}
		catch (Exception ex2)
		{
			byte b = 10;
			string text2 = "io error";
			if (ex2 is BgOpException ex3)
			{
				b = ex3.Status;
				text2 = ex3.Message;
			}
			else if (ex2 is BgJailException)
			{
				b = 2;
				text2 = ex2.Message;
			}
			else if (ex2 is BgFrameException)
			{
				b = 6;
				text2 = ex2.Message;
			}
			Log((text == null) ? ("#" + bgFrame.Code) : text, path, BgStatus.Name(b), text2);
			return BgFrames.EncodeResult(bgFrame.ReqId, b, new BgObject().Set("error", text2), null);
		}
	}

	private void Dispatch(byte op, BgObject meta, byte[] payload, out BgObject outMeta, out byte[] outPayload)
	{
		outPayload = null;
		switch (op)
		{
		case 1:
			outMeta = List(meta);
			break;
		case 2:
			outMeta = Stat(meta);
			break;
		case 3:
			outMeta = Read(meta, out outPayload);
			break;
		case 4:
			outMeta = Put(meta, payload);
			break;
		default:
			throw new BgOpException(9, "unknown op");
		}
	}

	private string Target(string rel)
	{
		return BgPathJail.ResolveInRoot(_root, rel);
	}

	private static bool IsLink(string p)
	{
		return (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0;
	}

	private BgObject List(BgObject meta)
	{
		string text = meta.GetString("path");
		if (text == null)
		{
			text = "";
		}
		string text2 = ((text.Length == 0) ? _root : Target(text));
		if (!Directory.Exists(text2))
		{
			throw new BgOpException((byte)(File.Exists(text2) ? 2 : 3), "not a directory");
		}
		List<string> list = new List<string>();
		string[] fileSystemEntries = Directory.GetFileSystemEntries(text2);
		foreach (string path in fileSystemEntries)
		{
			string fileName = Path.GetFileName(path);
			if ((!(text2 == _root) || !string.Equals(fileName, ".alkobri", BgPathJail.PathCmp)) && !fileName.StartsWith(".alkobri-", BgPathJail.PathCmp))
			{
				list.Add(fileName);
			}
		}
		list.Sort(StringComparer.Ordinal);
		List<object> list2 = new List<object>();
		int num = 0;
		foreach (string item in list)
		{
			if (num >= 1000)
			{
				break;
			}
			string text3 = Path.Combine(text2, item);
			if (!IsLink(text3))
			{
				bool flag = Directory.Exists(text3);
				long num2 = 0L;
				if (!flag)
				{
					num2 = new FileInfo(text3).Length;
				}
				list2.Add(new BgObject().Set("name", item).Set("type", flag ? "dir" : "file").Set("size", num2));
				num++;
			}
		}
		return new BgObject().Set("entries", list2).Set("truncated", list.Count > 1000);
	}

	private string StatFile(string rel, out long size)
	{
		string text = Target(rel);
		if (Directory.Exists(text))
		{
			throw new BgOpException(2, "not a regular file");
		}
		if (!File.Exists(text))
		{
			throw new BgOpException(3, "not found");
		}
		if (IsLink(text))
		{
			throw new BgOpException(2, "link not allowed");
		}
		size = new FileInfo(text).Length;
		if (size > 5242880)
		{
			throw new BgOpException(6, "file larger than cap");
		}
		return text;
	}

	private BgObject Stat(BgObject meta)
	{
		long size;
		string abs = StatFile(meta.GetString("path"), out size);
		byte[] array = ReadAllShared(abs);
		return new BgObject().Set("size", (long)array.Length).Set("sha256", Sha256Hex(array));
	}

	private BgObject Read(BgObject meta, out byte[] payload)
	{
		long size;
		string abs = StatFile(meta.GetString("path"), out size);
		long num = 0L;
		long num2 = 262144L;
		if (meta.TryGetLong("offset", out var v) && v >= 0)
		{
			num = v;
		}
		if (meta.TryGetLong("length", out v))
		{
			num2 = v;
		}
		if (num2 < 0 || num2 > 262144)
		{
			throw new BgOpException(6, "chunk too large");
		}
		byte[] array = ReadAllShared(abs);
		long num3 = Math.Min(num, array.Length);
		long num4 = Math.Min(num2, array.Length - num3);
		payload = new byte[num4];
		Buffer.BlockCopy(array, (int)num3, payload, 0, (int)num4);
		return new BgObject().Set("size", (long)array.Length).Set("sha256", Sha256Hex(array)).Set("offset", num)
			.Set("length", num4);
	}

	private void AbortUpload()
	{
		if (_upload == null)
		{
			return;
		}
		try
		{
			if (File.Exists(_upload.Part))
			{
				File.Delete(_upload.Part);
			}
		}
		catch (IOException)
		{
		}
		_upload = null;
	}

	private BgObject Put(BgObject meta, byte[] payload)
	{
		if (!WritesEnabled)
		{
			throw new BgOpException(8, "writes are disabled in this build/session");
		}
		string text = meta.GetString("path");
		string text2 = meta.GetString("mode");
		string text3 = meta.GetString("uploadId");
		if (text2 != "create" && text2 != "edit" && text2 != "output")
		{
			throw new BgOpException(1, "mode must be create, edit or output");
		}
		if (text2 == "edit" && !AllowInPlaceEdit)
		{
			throw new BgOpException(8, "in-place edit is disabled in this build; use output (copy-on-write)");
		}
		if (text3 == null || text3.Length < 8 || text3.Length > 64)
		{
			throw new BgOpException(1, "bad uploadId");
		}
		foreach (char c in text3)
		{
			if ((c < 'a' || c > 'z') && (c < 'A' || c > 'Z') && (c < '0' || c > '9') && c != '_' && c != '-')
			{
				throw new BgOpException(1, "bad uploadId");
			}
		}
		if (!meta.TryGetLong("seq", out var v) || !meta.TryGetLong("total", out var v2) || v2 < 1 || v < 0 || v >= v2)
		{
			throw new BgOpException(1, "bad seq/total");
		}
		if (payload.Length > 262144)
		{
			throw new BgOpException(6, "chunk too large");
		}
		if (v == 0)
		{
			return PutBegin(meta, payload, text, text2, text3, v2);
		}
		Upload upload = _upload;
		if (upload == null || upload.Id != text3)
		{
			throw new BgOpException(5, "no matching upload in progress");
		}
		if (upload.Rel != text || upload.Mode != text2 || upload.Total != v2)
		{
			throw new BgOpException(1, "upload parameters changed");
		}
		if (v != upload.Next)
		{
			AbortUpload();
			throw new BgOpException(5, "chunk out of order, upload aborted");
		}
		return PutChunk(payload, v == v2 - 1);
	}

	private BgObject PutBegin(BgObject meta, byte[] payload, string rel, string mode, string uploadId, long total)
	{
		if (_upload != null)
		{
			throw new BgOpException(11, "another upload is in progress");
		}
		if (!meta.TryGetLong("size", out var v) || v < 0 || v > 5242880)
		{
			throw new BgOpException(6, "size over cap");
		}
		string text = meta.GetString("sha256");
		if (!IsHex64(text))
		{
			throw new BgOpException(1, "sha256 required");
		}
		long num = Math.Max(1L, (v + 262144 - 1) / 262144);
		if (total != num)
		{
			throw new BgOpException(1, "total does not match size");
		}
		string text2 = Target(rel);
		string text3 = meta.GetString("baseSha256");
		bool baseChanged = false;
		if (mode == "create")
		{
			if (File.Exists(text2) || Directory.Exists(text2))
			{
				throw new BgOpException(4, "file already exists, create never replaces");
			}
		}
		else if (mode == "output")
		{
			BgPathJail.DeriveOutputRel(rel, 0);
			if (text3 != null)
			{
				if (!IsHex64(text3))
				{
					throw new BgOpException(1, "baseSha256 must be a sha256 hex when given");
				}
				if (File.Exists(text2) && !Directory.Exists(text2))
				{
					baseChanged = Sha256Hex(ReadAllShared(text2)) != text3;
				}
			}
		}
		else
		{
			if (!IsHex64(text3))
			{
				throw new BgOpException(1, "baseSha256 required for edit");
			}
			long size;
			string abs = StatFile(rel, out size);
			try
			{
				if (Sha256Hex(ReadAllShared(abs)) != text3)
				{
					throw new BgOpException(5, "file changed since it was read");
				}
			}
			catch (IOException)
			{
				throw new BgOpException(5, "file is locked by another program, nothing written");
			}
		}
		string text4;
		if (_perFolderStaging)
		{
			string directoryName = Path.GetDirectoryName(text2);
			Directory.CreateDirectory(directoryName);
			Target(rel);
			text4 = Path.Combine(directoryName, ".alkobri-" + uploadId + ".part");
		}
		else
		{
			text4 = Path.Combine(Path.Combine(_ctrl, "staging"), uploadId + ".part");
		}
		using (new FileStream(text4, FileMode.CreateNew, FileAccess.Write, FileShare.None))
		{
		}
		if (_perFolderStaging)
		{
			try
			{
				File.SetAttributes(text4, FileAttributes.Hidden);
			}
			catch (Exception)
			{
			}
		}
		Upload upload = new Upload();
		upload.Id = uploadId;
		upload.Rel = rel;
		upload.Abs = text2;
		upload.Mode = mode;
		upload.Total = (int)total;
		upload.Size = v;
		upload.FinalHash = text;
		upload.BaseHash = text3;
		upload.Part = text4;
		upload.BaseChanged = baseChanged;
		_upload = upload;
		return PutChunk(payload, total == 1);
	}

	private BgObject PutChunk(byte[] payload, bool last)
	{
		Upload upload = _upload;
		if (upload.Written + payload.Length > upload.Size)
		{
			AbortUpload();
			throw new BgOpException(6, "more bytes than declared");
		}
		using (FileStream fileStream = new FileStream(upload.Part, FileMode.Append, FileAccess.Write, FileShare.None))
		{
			fileStream.Write(payload, 0, payload.Length);
		}
		upload.Written += payload.Length;
		upload.Next++;
		if (!last)
		{
			return new BgObject().Set("next", (long)upload.Next).Set("done", false);
		}
		try
		{
			byte[] array = File.ReadAllBytes(upload.Part);
			if (array.Length != upload.Size || Sha256Hex(array) != upload.FinalHash)
			{
				throw new BgOpException(7, "uploaded content does not match declared size/hash");
			}
			return Commit(upload);
		}
		finally
		{
			AbortUpload();
		}
	}

	private BgObject Commit(Upload u)
	{
		if (_perFolderStaging)
		{
			try
			{
				File.SetAttributes(u.Part, FileAttributes.Normal);
			}
			catch (Exception)
			{
			}
		}
		if (u.Mode == "output")
		{
			for (int i = 0; i < 99; i++)
			{
				string text = BgPathJail.DeriveOutputRel(u.Rel, i);
				string text2 = Target(text);
				Directory.CreateDirectory(Path.GetDirectoryName(text2));
				try
				{
					File.Move(u.Part, text2);
				}
				catch (IOException)
				{
					if (File.Exists(text2))
					{
						continue;
					}
					throw;
				}
				BgObject bgObject = new BgObject().Set("done", true).Set("sha256", u.FinalHash).Set("size", u.Size)
					.Set("created", true)
					.Set("output", true)
					.Set("path", text);
				if (u.BaseHash != null)
				{
					bgObject.Set("baseChanged", u.BaseChanged);
				}
				return bgObject;
			}
			throw new BgOpException(5, "too many derived outputs; move or clean up .bg-new files");
		}
		if (u.Mode == "create")
		{
			Directory.CreateDirectory(Path.GetDirectoryName(u.Abs));
			Target(u.Rel);
			try
			{
				File.Move(u.Part, u.Abs);
			}
			catch (IOException)
			{
				if (File.Exists(u.Abs))
				{
					throw new BgOpException(4, "file appeared meanwhile, create never replaces");
				}
				throw;
			}
			return new BgObject().Set("done", true).Set("sha256", u.FinalHash).Set("size", u.Size)
				.Set("created", true);
		}
		if (_hooks.IsOpenElsewhere != null && _hooks.IsOpenElsewhere(u.Abs))
		{
			throw new BgOpException(5, "file is open in another program");
		}
		long size;
		string text3 = StatFile(u.Rel, out size);
		if (Sha256Hex(ReadAllShared(text3)) != u.BaseHash)
		{
			throw new BgOpException(5, "file changed during the job, nothing written");
		}
		try
		{
			using (new FileStream(text3, FileMode.Open, FileAccess.Read, FileShare.None))
			{
			}
		}
		catch (IOException)
		{
			throw new BgOpException(5, "file is in use by another program, nothing written");
		}
		string text4 = null;
		for (int j = 0; j < 99; j++)
		{
			if (text4 != null)
			{
				break;
			}
			string text5 = BgPathJail.DeriveBackupRel(u.Rel, j);
			string text6 = Target(text5);
			try
			{
				File.Copy(text3, text6, overwrite: false);
				text4 = text5;
			}
			catch (IOException)
			{
				if (!File.Exists(text6))
				{
					throw;
				}
			}
		}
		if (text4 == null)
		{
			throw new BgOpException(5, "too many backup files; delete some .bg-backup files");
		}
		if (_hooks.BeforeSwap != null)
		{
			_hooks.BeforeSwap(text3);
		}
		File.Replace(u.Part, text3, null);
		return new BgObject().Set("done", true).Set("sha256", u.FinalHash).Set("size", u.Size)
			.Set("backup", text4);
	}
}
