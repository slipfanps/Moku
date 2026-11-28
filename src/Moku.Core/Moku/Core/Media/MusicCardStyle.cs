using System;
using System.Collections.Generic;

namespace Moku.Core.Media;

public static class MusicCardStyle
{
	public const string BackgroundAlbum = "album";

	public const string BackgroundPlain = "plain";

	public const string BarWave = "wave";

	public const string BarPixels = "pixels";

	public const string BarComet = "comet";

	public const string BarShape = "shape";

	public const string BarSimple = "simple";

	public const string BarHearts = "hearts";

	public static readonly string[] Bars = new string[6] { "wave", "pixels", "comet", "shape", "simple", "hearts" };

	public static string Bar(string? key)
	{
		if (key == null || !((ReadOnlySpan<string>)Bars).Contains(key, (IEqualityComparer<string>?)StringComparer.OrdinalIgnoreCase))
		{
			return "wave";
		}
		return key.ToLowerInvariant();
	}

	public static bool AlbumBackground(string? key)
	{
		return !string.Equals(key, "plain", StringComparison.OrdinalIgnoreCase);
	}

	public static float[] SongShape(string seed, int count)
	{
		uint x = 7u;
		foreach (char c in seed)
		{
			x = x * 31 + c;
		}
		float[] array = new float[count];
		float num = 0.5f;
		for (int j = 0; j < count; j++)
		{
			num = Math.Clamp(num + (Next() - 0.5f) * 0.45f, 0.15f, 1f);
			float num2 = Math.Min(1f, Math.Min((float)(j + 2) / 10f, (float)(count - j) / 8f + 0.2f));
			array[j] = Math.Max(0.14f, num * (0.6f + 0.4f * Next()) * num2);
		}
		return array;
		float Next()
		{
			return (float)(x = x * 1664525 + 1013904223) / 4.2949673E+09f;
		}
	}

	public static float WheelStep(float level, int wheelDelta)
	{
		float num = ((wheelDelta > 0) ? 0.05f : (-0.05f));
		return Math.Clamp(MathF.Round((level + num) * 20f) / 20f, 0f, 1f);
	}
}
