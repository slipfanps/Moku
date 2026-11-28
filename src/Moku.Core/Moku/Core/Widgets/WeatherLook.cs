using System;

namespace Moku.Core.Widgets;

public static class WeatherLook
{
	public const string MinimalKey = "minimal";

	public const string ColourfulKey = "colourful";

	private static volatile WeatherStyle _current;

	public static WeatherStyle Current
	{
		get
		{
			return _current;
		}
		set
		{
			_current = value;
		}
	}

	public static WeatherStyle Parse(string? key)
	{
		if (!string.Equals(key?.Trim(), "colourful", StringComparison.OrdinalIgnoreCase))
		{
			return WeatherStyle.Minimal;
		}
		return WeatherStyle.Colourful;
	}

	public static string KeyOf(WeatherStyle style)
	{
		if (style != 0)
		{
			return "colourful";
		}
		return "minimal";
	}
}
