using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Diagnostics;

public sealed class FrameRateMeter
{
	private sealed class Ring
	{
		private readonly long[] _items = new long[1024];

		private int _next;

		public int Count { get; private set; }

		public long Newest { get; private set; } = long.MinValue;

		public long this[int index] => _items[index];

		public void Add(long timestamp)
		{
			_items[_next] = timestamp;
			_next = (_next + 1) % 1024;
			if (Count < 1024)
			{
				Count++;
			}
			if (timestamp > Newest)
			{
				Newest = timestamp;
			}
		}
	}

	private const int Capacity = 1024;

	public const double WindowSeconds = 1.0;

	public const double DeliverySeconds = 2.0;

	private const double ForgetSeconds = 5.0;

	private readonly long _ticksPerSecond;

	private readonly Dictionary<(int Pid, ulong Swapchain), Ring> _rings = new Dictionary<(int, ulong), Ring>();

	private readonly object _gate = new object();

	public int Tracked
	{
		get
		{
			lock (_gate)
			{
				return _rings.Count;
			}
		}
	}

	public FrameRateMeter(long ticksPerSecond)
	{
		if (ticksPerSecond <= 0)
		{
			throw new ArgumentOutOfRangeException("ticksPerSecond");
		}
		_ticksPerSecond = ticksPerSecond;
	}

	public void Record(int pid, ulong swapchain, long timestamp)
	{
		lock (_gate)
		{
			if (!_rings.TryGetValue((pid, swapchain), out Ring value))
			{
				value = (_rings[(pid, swapchain)] = new Ring());
			}
			value.Add(timestamp);
		}
	}

	public void Clear()
	{
		lock (_gate)
		{
			_rings.Clear();
		}
	}

	public FrameRate? Measure(IReadOnlyCollection<int> candidates, long now)
	{
		FrameRate? result = null;
		long num = now - (long)(5.0 * (double)_ticksPerSecond);
		lock (_gate)
		{
			List<(int, ulong)> list = null;
			foreach (KeyValuePair<(int, ulong), Ring> ring2 in _rings)
			{
				ring2.Deconstruct(out var key, out var value);
				(int, ulong) tuple = key;
				int item = tuple.Item1;
				ulong item2 = tuple.Item2;
				Ring ring = value;
				if (ring.Newest < num)
				{
					(list ?? (list = new List<(int, ulong)>())).Add((item, item2));
				}
				else
				{
					if (!candidates.Contains(item))
					{
						continue;
					}
					double? num2 = Rate(ring, now);
					if (num2.HasValue)
					{
						double valueOrDefault = num2.GetValueOrDefault();
						if (!result.HasValue || valueOrDefault > result.Value.Fps)
						{
							result = new FrameRate(item, item2, valueOrDefault);
						}
					}
				}
			}
			if (list != null)
			{
				foreach (var item3 in list)
				{
					_rings.Remove(item3);
				}
			}
		}
		return result;
	}

	private double? Rate(Ring ring, long now)
	{
		long val = now - (long)(2.0 * (double)_ticksPerSecond);
		long num = Math.Max(ring.Newest, val);
		long num2 = num - (long)(1.0 * (double)_ticksPerSecond);
		int num3 = 0;
		long num4 = 0L;
		long num5 = 0L;
		for (int i = 0; i < ring.Count; i++)
		{
			long num6 = ring[i];
			if (num6 > num2 && num6 <= num)
			{
				if (num3 == 0 || num6 < num4)
				{
					num4 = num6;
				}
				if (num3 == 0 || num6 > num5)
				{
					num5 = num6;
				}
				num3++;
			}
		}
		if (num3 == 0)
		{
			return null;
		}
		double num7 = num - num2;
		if (num3 == 1)
		{
			return (double)(num3 * _ticksPerSecond) / num7;
		}
		double num8 = num5 - num4;
		if (num8 <= 0.0)
		{
			return (double)(num3 * _ticksPerSecond) / num7;
		}
		double num9 = num8 / (double)(num3 - 1);
		double num10 = num - num5;
		return (num10 > num9) ? ((double)(num3 * _ticksPerSecond) / (num8 + num10)) : ((double)((num3 - 1) * _ticksPerSecond) / num8);
	}
}
