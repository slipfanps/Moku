using System;

namespace Moku.Core.Widgets;

public readonly record struct TimeProgress(double Day, double Week, double Month, double Year)
{
	public static TimeProgress At(DateTime now, DayOfWeek firstDay = DayOfWeek.Monday)
	{
		double totalDays = now.TimeOfDay.TotalDays;
		double week = ((double)((now.DayOfWeek - firstDay + 7) % 7) + totalDays) / 7.0;
		double month = ((double)(now.Day - 1) + totalDays) / (double)DateTime.DaysInMonth(now.Year, now.Month);
		double year = ((double)(now.DayOfYear - 1) + totalDays) / (double)(DateTime.IsLeapYear(now.Year) ? 366 : 365);
		return new TimeProgress(totalDays, week, month, year);
	}
}
