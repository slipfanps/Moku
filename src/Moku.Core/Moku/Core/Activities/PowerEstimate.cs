using System;

namespace Moku.Core.Activities;

public static class PowerEstimate
{
	public static string Remaining(int seconds)
	{
		if (seconds < 0)
		{
			return "";
		}
		int num = Math.Max(1, (int)Math.Round((double)seconds / 60.0));
		if (num >= 60)
		{
			int value = num / 60;
			int num2 = num % 60;
			if (num2 == 0)
			{
				return $"{value} h left";
			}
			return $"{value} h {num2} min left";
		}
		return $"{num} min left";
	}
}
