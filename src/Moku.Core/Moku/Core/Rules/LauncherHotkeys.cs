using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Moku.Core.Rules;

public static class LauncherHotkeys
{
	public const int SlotCount = 6;

	private const string Prefix = "launch-slot-";

	public static readonly IReadOnlyList<string> Keys = (from n in Enumerable.Range(1, 6)
		select "launch-slot-" + n).ToArray();

	public static bool TryGetSlot(string action, out int slot)
	{
		slot = -1;
		if (action == null || !action.StartsWith("launch-slot-", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		if (!int.TryParse(action.AsSpan("launch-slot-".Length), NumberStyles.None, CultureInfo.InvariantCulture, out var result))
		{
			return false;
		}
		if (result < 1 || result > 6)
		{
			return false;
		}
		slot = result - 1;
		return true;
	}
}
