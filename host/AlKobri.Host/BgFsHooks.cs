using System;

namespace AlKobri.Host;

public class BgFsHooks
{
	public Func<string, bool> IsOpenElsewhere;

	public Action<string> BeforeSwap;
}
