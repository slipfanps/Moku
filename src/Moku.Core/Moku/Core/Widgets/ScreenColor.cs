using System;

namespace Moku.Core.Widgets;

public readonly record struct ScreenColor(byte R, byte G, byte B)
{
	public string Hex => $"#{R:X2}{G:X2}{B:X2}";

	public string Rgb => $"{R}, {G}, {B}";

	public string Hsl
	{
		get
		{
			double num = (double)(int)R / 255.0;
			double num2 = (double)(int)G / 255.0;
			double num3 = (double)(int)B / 255.0;
			double num4 = Math.Max(num, Math.Max(num2, num3));
			double num5 = Math.Min(num, Math.Min(num2, num3));
			double num6 = (num4 + num5) / 2.0;
			double a = 0.0;
			double num7 = 0.0;
			if (num4 > num5)
			{
				double num8 = num4 - num5;
				num7 = ((num6 > 0.5) ? (num8 / (2.0 - num4 - num5)) : (num8 / (num4 + num5)));
				a = ((num4 == num) ? ((num2 - num3) / num8 + (double)((num2 < num3) ? 6 : 0)) : ((num4 == num2) ? ((num3 - num) / num8 + 2.0) : ((num - num2) / num8 + 4.0)));
				a *= 60.0;
			}
			return $"hsl({Math.Round(a)}, {Math.Round(num7 * 100.0)}%, {Math.Round(num6 * 100.0)}%)";
		}
	}

	public bool IsLight => 0.2126 * (double)(int)R + 0.7152 * (double)(int)G + 0.0722 * (double)(int)B > 140.0;

	public static ScreenColor FromColorRef(uint colorRef)
	{
		return new ScreenColor((byte)(colorRef & 0xFF), (byte)((colorRef >> 8) & 0xFF), (byte)((colorRef >> 16) & 0xFF));
	}
}
