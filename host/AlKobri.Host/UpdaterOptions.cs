namespace AlKobri.Host;

public sealed class UpdaterOptions
{
	public string CurrentVersion = "4.1.1";

	public string ExePath;

	public string ManifestSource = "https://github.com/mina-26-ata/alkobri-temp-e2e/releases/download/wizard/manifest.json";

	public string SignatureSource = "https://github.com/mina-26-ata/alkobri-temp-e2e/releases/download/wizard/manifest.sig";

	public string PublicKeySpkiBase64 = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE8xq9qvHkOLfXQwaAJwn84zwlp7y+He1PCXr/TIq+b/Uezju6UalfPDHj2Li/fnw4PX6+eoMpB0u2QQqlayjhdQ==";

	public bool AutoYes;

	public bool AllowFileSources;

	public int HealthTimeoutMs = 20000;
}
