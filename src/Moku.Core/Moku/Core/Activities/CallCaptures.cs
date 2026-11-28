using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Activities;

public sealed class CallCaptures
{
	public static readonly TimeSpan JoinSlack = TimeSpan.FromSeconds(30L);

	private readonly Dictionary<string, long> _onMicSince = new Dictionary<string, long>(StringComparer.Ordinal);

	private readonly HashSet<(string App, long Start)> _calls = new HashSet<(string, long)>();

	public int Remembered => _calls.Count;

	public void ObserveMicrophone(IEnumerable<string> recording, long now)
	{
		HashSet<string> keys = (from k in recording.Select(SensorApps.Key)
			where k.Length > 0
			select k).ToHashSet<string>(StringComparer.Ordinal);
		string[] array = _onMicSince.Keys.Where((string k) => !keys.Contains(k)).ToArray();
		foreach (string key in array)
		{
			_onMicSince.Remove(key);
		}
		foreach (string item in keys)
		{
			_onMicSince.TryAdd(item, now);
		}
	}

	public bool Counts(string id, long start)
	{
		string text = SensorApps.Key(id);
		if (text.Length == 0)
		{
			return true;
		}
		long value;
		bool num = _onMicSince.TryGetValue(text, out value);
		if (num && start >= value - JoinSlack.Ticks)
		{
			_calls.Add((text, start));
		}
		if (!num)
		{
			return !_calls.Contains((text, start));
		}
		return true;
	}

	public void Keep(IEnumerable<(string Id, long Start)> started)
	{
		if (_calls.Count != 0)
		{
			HashSet<(string, long Start)> live = started.Select<(string, long), (string, long)>(((string Id, long Start) s) => (SensorApps.Key(s.Id), Start: s.Start)).ToHashSet();
			_calls.RemoveWhere(((string App, long Start) c) => !live.Contains(c));
		}
	}
}
