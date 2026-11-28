using System;
using System.Runtime.CompilerServices;
using Moku.Core.Widgets;

namespace Moku.Services;

public sealed record WeatherSnapshot(string Place, double Temperature, double High, double Low, WeatherIcon Icon, bool Fahrenheit, DateTimeOffset At, bool Guessed = false, string Note = "", int Code = -1, bool IsDay = true, DateTime? Sunrise = null, DateTime? Sunset = null, TimeSpan UtcOffset = default(TimeSpan), int? UsAqi = null, double? Pm25 = null)
{
	public bool HasData => Place.Length > 0;

	public static readonly WeatherSnapshot Empty = new WeatherSnapshot("", 0.0, 0.0, 0.0, WeatherIcon.Cloud, Fahrenheit: false, default(DateTimeOffset), Guessed: false, "", -1, IsDay: true, null, null, default(TimeSpan), null, null);

	public WeatherIcon IconAt(DateTimeOffset now)
	{
		if (Code >= 0)
		{
			return WeatherService.IconFor(Code, DayNight.IsDay(DayNight.PlaceNow(now, UtcOffset), Sunrise, Sunset, IsDay));
		}
		return Icon;
	}
}
