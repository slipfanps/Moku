using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Activities;

public sealed class CallStreams
{
	public readonly record struct Sample(string App, int ProcessId, long EncodeTime);

	public static readonly TimeSpan Hold = TimeSpan.FromSeconds(10L);

	private static readonly HashSet<string> Apps = new HashSet<string>(StringComparer.Ordinal) { "discord", "discordptb", "discordcanary", "discorddevelopment" };

	private readonly Dictionary<int, (string App, long Time, long LastEncoded)> _processes = new Dictionary<int, (string, long, long)>();

	private readonly Dictionary<string, long> _onCameraAt = new Dictionary<string, long>(StringComparer.Ordinal);

	public int Remembered => _processes.Count;

	public static bool IsWatched(string id)
	{
		return Apps.Contains(SensorApps.Key(id));
	}

	public static IReadOnlyList<string> Watched(IReadOnlyList<string> recording)
	{
		return SensorApps.Distinct(recording.Where(IsWatched));
	}

	public IReadOnlyList<string> Sending(IEnumerable<Sample> samples, IReadOnlyCollection<string> onCamera, long now)
	{
		Sample[] array = samples.Where((Sample s) => IsWatched(s.App) && s.EncodeTime >= 0).DistinctBy((Sample s) => s.ProcessId).ToArray();
		Dictionary<int, (string App, long Time, long LastEncoded)> seen = new Dictionary<int, (string, long, long)>();
		Sample[] array2 = array;
		int i;
		for (i = 0; i < array2.Length; i++)
		{
			Sample sample = array2[i];
			string text = SensorApps.Key(sample.App);
			long item = long.MinValue;
			if (_processes.TryGetValue(sample.ProcessId, out (string, long, long) value) && value.Item1 == text && sample.EncodeTime >= value.Item2)
			{
				item = ((sample.EncodeTime > value.Item2) ? now : value.Item3);
			}
			seen[sample.ProcessId] = (text, sample.EncodeTime, item);
		}
		_processes.Clear();
		foreach (KeyValuePair<int, (string, long, long)> item3 in seen)
		{
			item3.Deconstruct(out i, out var value2);
			int key = i;
			(string, long, long) value3 = value2;
			_processes[key] = value3;
		}
		long since = now - Hold.Ticks;
		foreach (string item4 in from k in onCamera.Select(SensorApps.Key)
			where k.Length > 0
			select k)
		{
			_onCameraAt[item4] = now;
		}
		string[] array3 = (from c in _onCameraAt
			where c.Value < since
			select c.Key).ToArray();
		foreach (string key2 in array3)
		{
			_onCameraAt.Remove(key2);
		}
		return SensorApps.Distinct(from s in array.Where(delegate(Sample s)
			{
				long item2 = seen[s.ProcessId].LastEncoded;
				return item2 != long.MinValue && item2 >= since;
			})
			select s.App into app
			where !_onCameraAt.ContainsKey(SensorApps.Key(app))
			select app);
	}
}
