using System;
using System.Globalization;

namespace Moku.Core.Widgets;

public static class Countdown
{
	public static int DaysUntil(DateOnly target, DateOnly today)
	{
		return target.DayNumber - today.DayNumber;
	}

	public static DateOnly? ParseDate(string? text)
	{
		if (!DateOnly.TryParseExact(text?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
		{
			return null;
		}
		return result;
	}
}
