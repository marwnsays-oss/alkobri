namespace AlKobri.Host;

public sealed class ActiveSessionContext
{
	public string SessionId;

	public string ViewerPeerId;

	public string ViewerLabel;

	public string ViewerSocketId;

	public HostSessionCipher Cipher;
}
