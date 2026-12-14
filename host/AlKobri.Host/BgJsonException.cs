using System;

namespace AlKobri.Host;

public class BgJsonException : Exception
{
	public BgJsonException(string m)
		: base(m)
	{
	}
}
