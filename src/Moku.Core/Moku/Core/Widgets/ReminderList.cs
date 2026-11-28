using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Moku.Core.Widgets;

public sealed class ReminderList
{
	public const int Capacity = 16;

	private readonly List<Reminder> _items = new List<Reminder>();

	private static readonly Dictionary<string, string[]> TomorrowWords = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
	{
		["ar"] = new string[2] { "غد\u064bا", "غدا" },
		["cs"] = new string[1] { "zítra" },
		["de"] = new string[1] { "morgen" },
		["es"] = new string[1] { "mañana" },
		["fr"] = new string[1] { "demain" },
		["hi"] = new string[1] { "कल" },
		["id"] = new string[1] { "besok" },
		["it"] = new string[1] { "domani" },
		["ja"] = new string[1] { "明日" },
		["ko"] = new string[1] { "내일" },
		["nl"] = new string[1] { "morgen" },
		["pl"] = new string[1] { "jutro" },
		["pt-BR"] = new string[1] { "amanhã" },
		["ru"] = new string[1] { "завтра" },
		["th"] = new string[1] { "พร\u0e38\u0e48งน\u0e35\u0e49" },
		["tr"] = new string[1] { "yarın" },
		["uk"] = new string[1] { "завтра" },
		["vi"] = new string[2] { "ngày mai", "mai" },
		["zh-Hans"] = new string[1] { "明天" },
		["zh-Hant"] = new string[1] { "明天" }
	};

	public IReadOnlyList<Reminder> Items => _items;

	public int Count => _items.Count;

	public Reminder? Next
	{
		get
		{
			if (_items.Count <= 0)
			{
				return null;
			}
			return _items[0];
		}
	}

	public Reminder Add(string text, DateTimeOffset due, ReminderRepeat repeat = ReminderRepeat.None)
	{
		Reminder reminder = new Reminder(Guid.NewGuid().ToString("n").Substring(0, 8), text.Trim(), due, repeat);
		_items.Add(reminder);
		_items.Sort((Reminder a, Reminder b) => a.Due.CompareTo(b.Due));
		while (_items.Count > 16)
		{
			_items.RemoveAt(_items.Count - 1);
		}
		return reminder;
	}

	public void Load(IEnumerable<Reminder> saved)
	{
		_items.Clear();
		_items.AddRange(saved);
		_items.Sort((Reminder a, Reminder b) => a.Due.CompareTo(b.Due));
	}

	public bool Remove(string id)
	{
		return _items.RemoveAll((Reminder r) => r.Id == id) > 0;
	}

	public void Clear()
	{
		_items.Clear();
	}

	public IReadOnlyList<Reminder> TakeDue(DateTimeOffset now, TimeZoneInfo? zone = null)
	{
		if (_items.Count == 0 || _items[0].Due > now)
		{
			return Array.Empty<Reminder>();
		}
		Reminder[] array = _items.Where((Reminder r) => r.Due <= now).ToArray();
		_items.RemoveAll((Reminder r) => r.Due <= now);
		foreach (Reminder item in array.Where((Reminder r) => r.Repeat != ReminderRepeat.None))
		{
			_items.Add(item with
			{
				Due = NextAfter(item.Due, item.Repeat, now, zone)
			});
		}
		_items.Sort((Reminder a, Reminder b) => a.Due.CompareTo(b.Due));
		return array;
	}

	public Reminder Snooze(Reminder reminder, TimeSpan by, DateTimeOffset now)
	{
		return Add(reminder.Text, now + by);
	}

	public static DateTimeOffset NextAfter(DateTimeOffset due, ReminderRepeat repeat, DateTimeOffset now, TimeZoneInfo? zone = null)
	{
		if (repeat == ReminderRepeat.None)
		{
			return due;
		}
		zone = ZoneOf(due, zone);
		DateTime wall = TimeZoneInfo.ConvertTime(due, zone).DateTime;
		DateTimeOffset dateTimeOffset;
		do
		{
			wall = ((repeat == ReminderRepeat.Weekly) ? wall.AddDays(7.0) : wall.AddDays(1.0));
			if (repeat == ReminderRepeat.Weekdays)
			{
				while (true)
				{
					DayOfWeek dayOfWeek = wall.DayOfWeek;
					if ((dayOfWeek != 0 && dayOfWeek != DayOfWeek.Saturday) || 1 == 0)
					{
						break;
					}
					wall = wall.AddDays(1.0);
				}
			}
			dateTimeOffset = AtWallClock(wall, zone);
		}
		while (dateTimeOffset <= now);
		return dateTimeOffset;
	}

	public static DateTimeOffset TomorrowAt(DateTimeOffset now, int hour, TimeZoneInfo? zone = null)
	{
		zone = ZoneOf(now, zone);
		return AtWallClock(TimeZoneInfo.ConvertTime(now, zone).Date.AddDays(1.0).AddHours(hour), zone);
	}

	public static DateTimeOffset AtWallClock(DateTime wall, TimeZoneInfo zone)
	{
		wall = DateTime.SpecifyKind(wall, DateTimeKind.Unspecified);
		if (zone.IsInvalidTime(wall))
		{
			wall = wall.AddHours(1.0);
		}
		return new DateTimeOffset(wall, zone.GetUtcOffset(wall));
	}

	private static TimeZoneInfo ZoneOf(DateTimeOffset at, TimeZoneInfo? zone)
	{
		if (zone != null)
		{
			return zone;
		}
		TimeZoneInfo local = TimeZoneInfo.Local;
		if (!(local.GetUtcOffset(at) == at.Offset))
		{
			return TimeZoneInfo.CreateCustomTimeZone("fixed", at.Offset, "fixed", "fixed");
		}
		return local;
	}

	public static Reminder? Parse(string line, DateTimeOffset now)
	{
		return Parse(line, now, "en");
	}

	public static Reminder? Parse(string line, DateTimeOffset now, TimeZoneInfo? zone)
	{
		return Parse(line, now, "en", zone);
	}

	public static Reminder? Parse(string line, DateTimeOffset now, string language, TimeZoneInfo? zone = null)
	{
		string text2 = line.Trim();
		if (text2.Length == 0)
		{
			return null;
		}
		object obj;
		if (!TomorrowWords.TryGetValue(language ?? "", out string[] value))
		{
			obj = new string[1] { "tomorrow" };
		}
		else
		{
			string text3 = "tomorrow";
			string[] array = value;
			int num = 0;
			string[] array2 = new string[1 + array.Length];
			array2[num] = text3;
			num++;
			ReadOnlySpan<string> readOnlySpan = new ReadOnlySpan<string>(array);
			readOnlySpan.CopyTo(new Span<string>(array2).Slice(num, readOnlySpan.Length));
			num += readOnlySpan.Length;
			obj = array2;
		}
		string[] words = (string[])obj;
		bool flag = false;
		if (TakeTomorrow(ref text2))
		{
			flag = true;
		}
		TakeWord(ref text2, "in");
		if (!flag && TakeTomorrow(ref text2))
		{
			flag = true;
		}
		zone = ZoneOf(now, zone);
		DateTimeOffset due = (flag ? TomorrowAt(now, 9, zone) : now.AddHours(1.0));
		string text4 = text2.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
		DateTimeOffset? dateTimeOffset = ParseClock(text4, now, flag, zone);
		if (dateTimeOffset.HasValue)
		{
			DateTimeOffset valueOrDefault = dateTimeOffset.GetValueOrDefault();
			due = valueOrDefault;
			text2 = text2.Substring(text4.Length).TrimStart();
		}
		else
		{
			TimeSpan? timeSpan = ParseSpan(text4, ref text2);
			if (timeSpan.HasValue)
			{
				TimeSpan valueOrDefault2 = timeSpan.GetValueOrDefault();
				due = now + valueOrDefault2;
			}
		}
		string text5 = text2.Trim();
		return new Reminder(Guid.NewGuid().ToString("n").Substring(0, 8), (text5.Length > 0) ? text5 : "Reminder", due);
		bool TakeTomorrow(ref string text)
		{
			string[] array3 = words;
			foreach (string word in array3)
			{
				if (TakeWord(ref text, word))
				{
					return true;
				}
			}
			return false;
		}
	}

	private static DateTimeOffset? ParseClock(string word, DateTimeOffset now, bool tomorrow, TimeZoneInfo zone)
	{
		if (!word.Contains(':'))
		{
			return null;
		}
		if (!TimeSpan.TryParseExact(word, new string[2] { "h\\:mm", "hh\\:mm" }, CultureInfo.InvariantCulture, out var result))
		{
			return null;
		}
		DateTime date = TimeZoneInfo.ConvertTime(now, zone).Date;
		DateTimeOffset dateTimeOffset = AtWallClock((tomorrow ? date.AddDays(1.0) : date) + result, zone);
		return (!tomorrow && dateTimeOffset <= now) ? AtWallClock(date.AddDays(1.0) + result, zone) : dateTimeOffset;
	}

	private static TimeSpan? ParseSpan(string word, ref string rest)
	{
		if (word.Length == 0)
		{
			return null;
		}
		char c = char.ToLowerInvariant(word[word.Length - 1]);
		bool hasUnitSuffix = !char.IsDigit(c);
		if (hasUnitSuffix && c != 'h' && c != 'm' && c != 's')
		{
			return null;
		}
		string text2 = hasUnitSuffix ? word.Substring(0, word.Length - 1) : word;
		if (text2.Length == 0 || !int.TryParse(text2, NumberStyles.None, CultureInfo.InvariantCulture, out var result) || result <= 0)
		{
			return null;
		}
		if (hasUnitSuffix)
		{
			rest = rest.Substring(word.Length).TrimStart();
			return c switch
			{
				'h' => TimeSpan.FromHours(result),
				's' => TimeSpan.FromSeconds(result),
				_ => TimeSpan.FromMinutes(result),
			};
		}
		string afterWord = rest.Substring(word.Length).TrimStart();
		string text3 = afterWord.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
		if (text3.Length == 0)
		{
			return null;
		}
		string text4 = text3.ToLowerInvariant();
		if (text4.StartsWith("hour"))
		{
			rest = afterWord.Substring(text3.Length).TrimStart();
			return TimeSpan.FromHours(result);
		}
		if (text4.StartsWith("min"))
		{
			rest = afterWord.Substring(text3.Length).TrimStart();
			return TimeSpan.FromMinutes(result);
		}
		if (text4.StartsWith("sec"))
		{
			rest = afterWord.Substring(text3.Length).TrimStart();
			return TimeSpan.FromSeconds(result);
		}
		return null;
	}

	private static bool TakeWord(ref string rest, string word)
	{
		if (!rest.StartsWith(word, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		if (rest.Length > word.Length && rest[word.Length] != ' ')
		{
			return false;
		}
		rest = rest.Substring(word.Length).TrimStart();
		return true;
	}

	public static string Countdown(TimeSpan left)
	{
		double totalSeconds = left.TotalSeconds;
		if (!(totalSeconds < 60.0))
		{
			if (!(totalSeconds <= 3600.0))
			{
				if (totalSeconds <= 86400.0)
				{
					return $"{Math.Ceiling(left.TotalHours):0}h";
				}
				return $"{Math.Ceiling(left.TotalDays):0}d";
			}
			return $"{Math.Ceiling(left.TotalMinutes):0}m";
		}
		return "now";
	}
}
