using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Services.Assistant;

/// <summary>
/// Shuffled bags for spoken lines: every line of a pool is said once before any repeats, and a refilled bag
/// never starts with the line that was just said. One bag per key; thread-safe.
/// </summary>
public static class TalkPick
{
	private sealed class Bag
	{
		public readonly Queue<int> Order = new Queue<int>();

		public int Count;

		public int Last = -1;
	}

	private static readonly Dictionary<string, Bag> Bags = new Dictionary<string, Bag>(StringComparer.Ordinal);

	private static readonly Random Rng = new Random();

	public static string FromBag(string key, IReadOnlyList<string> pool)
	{
		if (pool.Count == 0)
		{
			return "";
		}
		lock (Bags)
		{
			if (!Bags.TryGetValue(key, out Bag? bag))
			{
				bag = new Bag();
				Bags[key] = bag;
			}
			if (bag.Count != pool.Count)
			{
				bag.Order.Clear();
				bag.Count = pool.Count;
			}
			if (bag.Order.Count == 0)
			{
				List<int> order = Enumerable.Range(0, pool.Count).OrderBy(_ => Rng.Next()).ToList();
				if (order.Count > 1 && order[0] == bag.Last)
				{
					(order[0], order[order.Count - 1]) = (order[order.Count - 1], order[0]);
				}
				foreach (int i in order)
				{
					bag.Order.Enqueue(i);
				}
			}
			int pick = bag.Order.Dequeue();
			bag.Last = pick;
			return pool[pick];
		}
	}

	/// <summary>True with probability <paramref name="share"/> (0..1).</summary>
	public static bool Chance(double share)
	{
		lock (Bags)
		{
			return Rng.NextDouble() < share;
		}
	}
}
