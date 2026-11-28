using System;

namespace Moku.Core.Motion;

public static class Corners
{
	public const int DefaultPercent = 100;

	public static float FromPercent(int percent)
	{
		return (float)Math.Clamp(percent, 0, 100) / 100f;
	}

	public static float Radius(float height, float expand, float cardRadius, bool locked, float roundness)
	{
		float num = Math.Clamp(roundness, 0f, 1f);
		float num2 = height / 2f * num;
		float num3 = cardRadius * num;
		if (locked)
		{
			num2 = MathF.Min(num2, num3);
		}
		return num2 + (num3 - num2) * Math.Clamp(expand, 0f, 1f);
	}

	public static float ConcentricInset(float inset, float endRadius, float innerRadius)
	{
		return MathF.Max(inset, endRadius - innerRadius);
	}
}
