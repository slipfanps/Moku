using System;

namespace Moku.Core.Integrations;

public static class NoticeFlip
{
	public const int WheelNotch = 120;

	public const float SwipeDistance = 14f;

	public static (int Steps, int Carry) Wheel(int carried, int delta)
	{
		if (carried != 0 && delta != 0 && Math.Sign(carried) != Math.Sign(delta))
		{
			carried = 0;
		}
		int num = carried + delta;
		int num2 = num / 120;
		return (Steps: -num2, Carry: num - num2 * 120);
	}

	public static int Swipe(float travel)
	{
		if (float.IsFinite(travel) && !(MathF.Abs(travel) < 14f))
		{
			if (!(travel < 0f))
			{
				return -1;
			}
			return 1;
		}
		return 0;
	}
}
