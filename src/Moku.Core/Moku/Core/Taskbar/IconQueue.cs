using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace Moku.Core.Taskbar;

public sealed class IconQueue
{
	private readonly Queue<(string Key, string Source)> _order = new Queue<(string, string)>();

	private readonly HashSet<string> _waiting = new HashSet<string>(StringComparer.Ordinal);

	public int Count => _order.Count;

	public IReadOnlyCollection<string> Keys => _waiting;

	public bool Contains(string key)
	{
		return _waiting.Contains(key);
	}

	public bool Add(string key, string source)
	{
		if (!_waiting.Add(key))
		{
			return false;
		}
		_order.Enqueue((key, source));
		return true;
	}

	public int Drain(Action<string, string> load, Func<double> elapsedMs, double budgetMs)
	{
		int num = 0;
		(string, string) result;
		while (_order.TryDequeue(out result))
		{
			_waiting.Remove(result.Item1);
			load(result.Item1, result.Item2);
			num++;
			if (elapsedMs() >= budgetMs)
			{
				break;
			}
		}
		return num;
	}

	public static string CacheFileName(string source, int pixels)
	{
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.ToUpperInvariant() + "|" + pixels)), 0, 16).ToLowerInvariant() + ".png";
	}
}
