using System;
using System.Collections.Generic;

namespace Moku.Core.Media;

public sealed record LyricSheet(IReadOnlyList<LyricLine> Lines, bool Synced)
{
	public int IndexAt(TimeSpan position)
	{
		if (!Synced || Lines.Count == 0)
		{
			return -1;
		}
		int num = 0;
		int num2 = Lines.Count - 1;
		int result = -1;
		while (num <= num2)
		{
			int num3 = (num + num2) / 2;
			if (Lines[num3].At <= position)
			{
				result = num3;
				num = num3 + 1;
			}
			else
			{
				num2 = num3 - 1;
			}
		}
		return result;
	}
}
