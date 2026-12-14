using System;

namespace AlKobri.Host;

public class BgJailException : Exception
{
	public BgJailException(string m)
		: base(m)
	{
	}
}
