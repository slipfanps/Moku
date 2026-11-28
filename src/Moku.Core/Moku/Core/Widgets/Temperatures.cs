using System;
using System.Collections.Generic;

namespace Moku.Core.Widgets;

public static class Temperatures
{
	private const double Lowest = 15.0;

	private const double Highest = 125.0;

	private const byte NoSystemBattery = 128;

	public static double? FromThermalZones(IEnumerable<double> tenthsOfKelvin)
	{
		double? num = null;
		foreach (double item in tenthsOfKelvin)
		{
			double num2 = item / 10.0 - 273.15;
			if (!(num2 < 15.0) && !(num2 > 125.0) && !(Math.Abs(num2 - 27.85) < 0.2) && (!num.HasValue || num2 > num))
			{
				num = num2;
			}
		}
		return num;
	}

	public static bool ZonesFollowCpu(byte batteryFlag)
	{
		return batteryFlag != 128;
	}

	public static double? FromDriver(ulong deciCelsius)
	{
		double num = (double)deciCelsius / 10.0;
		if (!(num < 15.0) && !(num > 125.0))
		{
			return num;
		}
		return null;
	}

	public static string Format(double celsius, bool fahrenheit)
	{
		return $"{Math.Round(fahrenheit ? (celsius * 9.0 / 5.0 + 32.0) : celsius):0}°";
	}

	public static int Heat(double celsius)
	{
		if (!(celsius >= 90.0))
		{
			return (celsius >= 80.0) ? 1 : 0;
		}
		return 2;
	}
}
