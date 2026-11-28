using System;

namespace Moku.Core.Integrations;

public static class GlassBlur
{
	public const int Min = 0;

	public const int Max = 100;

	public const int Default = 50;

	private const float Range = 4f;

	private const float ClearestTint = 0.7f;

	public static int Clamp(int percent)
	{
		return Math.Clamp(percent, 0, 100);
	}

	public static float Factor(int percent)
	{
		return MathF.Pow(4f, (float)(Clamp(percent) - 50) / 50f);
	}

	public static GlassBlurLook For(int percent, float sigma, float scale = 1f)
	{
		int num = Clamp(percent);
		if (num == 50)
		{
			return new GlassBlurLook(sigma, scale, 1f);
		}
		float num2 = sigma * Factor(num);
		float scale2 = ((num2 > sigma) ? (scale * sigma / num2) : scale);
		float tint = ((num >= 50) ? 1f : (0.7f + 0.3f * (float)num / 50f));
		return new GlassBlurLook(num2, scale2, tint);
	}
}
