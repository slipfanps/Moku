using System;
using System.Collections.Generic;

namespace Moku.Core.Motion;

public static class ListScroll
{
	public const int WheelNotch = 120;

	public static float Max(float content, float viewport)
	{
		return MathF.Max(0f, content - viewport);
	}

	public static bool Overflows(float content, float viewport)
	{
		return Max(content, viewport) > 0.5f;
	}

	public static float Clamp(float offset, float content, float viewport)
	{
		if (!float.IsFinite(offset))
		{
			return 0f;
		}
		return Math.Clamp(offset, 0f, Max(content, viewport));
	}

	public static float Wheel(float offset, int delta, float perNotch, float content, float viewport)
	{
		return Clamp(Clamp(offset, content, viewport) - (float)delta / 120f * perNotch, content, viewport);
	}

	public static float Reveal(float offset, float top, float bottom, float content, float viewport)
	{
		offset = Clamp(offset, content, viewport);
		if (bottom - top >= viewport || top < offset)
		{
			return Clamp(top, content, viewport);
		}
		if (bottom > offset + viewport)
		{
			return Clamp(bottom - viewport, content, viewport);
		}
		return offset;
	}

	public static ScrollThumb Thumb(float offset, float content, float viewport, float track, float minThumb)
	{
		float num = Max(content, viewport);
		if (track <= 0f || num <= 0f)
		{
			return new ScrollThumb(0f, MathF.Max(0f, track));
		}
		float num2 = Math.Clamp(track * viewport / content, MathF.Min(minThumb, track), track);
		return new ScrollThumb((track - num2) * Clamp(offset, content, viewport) / num, num2);
	}

	public static float Drag(float startOffset, float travel, float content, float viewport, float track, float minThumb)
	{
		float num = track - Thumb(startOffset, content, viewport, track, minThumb).Length;
		if (num <= 0f)
		{
			return Clamp(startOffset, content, viewport);
		}
		return Clamp(Clamp(startOffset, content, viewport) + travel * Max(content, viewport) / num, content, viewport);
	}

	public static float Page(float offset, bool towardEnd, float content, float viewport)
	{
		return Clamp(Clamp(offset, content, viewport) + (towardEnd ? 1f : (-1f)) * viewport * 0.85f, content, viewport);
	}

	public static (int First, int Last) Shown(IReadOnlyList<float> tops, IReadOnlyList<float> heights, float offset, float viewport)
	{
		int num = -1;
		int item = -1;
		int num2 = Math.Min(tops.Count, heights.Count);
		for (int i = 0; i < num2; i++)
		{
			if (!(MathF.Min(tops[i] + heights[i], offset + viewport) - MathF.Max(tops[i], offset) < heights[i] / 2f))
			{
				if (num < 0)
				{
					num = i;
				}
				item = i;
			}
		}
		if (num >= 0 || num2 == 0)
		{
			return (First: num, Last: item);
		}
		for (int j = 0; j < num2; j++)
		{
			if (tops[j] + heights[j] > offset)
			{
				return (First: j, Last: j);
			}
		}
		return (First: num2 - 1, Last: num2 - 1);
	}
}
