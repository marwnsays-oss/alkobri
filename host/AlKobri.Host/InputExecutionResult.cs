namespace AlKobri.Host;

public sealed class InputExecutionResult
{
	public byte AckStatus;

	public ushort InsertedCount;

	public ushort ExpectedCount;

	public WinInputStruct[] GeneratedBatch;
}
