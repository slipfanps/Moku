using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Moku.Core.Widgets;

public static class ClockFormat
{
	public const string SystemKey = "system";

	public const string Hour12Key = "12h";

	public const string Hour24Key = "24h";

	private static volatile TimeFormatMode _mode;

	private static readonly ConcurrentDictionary<string, bool> Is24HourPatterns = new ConcurrentDictionary<string, bool>();

	private static readonly ConcurrentDictionary<string, string> DigitsPatterns = new ConcurrentDictionary<string, string>();

	public static TimeFormatMode Mode
	{
		get
		{
			return _mode;
		}
		set
		{
			_mode = value;
		}
	}

	public static TimeFormatMode Parse(string? key)
	{
		string text = key?.Trim().ToLowerInvariant();
		if (!(text == "12h"))
		{
			if (text == "24h")
			{
				return TimeFormatMode.Hour24;
			}
			return TimeFormatMode.System;
		}
		return TimeFormatMode.Hour12;
	}

	public static string KeyOf(TimeFormatMode mode)
	{
		return mode switch
		{
			TimeFormatMode.Hour12 => "12h", 
			TimeFormatMode.Hour24 => "24h", 
			_ => "system", 
		};
	}

	public static bool Is24Hour(TimeFormatMode mode, CultureInfo culture)
	{
		return mode switch
		{
			TimeFormatMode.Hour24 => true, 
			TimeFormatMode.Hour12 => false, 
			_ => PatternIs24Hour(culture.DateTimeFormat.ShortTimePattern), 
		};
	}

	public static string Time(DateTimeOffset at, TimeFormatMode mode, CultureInfo culture)
	{
		string shortTimePattern = culture.DateTimeFormat.ShortTimePattern;
		bool flag = Is24Hour(mode, culture);
		if (PatternIs24Hour(shortTimePattern) == flag)
		{
			return at.ToString(shortTimePattern, culture);
		}
		if (!flag)
		{
			return $"{Hour12Of(at)}:{at.Minute:00} {Designator(at, culture)}";
		}
		return at.ToString("HH:mm", culture);
	}

	public static (string Digits, string Suffix) Parts(DateTimeOffset at, TimeFormatMode mode, CultureInfo culture)
	{
		if (Is24Hour(mode, culture))
		{
			return (Digits: Time(at, mode, culture), Suffix: "");
		}
		string shortTimePattern = culture.DateTimeFormat.ShortTimePattern;
		if (PatternIs24Hour(shortTimePattern))
		{
			return (Digits: $"{Hour12Of(at)}:{at.Minute:00}", Suffix: Designator(at, culture));
		}
		string orAdd = DigitsPatterns.GetOrAdd(shortTimePattern, (string p) => Regex.Replace(p, "\\s*t+\\s*", "").Trim());
		return (Digits: (orAdd.Length > 0) ? at.ToString(orAdd, culture) : $"{Hour12Of(at)}:{at.Minute:00}", Suffix: Designator(at, culture));
	}

	public static string When(DateTimeOffset at, DateTimeOffset now, TimeFormatMode mode, CultureInfo culture)
	{
		if (!(at.Date == now.Date))
		{
			return at.ToString("ddd", culture) + " " + Time(at, mode, culture);
		}
		return Time(at, mode, culture);
	}

	public static string Time(DateTimeOffset at)
	{
		return Time(at, Mode, CultureInfo.CurrentCulture);
	}

	public static (string Digits, string Suffix) Parts(DateTimeOffset at)
	{
		return Parts(at, Mode, CultureInfo.CurrentCulture);
	}

	public static string When(DateTimeOffset at, DateTimeOffset now)
	{
		return When(at, now, Mode, CultureInfo.CurrentCulture);
	}

	private static int Hour12Of(DateTimeOffset at)
	{
		if (at.Hour % 12 != 0)
		{
			return at.Hour % 12;
		}
		return 12;
	}

	private static string Designator(DateTimeOffset at, CultureInfo culture)
	{
		DateTimeFormatInfo dateTimeFormat = culture.DateTimeFormat;
		string text = ((at.Hour < 12) ? dateTimeFormat.AMDesignator : dateTimeFormat.PMDesignator);
		if (text.Length <= 0)
		{
			if (at.Hour >= 12)
			{
				return "PM";
			}
			return "AM";
		}
		return text;
	}

	private static bool PatternIs24Hour(string pattern)
	{
		return Is24HourPatterns.GetOrAdd(pattern, (string p) => Regex.Replace(p, "'[^']*'", "").Contains('H'));
	}
}
