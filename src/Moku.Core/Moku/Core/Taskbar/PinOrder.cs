using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Taskbar;

public static class PinOrder
{
	public static int DropPlace(TaskbarArrangement arrangement, IReadOnlyList<int> run, float x)
	{
		int result = 0;
		float num = float.MaxValue;
		for (int i = 0; i < run.Count; i++)
		{
			PlacedSlot placedSlot = arrangement.Slots[run[i]];
			float num2 = MathF.Abs(x - (placedSlot.X + placedSlot.Slot.Width / 2f));
			if (!(num2 >= num))
			{
				num = num2;
				result = i;
			}
		}
		return result;
	}

	public static IReadOnlyList<T> Moved<T>(IReadOnlyList<T> list, int from, int to)
	{
		if (from < 0 || from >= list.Count || to < 0 || to >= list.Count || from == to)
		{
			return list;
		}
		List<T> list2 = list.ToList();
		T item = list2[from];
		list2.RemoveAt(from);
		list2.Insert(to, item);
		return list2;
	}

	public static IReadOnlyList<T> Follow<T>(IReadOnlyList<T> pins, Func<T, string> keyOf, IReadOnlyList<string> keys)
	{
		Dictionary<string, int> place = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < keys.Count; i++)
		{
			place.TryAdd(keys[i], i);
		}
		int value;
		return (from p in pins.Select((T pin, int index) => (pin: pin, rank: place.TryGetValue(keyOf(pin), out value) ? value : (keys.Count + index)))
			orderby p.rank
			select p.pin).ToArray();
	}
}
