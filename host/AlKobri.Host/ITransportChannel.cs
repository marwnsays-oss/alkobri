using System;
using System.Threading;
using System.Threading.Tasks;

namespace AlKobri.Host;

public interface ITransportChannel : IDisposable
{
	string RelayToken { get; set; }

	bool IsOpen { get; }

	event Action<string> JsonMessageReceived;

	event Action<byte[]> BinaryFrameReceived;

	event Action Disconnected;

	Task ConnectAsync(Uri uri, CancellationToken ct);

	Task SendJsonAsync(string jsonText);

	Task SendBinaryAsync(byte[] payload);

	Task CloseCleanAsync();

	void Abort();
}
