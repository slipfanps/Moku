using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Moku.Core.Diagnostics;

public static class GpuEngineLoad
{
	public const double SwitchMargin = 10.0;

	public static GpuEngineInstance? Parse(string instance)
	{
		if (!TryParseSpan(instance.AsSpan(), out var pid, out var luid, out var physical, out var engine, out var engineType))
		{
			return null;
		}
		return new GpuEngineInstance(pid, luid, physical, engine, engineType.Length > 0 ? engineType.ToString() : "");
	}

	private static bool TryParseSpan(ReadOnlySpan<char> span, out int pid, out long luid, out int physical, out int engine, out ReadOnlySpan<char> engineType)
	{
		pid = 0;
		luid = 0L;
		physical = 0;
		engine = 0;
		engineType = default;
		if (!NextToken(ref span, out var t0) || !t0.SequenceEqual("pid")
			|| !NextToken(ref span, out var t1) || !int.TryParse(t1, NumberStyles.None, CultureInfo.InvariantCulture, out pid)
			|| !NextToken(ref span, out var t2) || !t2.SequenceEqual("luid")
			|| !NextToken(ref span, out var t3) || !TryHex(t3, out var hi)
			|| !NextToken(ref span, out var t4) || !TryHex(t4, out var lo)
			|| !NextToken(ref span, out var t5) || !t5.SequenceEqual("phys")
			|| !NextToken(ref span, out var t6) || !int.TryParse(t6, NumberStyles.None, CultureInfo.InvariantCulture, out physical)
			|| !NextToken(ref span, out var t7) || !t7.SequenceEqual("eng")
			|| !NextToken(ref span, out var t8) || !int.TryParse(t8, NumberStyles.None, CultureInfo.InvariantCulture, out engine)
			|| !NextToken(ref span, out var t9) || !t9.SequenceEqual("engtype"))
		{
			return false;
		}
		luid = (long)((hi << 32) | lo);
		engineType = span;
		return true;
	}

	private static bool NextToken(ref ReadOnlySpan<char> remaining, out ReadOnlySpan<char> token)
	{
		if (remaining.IsEmpty)
		{
			token = default;
			return false;
		}
		int idx = remaining.IndexOf('_');
		if (idx < 0)
		{
			token = remaining;
			remaining = default;
			return true;
		}
		token = remaining.Slice(0, idx);
		remaining = remaining.Slice(idx + 1);
		return true;
	}

	private static bool TryHex(ReadOnlySpan<char> text, out ulong value)
	{
		value = 0uL;
		if (text.Length > 2 && text[0] == '0' && (text[1] == 'x' || text[1] == 'X') && ulong.TryParse(text.Slice(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
		{
			return value <= uint.MaxValue;
		}
		return false;
	}

	public static IReadOnlyList<GpuAdapterLoad> PerAdapter(IEnumerable<(string Instance, double Percent)> samples, IReadOnlyCollection<int>? focus = null)
	{
		Dictionary<(long, int, int), double> dictionary = new Dictionary<(long, int, int), double>();
		Dictionary<long, double> dictionary2 = new Dictionary<long, double>();
		foreach (var sample in samples)
		{
			string item = sample.Instance;
			double item2 = sample.Percent;
			if (!double.IsFinite(item2) || !TryParseSpan(item.AsSpan(), out var pid, out var luid, out var physical, out var engine, out _))
			{
				continue;
			}
			(long, int, int) key = (luid, physical, engine);
			dictionary[key] = dictionary.GetValueOrDefault(key) + Math.Max(0.0, item2);
			if (item2 > 0.0 && focus != null && focus.Contains(pid))
			{
				dictionary2[luid] = Math.Max(dictionary2.GetValueOrDefault(luid), item2);
			}
		}
		Dictionary<long, double> dictionary3 = new Dictionary<long, double>();
		double value;
		foreach (KeyValuePair<(long, int, int), double> item4 in dictionary)
		{
			item4.Deconstruct(out var key2, out value);
			long item3 = key2.Item1;
			double value2 = value;
			dictionary3[item3] = Math.Max(dictionary3.GetValueOrDefault(item3), Math.Clamp(value2, 0.0, 100.0));
		}
		foreach (long key4 in dictionary2.Keys)
		{
			dictionary3.TryAdd(key4, 0.0);
		}
		List<GpuAdapterLoad> list = new List<GpuAdapterLoad>(dictionary3.Count);
		foreach (KeyValuePair<long, double> item5 in dictionary3)
		{
			item5.Deconstruct(out var key3, out value);
			long num = key3;
			double percent = value;
			list.Add(new GpuAdapterLoad(num, percent, Math.Clamp(dictionary2.GetValueOrDefault(num), 0.0, 100.0)));
		}
		list.Sort((GpuAdapterLoad a, GpuAdapterLoad b) => a.Luid.CompareTo(b.Luid));
		return list;
	}

	public static GpuAdapterLoad? Choose(IReadOnlyList<GpuAdapterLoad> adapters, long? previous = null)
	{
		GpuAdapterLoad? result = null;
		GpuAdapterLoad? result2 = null;
		GpuAdapterLoad? gpuAdapterLoad = null;
		foreach (GpuAdapterLoad adapter in adapters)
		{
			if (adapter.FocusPercent > 0.0 && (!result.HasValue || adapter.FocusPercent > result.Value.FocusPercent))
			{
				result = adapter;
			}
			if (!result2.HasValue || adapter.Percent > result2.Value.Percent)
			{
				result2 = adapter;
			}
			if (adapter.Luid == previous)
			{
				gpuAdapterLoad = adapter;
			}
		}
		if (result.HasValue)
		{
			return result;
		}
		if (gpuAdapterLoad.HasValue)
		{
			GpuAdapterLoad valueOrDefault = gpuAdapterLoad.GetValueOrDefault();
			if (result2.HasValue && result2.GetValueOrDefault().Percent - valueOrDefault.Percent <= 10.0)
			{
				return valueOrDefault;
			}
		}
		return result2;
	}
}
