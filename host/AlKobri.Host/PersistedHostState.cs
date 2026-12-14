using System.Collections.Generic;

namespace AlKobri.Host;

public sealed class PersistedHostState
{
	public string RoomId { get; set; }

	public string RelayBaseUrl { get; set; }

	public string RelayToken { get; set; }

	public string IdentityCngPrivateBlobB64 { get; set; }

	public List<PairedAssistantEntry> PairedAssistants { get; set; }

	public PersistedHostState()
	{
		PairedAssistants = new List<PairedAssistantEntry>();
	}
}
