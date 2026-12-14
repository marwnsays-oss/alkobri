using System;

namespace AlKobri.Host;

public class BgFrameException : Exception
{
	public readonly string Code;

	public BgFrameException(string code, string m)
		: base(m)
	{
		Code = code;
	}
}
