using System;

namespace AlKobri.Host;

public sealed class ProtocolException : Exception
{
	public string Code { get; private set; }

	public ProtocolException(string code, string message)
		: base(message)
	{
		Code = code;
	}
}
