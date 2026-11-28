using System;

namespace Moku.Core.Recording;

public sealed class SourceClock(long toleranceFrames)
{
	private long? _next;

	public long Place(long measuredStart, int frames)
	{
		long? next = _next;
		long num;
		if (next.HasValue)
		{
			long valueOrDefault = next.GetValueOrDefault();
			if (Math.Abs(measuredStart - valueOrDefault) < toleranceFrames)
			{
				num = valueOrDefault;
				goto IL_002c;
			}
		}
		num = measuredStart;
		goto IL_002c;
		IL_002c:
		long num2 = num;
		_next = num2 + frames;
		return num2;
	}
}
