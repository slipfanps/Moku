using System;
using System.Collections.Generic;
using System.Globalization;

namespace Moku.Core.Widgets;

public static class IcsCalendar
{
	private sealed class RawEvent
	{
		public string? Summary;

		public string? DtStart;

		public string? StartParams;

		public string? DtEnd;

		public string? EndParams;

		public string? RRule;

		public string? Location;

		public string? Description;

		public string? Url;

		public string? Conference;

		public string? Uid;

		public string? RecurrenceId;

		public string? RecurrenceIdParams;

		public string? Status;

		public List<(string Value, string? Params)> ExDates { get; } = new List<(string, string)>();
	}

	private sealed record Rule(string Freq, int Interval, int? Count, DateTimeOffset? Until, HashSet<DayOfWeek> ByDay);

	private readonly record struct IcsTime(DateTime Wall, TimeZoneInfo Zone, bool AllDay)
	{
		public DateTimeOffset Instant => At(Wall, Zone);
	}

	private const int MaxRecurrenceInstances = 400;

	private const int MaxRecurrenceSteps = 20000;

	public static IReadOnlyList<CalendarEvent> Parse(string ics, DateTimeOffset windowStart, DateTimeOffset windowEnd)
	{
		List<RawEvent> list = Read(Unfold(ics));
		Dictionary<string, TimeZoneInfo> zones = new Dictionary<string, TimeZoneInfo>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, HashSet<DateTime>> dictionary = new Dictionary<string, HashSet<DateTime>>(StringComparer.Ordinal);
		foreach (RawEvent item3 in list)
		{
			if (item3.Uid != null && item3.RecurrenceId != null && TryParseTime(item3.RecurrenceId, item3.RecurrenceIdParams, zones, out var result))
			{
				if (!dictionary.TryGetValue(item3.Uid, out var value))
				{
					value = (dictionary[item3.Uid] = new HashSet<DateTime>());
				}
				value.Add(result.Instant.UtcDateTime);
			}
		}
		List<CalendarEvent> list2 = new List<CalendarEvent>();
		foreach (RawEvent item4 in list)
		{
			if (item4.DtStart == null || string.Equals(item4.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			HashSet<DateTime> hashSet2 = new HashSet<DateTime>();
			foreach (var exDate in item4.ExDates)
			{
				string item = exDate.Value;
				string item2 = exDate.Params;
				string[] array = item.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
				for (int i = 0; i < array.Length; i++)
				{
					if (TryParseTime(array[i], item2, zones, out var result2))
					{
						hashSet2.Add(result2.Instant.UtcDateTime);
					}
				}
			}
			if (item4.RecurrenceId == null && item4.Uid != null && dictionary.TryGetValue(item4.Uid, out var value2))
			{
				hashSet2.UnionWith(value2);
			}
			Expand(list2, item4, (item4.RecurrenceId == null) ? item4.RRule : null, hashSet2, zones, windowStart, windowEnd);
		}
		list2.Sort((CalendarEvent a, CalendarEvent b) => a.Start.CompareTo(b.Start));
		return list2;
	}

	private static List<RawEvent> Read(List<string> lines)
	{
		List<RawEvent> list = new List<RawEvent>();
		RawEvent rawEvent = null;
		int num = 0;
		foreach (string line in lines)
		{
			if (line.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase))
			{
				rawEvent = new RawEvent();
				num = 0;
			}
			else
			{
				if (rawEvent == null)
				{
					continue;
				}
				if (line.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase))
				{
					list.Add(rawEvent);
					rawEvent = null;
				}
				else if (line.StartsWith("BEGIN:", StringComparison.OrdinalIgnoreCase))
				{
					num++;
				}
				else if (line.StartsWith("END:", StringComparison.OrdinalIgnoreCase))
				{
					num = Math.Max(0, num - 1);
				}
				else
				{
					if (num > 0)
					{
						continue;
					}
					int num2 = line.IndexOf(':');
					if (num2 >= 0)
					{
						string text = line.Substring(0, num2);
						string text2 = line.Substring(num2 + 1);
						int num3 = text.IndexOf(';');
						string text3 = ((num3 < 0) ? text : text.Substring(0, num3)).ToUpperInvariant();
						string text4 = ((num3 < 0) ? null : text.Substring(num3 + 1));
						switch (text3)
						{
						case "SUMMARY":
							rawEvent.Summary = Unescape(text2);
							break;
						case "DTSTART":
							rawEvent.DtStart = text2;
							rawEvent.StartParams = text4;
							break;
						case "DTEND":
							rawEvent.DtEnd = text2;
							rawEvent.EndParams = text4;
							break;
						case "RRULE":
							rawEvent.RRule = text2;
							break;
						case "EXDATE":
							rawEvent.ExDates.Add((text2, text4));
							break;
						case "UID":
							rawEvent.Uid = text2.Trim();
							break;
						case "RECURRENCE-ID":
							rawEvent.RecurrenceId = text2;
							rawEvent.RecurrenceIdParams = text4;
							break;
						case "STATUS":
							rawEvent.Status = text2.Trim();
							break;
						case "LOCATION":
							rawEvent.Location = Unescape(text2);
							break;
						case "DESCRIPTION":
							rawEvent.Description = Unescape(text2);
							break;
						case "URL":
							rawEvent.Url = text2;
							break;
						case "X-GOOGLE-CONFERENCE":
							rawEvent.Conference = text2;
							break;
						}
					}
				}
			}
		}
		return list;
	}

	private static void Expand(List<CalendarEvent> into, RawEvent raw, string? rrule, HashSet<DateTime> skip, Dictionary<string, TimeZoneInfo> zones, DateTimeOffset windowStart, DateTimeOffset windowEnd)
	{
		if (!TryParseTime(raw.DtStart, raw.StartParams, zones, out var start))
		{
			return;
		}
		string title = raw.Summary ?? "(no title)";
		string link = MeetingLinks.Find(raw.Conference, raw.Url, raw.Location, raw.Description);
		IcsTime result;
		IcsTime? icsTime = ((raw.DtEnd != null && TryParseTime(raw.DtEnd, raw.EndParams, zones, out result)) ? new IcsTime?(result) : ((IcsTime?)null));
		TimeSpan? obj;
		if (icsTime.HasValue)
		{
			IcsTime valueOrDefault = icsTime.GetValueOrDefault();
			if (valueOrDefault.Zone == start.Zone)
			{
				obj = valueOrDefault.Wall - start.Wall;
				goto IL_00e2;
			}
		}
		obj = null;
		goto IL_00e2;
		IL_00e2:
		TimeSpan? wallLength = obj;
		TimeSpan length = (icsTime.HasValue ? (icsTime.GetValueOrDefault().Instant - start.Instant) : (start.AllDay ? TimeSpan.FromDays(1) : TimeSpan.FromHours(1)));
		if (!icsTime.HasValue && start.AllDay)
		{
			wallLength = TimeSpan.FromDays(1);
		}
		if (rrule == null)
		{
			DateTimeOffset instant = start.Instant;
			DateTimeOffset dateTimeOffset = EndOf(start.Wall, instant);
			if (dateTimeOffset > windowStart && instant < windowEnd)
			{
				into.Add(new CalendarEvent(title, instant, dateTimeOffset, start.AllDay, link));
			}
			return;
		}
		Rule rule = ParseRule(rrule, zones);
		string freq = rule.Freq;
		if ((!(freq == "DAILY") && !(freq == "WEEKLY")) || 1 == 0)
		{
			return;
		}
		int num = ((rule.Freq == "DAILY") ? rule.Interval : (7 * rule.Interval));
		int num2 = ((rule.Freq == "WEEKLY" && rule.ByDay.Count > 0) ? 1 : num);
		DateTime wall2 = start.Wall;
		if (!rule.Count.HasValue)
		{
			double totalDays = (windowStart - start.Instant - length).TotalDays;
			int num3 = (int)Math.Min(int.MaxValue / Math.Max(1, num), Math.Floor(totalDays / (double)num)) - 1;
			if (num3 > 0)
			{
				wall2 = wall2.AddDays((double)num3 * (double)num);
			}
		}
		int num4 = 0;
		int num5 = 0;
		for (int i = 0; num5 < 400 && i < 20000; i++, wall2 = wall2.AddDays(num2))
		{
			DateTimeOffset dateTimeOffset2 = At(wall2, start.Zone);
			if (dateTimeOffset2 >= windowEnd)
			{
				break;
			}
			DateTimeOffset? until = rule.Until;
			if (until.HasValue)
			{
				DateTimeOffset valueOrDefault2 = until.GetValueOrDefault();
				if (dateTimeOffset2 > valueOrDefault2)
				{
					break;
				}
			}
			int? count = rule.Count;
			if (count.HasValue)
			{
				int valueOrDefault3 = count.GetValueOrDefault();
				if (num4 >= valueOrDefault3)
				{
					break;
				}
			}
			if (rule.Freq == "WEEKLY" && rule.ByDay.Count > 0)
			{
				int num6 = (wall2.Date - start.Wall.Date).Days / 7;
				if (!rule.ByDay.Contains(wall2.DayOfWeek) || num6 % rule.Interval != 0)
				{
					continue;
				}
			}
			num4++;
			if (!skip.Contains(dateTimeOffset2.UtcDateTime))
			{
				DateTimeOffset dateTimeOffset3 = EndOf(wall2, dateTimeOffset2);
				if (!(dateTimeOffset3 <= windowStart))
				{
					into.Add(new CalendarEvent(title, dateTimeOffset2, dateTimeOffset3, start.AllDay, link));
					num5++;
				}
			}
		}
		DateTimeOffset EndOf(DateTime wall, DateTimeOffset at)
		{
			if (!wallLength.HasValue)
			{
				return at + length;
			}
			TimeSpan valueOrDefault4 = wallLength.GetValueOrDefault();
			return At(wall + valueOrDefault4, start.Zone);
		}
	}

	private static Rule ParseRule(string text, Dictionary<string, TimeZoneInfo> zones)
	{
		string freq = "";
		int interval = 1;
		int? count = null;
		DateTimeOffset? until = null;
		HashSet<DayOfWeek> hashSet = new HashSet<DayOfWeek>();
		string[] array = text.Split(';', StringSplitOptions.RemoveEmptyEntries);
		foreach (string text2 in array)
		{
			int num = text2.IndexOf('=');
			if (num < 0)
			{
				continue;
			}
			string text3 = text2.Substring(0, num).ToUpperInvariant();
			string text4 = text2.Substring(num + 1);
			switch (text3)
			{
			case "FREQ":
				freq = text4.ToUpperInvariant();
				break;
			case "INTERVAL":
			{
				if (int.TryParse(text4, out var result2) && result2 > 0)
				{
					interval = result2;
				}
				break;
			}
			case "COUNT":
			{
				if (int.TryParse(text4, out var result3))
				{
					count = result3;
				}
				break;
			}
			case "UNTIL":
			{
				if (TryParseTime(text4, null, zones, out var result))
				{
					until = result.Instant;
				}
				break;
			}
			case "BYDAY":
			{
				string[] array2 = text4.Split(',');
				foreach (string text5 in array2)
				{
					object obj;
					if (text5.Length < 2)
					{
						obj = "";
					}
					else
					{
						obj = text5.Substring(text5.Length - 2).ToUpperInvariant();
					}
					DayOfWeek? dayOfWeek = (string)obj switch
					{
						"MO" => DayOfWeek.Monday, 
						"TU" => DayOfWeek.Tuesday, 
						"WE" => DayOfWeek.Wednesday, 
						"TH" => DayOfWeek.Thursday, 
						"FR" => DayOfWeek.Friday, 
						"SA" => DayOfWeek.Saturday, 
						"SU" => DayOfWeek.Sunday, 
						_ => null, 
					};
					if (dayOfWeek.HasValue)
					{
						DayOfWeek valueOrDefault = dayOfWeek.GetValueOrDefault();
						hashSet.Add(valueOrDefault);
					}
				}
				break;
			}
			}
		}
		return new Rule(freq, interval, count, until, hashSet);
	}

	private static DateTimeOffset At(DateTime wall, TimeZoneInfo zone)
	{
		wall = DateTime.SpecifyKind(wall, DateTimeKind.Unspecified);
		if (zone.IsInvalidTime(wall))
		{
			wall = wall.AddHours(1.0);
		}
		return TimeZoneInfo.ConvertTime(new DateTimeOffset(wall, zone.GetUtcOffset(wall)), TimeZoneInfo.Local);
	}

	public static bool TryParseDate(string value, string? parameters, out DateTimeOffset result, out bool allDay)
	{
		IcsTime result2;
		bool flag = TryParseTime(value, parameters, null, out result2);
		result = (flag ? result2.Instant : default(DateTimeOffset));
		allDay = flag && result2.AllDay;
		return flag;
	}

	private static bool TryParseTime(string value, string? parameters, Dictionary<string, TimeZoneInfo>? zones, out IcsTime result)
	{
		result = default(IcsTime);
		value = value.Trim();
		if ((parameters != null && parameters.Contains("VALUE=DATE", StringComparison.OrdinalIgnoreCase) && !parameters.Contains("VALUE=DATE-TIME", StringComparison.OrdinalIgnoreCase)) || value.Length == 8)
		{
			if (!DateTime.TryParseExact((value.Length >= 8) ? value.Substring(0, 8) : value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result2))
			{
				return false;
			}
			result = new IcsTime(result2, TimeZoneInfo.Local, AllDay: true);
			return true;
		}
		bool flag = value.EndsWith('Z');
		string s;
		if (!flag)
		{
			s = value;
		}
		else
		{
			string text = value;
			s = text.Substring(0, text.Length - 1);
		}
		if (!DateTime.TryParseExact(s, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result3))
		{
			return false;
		}
		result = new IcsTime(result3, flag ? TimeZoneInfo.Utc : ZoneOf(parameters, zones), AllDay: false);
		return true;
	}

	private static TimeZoneInfo ZoneOf(string? parameters, Dictionary<string, TimeZoneInfo>? zones)
	{
		string text = Parameter(parameters, "TZID");
		if (text == null)
		{
			return TimeZoneInfo.Local;
		}
		if (zones != null && zones.TryGetValue(text, out TimeZoneInfo value))
		{
			return value;
		}
		TimeZoneInfo timeZoneInfo = TimeZoneInfo.Local;
		string text2 = text;
		while (text2.Length > 0)
		{
			if (TimeZoneInfo.TryFindSystemTimeZoneById(text2, out TimeZoneInfo timeZoneInfo2))
			{
				timeZoneInfo = timeZoneInfo2;
				break;
			}
			int num = text2.IndexOf('/');
			if (num < 0 || text2.IndexOf('/', num + 1) < 0)
			{
				break;
			}
			text2 = text2.Substring(num + 1);
		}
		if (zones != null)
		{
			zones[text] = timeZoneInfo;
		}
		return timeZoneInfo;
	}

	private static string? Parameter(string? parameters, string name)
	{
		if (parameters == null)
		{
			return null;
		}
		string[] array = parameters.Split(';');
		foreach (string text in array)
		{
			int num = text.IndexOf('=');
			if (num >= 0 && text.Substring(0, num).Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
			{
				string text2 = text.Substring(num + 1).Trim().Trim('"')
					.Trim();
				if (text2.Length <= 0)
				{
					return null;
				}
				return text2;
			}
		}
		return null;
	}

	public static List<string> Unfold(string ics)
	{
		List<string> list = new List<string>();
		string[] array = ics.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].TrimEnd('\r');
			if (text.Length > 0 && (text[0] == ' ' || text[0] == '\t') && list.Count > 0)
			{
				List<string> list2 = list;
				list2[list2.Count - 1] += text.Substring(1);
			}
			else
			{
				list.Add(text);
			}
		}
		return list;
	}

	private static string Unescape(string value)
	{
		return value.Replace("\\n", " ").Replace("\\N", " ").Replace("\\,", ",")
			.Replace("\\;", ";")
			.Replace("\\\\", "\\");
	}
}
