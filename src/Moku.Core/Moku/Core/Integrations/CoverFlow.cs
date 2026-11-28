using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Integrations;

public static class CoverFlow
{
	public const float Reach = 3.2f;

	private const float NearGap = 0.72f;

	private const float FarGap = 0.24f;

	private const float SideScale = 0.78f;

	public static CoverFlowPlace Place(float offset)
	{
		float num = MathF.Abs(offset);
		float num2 = MathF.Min(num, 1f);
		float num3 = MathF.Max(num - 1f, 0f);
		float x = (float)MathF.Sign(offset) * (0.72f * num2 + 0.24f * num3);
		float scale = 1f - 0.22000003f * num2 - 0.04f * num3;
		float turn = Math.Clamp(offset, -1f, 1f);
		float alpha = Math.Clamp(1f - 0.22f * num3 - ((num > 2.2f) ? (num - 2.2f) : 0f), 0f, 1f);
		return new CoverFlowPlace(x, scale, turn, alpha);
	}

	public static IReadOnlyList<int> DrawOrder(int count, float scroll)
	{
		List<int> list = new List<int>();
		for (int j = 0; j < count; j++)
		{
			if (MathF.Abs((float)j - scroll) < 3.2f)
			{
				list.Add(j);
			}
		}
		List<int> list2 = new List<int>();
		list2.AddRange(list.OrderByDescending((int i) => MathF.Abs((float)i - scroll)));
		return new _003C_003Ez__ReadOnlyList<int>(list2);
	}
}
