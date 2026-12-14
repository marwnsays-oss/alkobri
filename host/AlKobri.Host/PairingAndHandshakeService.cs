using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace AlKobri.Host;

public sealed class PairingAndHandshakeService
{
	private readonly PersistedHostState _state;

	private readonly DpapiHostStore _store;

	private readonly byte[] _hostPrivBlob;

	private readonly byte[] _hostPubSpki;

	private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

	private readonly Dictionary<string, PendingChallengeInfo> _challenges = new Dictionary<string, PendingChallengeInfo>();

	private byte[] _activePairSecret;

	private long _pairExpiresAtMs;

	private int _pairFailures;

	public Func<bool, string, string, string, bool> PromptLocalUserApproval;

	public Action<string> SendSignalingJson;

	public Action<ActiveSessionContext> SessionEstablished;

	public Action<string> SessionTerminated;

	public Action<string> LogMessage;

	public bool IsPairingOpen
	{
		get
		{
			if (_activePairSecret != null)
			{
				return NowMs() <= _pairExpiresAtMs;
			}
			return false;
		}
	}

	public PairingAndHandshakeService(DpapiHostStore store, PersistedHostState state)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Expected O, but got Unknown
		_store = store;
		_state = state;
		_hostPrivBlob = Convert.FromBase64String(state.IdentityCngPrivateBlobB64);
		_hostPubSpki = HostCryptoPrimitives.ExportPublicSpkiFromCngBlob(_hostPrivBlob);
	}

	public string BuildHostRegisterJson()
	{
		ulong num = (ulong)NowMs();
		bool isPairingOpen = IsPairingOpen;
		byte[] transcript = TranscriptBuilder.HostRegister(_state.RoomId, _hostPubSpki, isPairingOpen, num);
		byte[] data = HostCryptoPrimitives.SignTranscript(_hostPrivBlob, transcript);
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		dictionary["type"] = "host_register";
		dictionary["v"] = 1;
		dictionary["room_id"] = _state.RoomId;
		dictionary["host_pub_spki"] = Base64Url.Encode(_hostPubSpki);
		dictionary["pairing_open"] = isPairingOpen;
		dictionary["ts_ms"] = num;
		dictionary["sig"] = Base64Url.Encode(data);
		return _json.Serialize((object)dictionary);
	}

	public string CreatePairingSecretBase64Url()
	{
		_activePairSecret = HostCryptoPrimitives.RandomBytes(20);
		_pairExpiresAtMs = NowMs() + 300000;
		_pairFailures = 0;
		EmitJson(BuildHostRegisterJson());
		return Base64Url.Encode(_activePairSecret);
	}

	public void HandleSignalingText(string rawJson)
	{
		Dictionary<string, object> dictionary = _json.Deserialize<Dictionary<string, object>>(rawJson);
		if (dictionary != null)
		{
			switch (GetStr(dictionary, "type"))
			{
			case "host_registered":
				Log("تم تسجيل الغرفة لدى الوسيط بنجاح.");
				break;
			case "viewer_disconnected":
			{
				string str = GetStr(dictionary, "viewer_socket_id");
				SessionTerminated?.Invoke(str);
				break;
			}
			case "viewer_hello":
				HandleViewerHello(dictionary);
				break;
			case "pair_request":
				HandlePairRequest(dictionary);
				break;
			case "session_request":
				HandleSessionRequest(dictionary);
				break;
			case "session_end":
				SessionTerminated?.Invoke(string.Empty);
				break;
			}
		}
	}

	private void HandleViewerHello(Dictionary<string, object> msg)
	{
		string str = GetStr(msg, "from_viewer_socket_id");
		string str2 = GetStr(msg, "mode");
		byte[] array;
		try
		{
			array = Base64Url.Decode(GetStr(msg, "viewer_pub_spki"));
			HostCryptoPrimitives.ValidateP256Spki(array);
		}
		catch
		{
			SendError(str, "E_SIG_INVALID", "Invalid viewer public key");
			return;
		}
		string text = HostCryptoPrimitives.ComputePeerId(array);
		bool flagUnpaired = str2 == "session" && FindPairedPeer(text) == null;
		Log("طلب اتصال من مساعد · الوضع=" + (string.IsNullOrEmpty(str2) ? "?" : str2) + " · الهوية=" + text.Substring(0, Math.Min(12, text.Length)) + "..." + (flagUnpaired ? " · غير مقترن" : string.Empty));
		if (str2 == "pair")
		{
			if (_activePairSecret == null)
			{
				SendError(str, "E_PAIRING_CLOSED", "Pairing is closed");
				return;
			}
			if (NowMs() > _pairExpiresAtMs)
			{
				_activePairSecret = null;
				SendError(str, "E_PAIR_EXPIRED", "Pairing token expired");
				return;
			}
		}
		PruneExpiredChallenges();
		string text2 = Base64Url.Encode(HostCryptoPrimitives.RandomBytes(16));
		byte[] array2 = HostCryptoPrimitives.RandomBytes(16);
		long num = NowMs() + 30000;
		_challenges[text2] = new PendingChallengeInfo
		{
			ChallengeId = text2,
			NonceH = array2,
			ViewerSpki = array,
			ViewerPeerId = text,
			ViewerSocketId = str,
			Mode = str2,
			ExpiresAtMs = num,
			Used = false,
			Unpaired = flagUnpaired
		};
		byte[] transcript = TranscriptBuilder.HostChallenge(_state.RoomId, text2, array2, _hostPubSpki, array, (ulong)num);
		byte[] data = HostCryptoPrimitives.SignTranscript(_hostPrivBlob, transcript);
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		dictionary["type"] = "host_challenge";
		dictionary["v"] = 1;
		dictionary["to_viewer_socket_id"] = str;
		dictionary["challenge_id"] = text2;
		dictionary["nonce_h"] = Base64Url.Encode(array2);
		dictionary["host_pub_spki"] = Base64Url.Encode(_hostPubSpki);
		dictionary["expires_at_ms"] = num;
		dictionary["sig"] = Base64Url.Encode(data);
		EmitJson(_json.Serialize((object)dictionary));
	}

	private void HandlePairRequest(Dictionary<string, object> msg)
	{
		string str = GetStr(msg, "from_viewer_socket_id");
		PendingChallengeInfo pendingChallengeInfo = ConsumeChallenge(GetStr(msg, "challenge_id"), "pair", str);
		if (pendingChallengeInfo == null)
		{
			return;
		}
		if (_activePairSecret == null || NowMs() > _pairExpiresAtMs)
		{
			_activePairSecret = null;
			SendError(str, "E_PAIR_EXPIRED", "Pairing expired");
			return;
		}
		byte[] nonceV = Base64Url.Decode(GetStr(msg, "nonce_v"));
		byte[] array = Base64Url.Decode(GetStr(msg, "pair_token_hmac"));
		byte[] sig = Base64Url.Decode(GetStr(msg, "sig"));
		string text = GetStr(msg, "viewer_label");
		if (string.IsNullOrEmpty(text))
		{
			text = "مساعد آلي";
		}
		byte[] transcript = TranscriptBuilder.PairRequest(_state.RoomId, pendingChallengeInfo.ChallengeId, pendingChallengeInfo.NonceH, nonceV, _hostPubSpki, pendingChallengeInfo.ViewerSpki, text, array);
		if (!HostCryptoPrimitives.VerifyTranscript(pendingChallengeInfo.ViewerSpki, transcript, sig))
		{
			SendError(str, "E_SIG_INVALID", "Invalid pair_request signature");
			return;
		}
		byte[] b = HostCryptoPrimitives.ComputePairTokenHmac(_activePairSecret, pendingChallengeInfo.ChallengeId, _hostPubSpki, pendingChallengeInfo.ViewerSpki);
		if (!HostCryptoPrimitives.FixedTimeEquals(array, b))
		{
			_pairFailures++;
			if (_pairFailures >= 3)
			{
				_activePairSecret = null;
				EmitJson(BuildHostRegisterJson());
				SendError(str, "E_PAIR_LOCKED", "Pairing locked after 3 failed attempts");
			}
			else
			{
				SendError(str, "E_SIG_INVALID", "Invalid pairing secret");
			}
			return;
		}
		string text2 = HostCryptoPrimitives.ComputeSas6Digits(_state.RoomId, pendingChallengeInfo.NonceH, nonceV, _hostPubSpki, pendingChallengeInfo.ViewerSpki);
		PairedAssistantEntry pairedAssistantEntry = FindPairedPeer(pendingChallengeInfo.ViewerPeerId);
		bool flag;
		if (pairedAssistantEntry != null)
		{
			flag = true;
			Log("استئناف اقتران تلقائي بنفس الرمز لمساعد مقترن مسبق\u064bا: " + text);
		}
		else
		{
			flag = PromptLocalUserApproval != null && PromptLocalUserApproval(arg1: true, text, pendingChallengeInfo.ViewerPeerId, text2);
		}
		if (!flag)
		{
			SendError(str, "E_USER_REJECTED", "User rejected pairing");
			return;
		}
		if (pairedAssistantEntry == null)
		{
			_state.PairedAssistants.Add(new PairedAssistantEntry
			{
				PeerId = pendingChallengeInfo.ViewerPeerId,
				Label = text,
				PubSpkiB64 = Base64Url.Encode(pendingChallengeInfo.ViewerSpki),
				PairedAtIso = DateTime.UtcNow.ToString("o")
			});
		}
		_store.Save(_state);
		_activePairSecret = null;
		EmitJson(BuildHostRegisterJson());
		byte[] transcript2 = TranscriptBuilder.PairConfirm(_state.RoomId, pendingChallengeInfo.ChallengeId, _hostPubSpki, pendingChallengeInfo.ViewerSpki, text2);
		byte[] data = HostCryptoPrimitives.SignTranscript(_hostPrivBlob, transcript2);
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		dictionary["type"] = "pair_confirm";
		dictionary["v"] = 1;
		dictionary["to_viewer_socket_id"] = str;
		dictionary["challenge_id"] = pendingChallengeInfo.ChallengeId;
		dictionary["sas_6digits"] = text2;
		dictionary["sig"] = Base64Url.Encode(data);
		EmitJson(_json.Serialize((object)dictionary));
		Log("تم حفظ اقتران المساعد: " + text);
	}

	private void HandleSessionRequest(Dictionary<string, object> msg)
	{
		string str = GetStr(msg, "from_viewer_socket_id");
		PendingChallengeInfo pendingChallengeInfo = ConsumeChallenge(GetStr(msg, "challenge_id"), "session", str);
		if (pendingChallengeInfo == null)
		{
			return;
		}
		byte[] nonceV = Base64Url.Decode(GetStr(msg, "nonce_v"));
		byte[] array = Base64Url.Decode(GetStr(msg, "viewer_ephem_ecdh_spki"));
		byte[] sig = Base64Url.Decode(GetStr(msg, "sig"));
		byte[] transcript = TranscriptBuilder.SessionRequest(_state.RoomId, pendingChallengeInfo.ChallengeId, pendingChallengeInfo.NonceH, nonceV, _hostPubSpki, pendingChallengeInfo.ViewerSpki, array);
		if (!HostCryptoPrimitives.VerifyTranscript(pendingChallengeInfo.ViewerSpki, transcript, sig))
		{
			SendError(str, "E_SIG_INVALID", "Invalid session_request signature");
			return;
		}
		PairedAssistantEntry pairedAssistantEntry = FindPairedPeer(pendingChallengeInfo.ViewerPeerId);
		string text3 = HostCryptoPrimitives.ComputeSas6Digits(_state.RoomId, pendingChallengeInfo.NonceH, nonceV, _hostPubSpki, pendingChallengeInfo.ViewerSpki);
		bool flag;
		if (pairedAssistantEntry != null)
		{
			Log("طلب جلسة من مساعد مقترن: " + pairedAssistantEntry.Label + " · بانتظار موافقتك على الجهاز.");
			flag = PromptLocalUserApproval != null && PromptLocalUserApproval(arg1: false, pairedAssistantEntry.Label, pairedAssistantEntry.PeerId, text3);
		}
		else
		{
			Log("طلب جلسة من مساعد غير مقترن · بانتظار موافقتك على الجهاز.");
			flag = PromptLocalUserApproval != null && PromptLocalUserApproval(arg1: true, "مساعد جديد", pendingChallengeInfo.ViewerPeerId, text3);
			if (flag)
			{
				pairedAssistantEntry = new PairedAssistantEntry
				{
					PeerId = pendingChallengeInfo.ViewerPeerId,
					Label = "مساعد جديد",
					PubSpkiB64 = Base64Url.Encode(pendingChallengeInfo.ViewerSpki),
					PairedAtIso = DateTime.UtcNow.ToString("o")
				};
				_state.PairedAssistants.Add(pairedAssistantEntry);
				_store.Save(_state);
			}
		}
		if (!flag || pairedAssistantEntry == null)
		{
			SendError(str, "E_USER_REJECTED", "User rejected session");
			return;
		}
		Log("بدأت الجلسة بموافقتك المحلية مع: " + pairedAssistantEntry.Label);
		P256EcdhMath.GenerateEphemeralKeyPair(out var privScalar, out var pubSpki);
		byte[] array2 = P256EcdhMath.DeriveSharedSecretBigEndian(privScalar, array);
		Array.Clear(privScalar, 0, privScalar.Length);
		string text = Base64Url.Encode(HostCryptoPrimitives.RandomBytes(16));
		HostSessionCipher cipher = new HostSessionCipher(array2, pendingChallengeInfo.NonceH, nonceV, text);
		Array.Clear(array2, 0, array2.Length);
		byte[] transcript2 = TranscriptBuilder.SessionApproved(_state.RoomId, text, pendingChallengeInfo.ChallengeId, pendingChallengeInfo.NonceH, nonceV, _hostPubSpki, pendingChallengeInfo.ViewerSpki, array, pubSpki, string.Empty);
		byte[] data = HostCryptoPrimitives.SignTranscript(_hostPrivBlob, transcript2);
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		dictionary["type"] = "session_approved";
		dictionary["v"] = 1;
		dictionary["to_viewer_socket_id"] = str;
		dictionary["session_id"] = text;
		dictionary["challenge_id"] = pendingChallengeInfo.ChallengeId;
		dictionary["host_ephem_ecdh_spki"] = Base64Url.Encode(pubSpki);
		dictionary["dtls_fp_sha256"] = string.Empty;
		dictionary["sig"] = Base64Url.Encode(data);
		EmitJson(_json.Serialize((object)dictionary));
		SessionEstablished?.Invoke(new ActiveSessionContext
		{
			SessionId = text,
			ViewerPeerId = pairedAssistantEntry.PeerId,
			ViewerLabel = pairedAssistantEntry.Label,
			ViewerSocketId = str,
			Cipher = cipher
		});
	}

	public string BuildSessionEndJson(string viewerSocketId, string sessionId, string reason)
	{
		ulong num = (ulong)NowMs();
		byte[] transcript = TranscriptBuilder.SessionEnd(sessionId, reason, num);
		byte[] data = HostCryptoPrimitives.SignTranscript(_hostPrivBlob, transcript);
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		dictionary["type"] = "session_end";
		dictionary["v"] = 1;
		dictionary["to_viewer_socket_id"] = viewerSocketId;
		dictionary["session_id"] = sessionId;
		dictionary["reason_code"] = reason;
		dictionary["ts_ms"] = num;
		dictionary["sig"] = Base64Url.Encode(data);
		return _json.Serialize((object)dictionary);
	}

	private void PruneExpiredChallenges()
	{
		long num = NowMs();
		List<string> list = new List<string>();
		foreach (KeyValuePair<string, PendingChallengeInfo> challenge in _challenges)
		{
			if (challenge.Value.Used || num > challenge.Value.ExpiresAtMs + 60000)
			{
				list.Add(challenge.Key);
			}
		}
		for (int i = 0; i < list.Count; i++)
		{
			_challenges.Remove(list[i]);
		}
	}

	private PendingChallengeInfo ConsumeChallenge(string id, string mode, string sockId)
	{
		if (!_challenges.TryGetValue(id, out var value))
		{
			SendError(sockId, "E_CHALLENGE_EXPIRED", "Unknown challenge");
			return null;
		}
		if (value.Used)
		{
			SendError(sockId, "E_REPLAY_DETECTED", "Replayed challenge");
			return null;
		}
		value.Used = true;
		if (NowMs() > value.ExpiresAtMs || value.Mode != mode)
		{
			SendError(sockId, "E_CHALLENGE_EXPIRED", "Expired challenge");
			return null;
		}
		return value;
	}

	private PairedAssistantEntry FindPairedPeer(string peerId)
	{
		for (int i = 0; i < _state.PairedAssistants.Count; i++)
		{
			if (_state.PairedAssistants[i].PeerId == peerId)
			{
				return _state.PairedAssistants[i];
			}
		}
		return null;
	}

	private void SendError(string toSockId, string code, string message)
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		dictionary["type"] = "error";
		dictionary["v"] = 1;
		dictionary["to_viewer_socket_id"] = toSockId;
		dictionary["code"] = code;
		dictionary["message"] = message;
		EmitJson(_json.Serialize((object)dictionary));
	}

	private void EmitJson(string text)
	{
		SendSignalingJson?.Invoke(text);
	}

	private void Log(string text)
	{
		LogMessage?.Invoke(text);
	}

	private static long NowMs()
	{
		return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
	}

	private static string GetStr(Dictionary<string, object> d, string k)
	{
		if (!d.TryGetValue(k, out var value) || value == null)
		{
			return string.Empty;
		}
		return Convert.ToString(value);
	}
}
