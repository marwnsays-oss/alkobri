using System;

namespace AlKobri.Host;

public class BgOpException : Exception
{
	public readonly byte Status;

	public BgOpException(byte status, string m)
		: base(m)
	{
		Status = status;
	}
}
