using System.Collections.Generic;

namespace AlKobri.Host;

public class BgObject
{
	public readonly List<KeyValuePair<string, object>> Items = new List<KeyValuePair<string, object>>();

	public BgObject Set(string key, object value)
	{
		for (int i = 0; i < Items.Count; i++)
		{
			if (Items[i].Key == key)
			{
				Items[i] = new KeyValuePair<string, object>(key, value);
				return this;
			}
		}
		Items.Add(new KeyValuePair<string, object>(key, value));
		return this;
	}

	public bool Has(string key)
	{
		for (int i = 0; i < Items.Count; i++)
		{
			if (Items[i].Key == key)
			{
				return true;
			}
		}
		return false;
	}

	public object Get(string key)
	{
		for (int i = 0; i < Items.Count; i++)
		{
			if (Items[i].Key == key)
			{
				return Items[i].Value;
			}
		}
		return null;
	}

	public string GetString(string key)
	{
		return Get(key) as string;
	}

	public bool TryGetLong(string key, out long v)
	{
		object obj = Get(key);
		if (obj is long)
		{
			v = (long)obj;
			return true;
		}
		v = 0L;
		return false;
	}
}
