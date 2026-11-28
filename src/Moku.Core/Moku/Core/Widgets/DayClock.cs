using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Moku.Core.Widgets;

public static partial class DayClock
{
	public readonly record struct Lines(string Day, string Date, string Time);

	public const int MinSize = 50;

	public const int MaxSize = 300;

	public const int DefaultSize = 100;

	public const int SizeStep = 10;

	public const string White = "white";

	public const string Black = "black";

	public const string Accent = "accent";

	public static readonly IReadOnlyList<(string Key, string Name, string? Hex)> Colours = new _003C_003Ez__ReadOnlyArray<(string, string, string)>(new(string, string, string)[12]
	{
		("white", "White", "#FFFFFF"),
		("black", "Black", "#000000"),
		("grey", "Grey", "#8E8E93"),
		("accent", "Accent", null),
		("red", "Red", "#FF453A"),
		("orange", "Orange", "#FF9F0A"),
		("yellow", "Yellow", "#FFD60A"),
		("green", "Green", "#30D158"),
		("teal", "Teal", "#64D2FF"),
		("blue", "Blue", "#0A84FF"),
		("purple", "Purple", "#BF5AF2"),
		("pink", "Pink", "#FF375F")
	});

	private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

	public static Lines Text(DateTimeOffset at, TimeFormatMode mode, CultureInfo region)
	{
		TimeFormatMode mode2 = ((!ClockFormat.Is24Hour(mode, region)) ? TimeFormatMode.Hour12 : TimeFormatMode.Hour24);
		return new Lines(at.ToString("dddd", English).ToUpperInvariant(), $"{at.ToString("dd", English)}  {at.ToString("MMMM", English).ToUpperInvariant()},  {at.ToString("yyyy", English)}.", "- " + ClockFormat.Time(at, mode2, English).ToUpperInvariant() + " -");
	}

	public static int ClampSize(int percent)
	{
		return Math.Clamp(percent, 50, 300);
	}

	public static int Step(int percent, int notches)
	{
		return ClampSize((int)Math.Round((double)ClampSize(percent) / 10.0) * 10 + notches * 10);
	}

	public static string ParseColour(string? key)
	{
		string text = key?.Trim() ?? "";
		string lower = text.ToLowerInvariant();
		if (Colours.Any<(string, string, string)>(((string Key, string Name, string Hex) c) => c.Key == lower))
		{
			return lower;
		}
		if (HexColour().IsMatch(text))
		{
			return "#" + text.TrimStart('#').ToUpperInvariant();
		}
		return "white";
	}

	public static string? HexOf(string? key)
	{
		string colour = ParseColour(key);
		if (!colour.StartsWith('#'))
		{
			return Colours.First<(string, string, string)>(((string Key, string Name, string Hex) c) => c.Key == colour).Item3;
		}
		return colour;
	}

	[GeneratedRegex("^#?[0-9A-Fa-f]{6}$")]
	private static partial Regex HexColour();
}
