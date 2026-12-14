using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace AlKobri.Host;

public sealed class DpapiHostStore
{
	private static readonly byte[] PurposeEntropy = Encoding.ASCII.GetBytes("AlKobri-HostStore-DPAPI-v1");

	private readonly string _filePath;

	private readonly JavaScriptSerializer _json;

	public string FilePath => _filePath;

	public DpapiHostStore(string customPath)
	{
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Expected O, but got Unknown
		if (!string.IsNullOrEmpty(customPath))
		{
			_filePath = customPath;
		}
		else
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			_filePath = Path.Combine(folderPath, "AlKobri", "host-state.dpapi");
		}
		_json = new JavaScriptSerializer();
	}

	public PersistedHostState LoadOrCreate(Func<byte[]> createIdentityBlob, Func<string> createRoomId)
	{
		if (File.Exists(_filePath))
		{
			try
			{
				byte[] array = File.ReadAllBytes(_filePath);
				byte[] array2 = ProtectedData.Unprotect(array, PurposeEntropy, (DataProtectionScope)0);
				string text = Encoding.UTF8.GetString(array2);
				Array.Clear(array2, 0, array2.Length);
				PersistedHostState persistedHostState = _json.Deserialize<PersistedHostState>(text);
				if (persistedHostState != null && !string.IsNullOrEmpty(persistedHostState.IdentityCngPrivateBlobB64))
				{
					if (persistedHostState.PairedAssistants == null)
					{
						persistedHostState.PairedAssistants = new List<PairedAssistantEntry>();
					}
					return persistedHostState;
				}
			}
			catch (Exception)
			{
			}
			try
			{
				File.Move(_filePath, _filePath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"));
			}
			catch
			{
				try
				{
					File.Delete(_filePath);
				}
				catch
				{
				}
			}
		}
		PersistedHostState persistedHostState2 = new PersistedHostState();
		persistedHostState2.RoomId = createRoomId();
		persistedHostState2.RelayBaseUrl = string.Empty;
		persistedHostState2.IdentityCngPrivateBlobB64 = Convert.ToBase64String(createIdentityBlob());
		persistedHostState2.PairedAssistants = new List<PairedAssistantEntry>();
		PersistedHostState persistedHostState3 = persistedHostState2;
		Save(persistedHostState3);
		return persistedHostState3;
	}

	public void Save(PersistedHostState state)
	{
		string directoryName = Path.GetDirectoryName(_filePath);
		if (!string.IsNullOrEmpty(directoryName) && !Directory.Exists(directoryName))
		{
			Directory.CreateDirectory(directoryName);
		}
		byte[] bytes = Encoding.UTF8.GetBytes(_json.Serialize((object)state));
		byte[] bytes2 = ProtectedData.Protect(bytes, PurposeEntropy, (DataProtectionScope)0);
		Array.Clear(bytes, 0, bytes.Length);
		string text = _filePath + ".tmp";
		File.WriteAllBytes(text, bytes2);
		if (File.Exists(_filePath))
		{
			File.Replace(text, _filePath, null);
		}
		else
		{
			File.Move(text, _filePath);
		}
	}

	public void DeleteAllLocalData()
	{
		if (File.Exists(_filePath))
		{
			File.Delete(_filePath);
		}
		string directoryName = Path.GetDirectoryName(_filePath);
		if (!string.IsNullOrEmpty(directoryName) && Directory.Exists(directoryName) && Directory.GetFileSystemEntries(directoryName).Length == 0)
		{
			Directory.Delete(directoryName);
		}
	}
}
