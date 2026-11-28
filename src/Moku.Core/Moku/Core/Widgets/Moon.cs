using System;

namespace Moku.Core.Widgets;

public static class Moon
{
	public const double SynodicDays = 29.530588853;

	private static readonly DateTimeOffset KnownNew = new DateTimeOffset(2000, 1, 6, 18, 14, 0, TimeSpan.Zero);

	public static MoonState At(DateTimeOffset when)
	{
		double num = (when - KnownNew).TotalDays / 29.530588853 % 1.0;
		if (num < 0.0)
		{
			num += 1.0;
		}
		double lit = (1.0 - Math.Cos(Math.PI * 2.0 * num)) / 2.0;
		return new MoonState(num, lit, NameOf(num));
	}

	private static string NameOf(double age)
	{
		return (int)Math.Floor((age * 8.0 + 0.5) % 8.0) switch
		{
			0 => "New moon", 
			1 => "Waxing crescent", 
			2 => "First quarter", 
			3 => "Waxing gibbous", 
			4 => "Full moon", 
			5 => "Waning gibbous", 
			6 => "Last quarter", 
			_ => "Waning crescent", 
		};
	}
}
