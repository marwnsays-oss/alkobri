namespace AlKobri.Host;

public sealed class PendingChallengeInfo
{
	public string ChallengeId;

	public byte[] NonceH;

	public byte[] ViewerSpki;

	public string ViewerPeerId;

	public string ViewerSocketId;

	public string Mode;

	public long ExpiresAtMs;

	public bool Used;

	public bool Unpaired;
}
