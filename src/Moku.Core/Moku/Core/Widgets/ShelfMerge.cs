using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Widgets;

public static class ShelfMerge
{
	public sealed record Result<T>(IReadOnlyList<T> Items, IReadOnlyList<T> Added, int Overflow);

	public static Result<T> Merge<T>(IReadOnlyList<T> current, IReadOnlyList<T> dropped, Func<T, string> path, int capacity)
	{
		HashSet<string> hashSet = new HashSet<string>(current.Select(path), StringComparer.OrdinalIgnoreCase);
		List<T> list = new List<T>();
		foreach (T item in dropped)
		{
			string text = path(item);
			if (!string.IsNullOrWhiteSpace(text) && hashSet.Add(text))
			{
				list.Add(item);
			}
		}
		T[] array = list.Concat(current).Take(Math.Max(0, capacity)).ToArray();
		T[] array2 = list.Take(array.Length).ToArray();
		return new Result<T>(array, array2, list.Count - array2.Length);
	}
}
