using System;
using System.Collections.Generic;
using Moku.Core.Widgets;

namespace Moku.Core.Activities;

public static class MeetingClock
{
	public static CalendarEvent? Current(IReadOnlyList<CalendarEvent> events, DateTimeOffset now)
	{
		CalendarEvent calendarEvent = null;
		foreach (CalendarEvent @event in events)
		{
			if (!@event.AllDay && !(@event.Start > now) && !(@event.End <= now) && ((object)calendarEvent == null || @event.End < calendarEvent.End))
			{
				calendarEvent = @event;
			}
		}
		return calendarEvent;
	}

	public static string EndsIn(TimeSpan left)
	{
		if (left <= TimeSpan.Zero)
		{
			return "over";
		}
		int num = (int)Math.Ceiling(left.TotalMinutes);
		if (num >= 60)
		{
			int value = num / 60;
			int num2 = num % 60;
			if (num2 == 0)
			{
				return $"ends in {value} h";
			}
			return $"ends in {value} h {num2} min";
		}
		return $"ends in {Math.Max(1, num)} min";
	}
}
