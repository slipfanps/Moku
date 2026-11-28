using System;

namespace Moku.Core.Widgets;

public static class WidgetCover
{
	public static bool Covered(nint widget, ReadOnlySpan<nint> onTop, Func<nint, nint, bool> liesUnder)
	{
		if (onTop.Length == 0)
		{
			return false;
		}
		nint num = 0;
		bool flag = false;
		ReadOnlySpan<nint> readOnlySpan = onTop;
		for (int i = 0; i < readOnlySpan.Length; i++)
		{
			nint num2 = readOnlySpan[i];
			if (num2 == widget || num2 == 0)
			{
				return false;
			}
			if (num2 != num)
			{
				num = num2;
				flag = liesUnder(widget, num2);
			}
			if (flag)
			{
				return false;
			}
		}
		return true;
	}
}
