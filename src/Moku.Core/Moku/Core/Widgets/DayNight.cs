using System;

namespace Moku.Core.Widgets;

public static class DayNight
{
	public static bool IsDay(DateTime placeNow, DateTime? sunrise, DateTime? sunset, bool providerIsDay)
	{
		if (sunrise.HasValue)
		{
			DateTime valueOrDefault = sunrise.GetValueOrDefault();
			if (sunset.HasValue)
			{
				DateTime valueOrDefault2 = sunset.GetValueOrDefault();
				TimeSpan timeOfDay = valueOrDefault.TimeOfDay;
				TimeSpan timeOfDay2 = valueOrDefault2.TimeOfDay;
				if (timeOfDay == timeOfDay2)
				{
					return providerIsDay;
				}
				TimeSpan timeOfDay3 = placeNow.TimeOfDay;
				if (!(timeOfDay < timeOfDay2))
				{
					if (!(timeOfDay3 >= timeOfDay))
					{
						return timeOfDay3 < timeOfDay2;
					}
					return true;
				}
				if (timeOfDay3 >= timeOfDay)
				{
					return timeOfDay3 < timeOfDay2;
				}
				return false;
			}
		}
		return providerIsDay;
	}

	public static DateTime PlaceNow(DateTimeOffset utcNow, TimeSpan utcOffset)
	{
		return utcNow.UtcDateTime + utcOffset;
	}
}
