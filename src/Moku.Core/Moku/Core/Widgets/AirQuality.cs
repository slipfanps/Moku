namespace Moku.Core.Widgets;

public static class AirQuality
{
	public static AirBand BandOf(int usAqi)
	{
		if (usAqi <= 200)
		{
			if (usAqi <= 100)
			{
				if (usAqi <= 50)
				{
					return AirBand.Good;
				}
				return AirBand.Moderate;
			}
			if (usAqi <= 150)
			{
				return AirBand.SensitiveGroups;
			}
			return AirBand.Unhealthy;
		}
		if (usAqi <= 300)
		{
			return AirBand.VeryUnhealthy;
		}
		return AirBand.Hazardous;
	}
}
