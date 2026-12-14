namespace AlKobri.Host;

public sealed class PairedAssistantEntry
{
	public string PeerId { get; set; }

	public string Label { get; set; }

	public string PubSpkiB64 { get; set; }

	public string PairedAtIso { get; set; }
}
