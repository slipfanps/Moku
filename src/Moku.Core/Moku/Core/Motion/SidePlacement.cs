using System;
using System.Collections.Generic;
using Moku.Core.Integrations;

namespace Moku.Core.Motion;

public static class SidePlacement
{
	public const int DefaultPercent = 50;

	private const int TouchSlack = 2;

	public static IslandEdge Effective(IslandEdge asked, PixelRect monitor, IReadOnlyList<PixelRect> allMonitors)
	{
		if (asked == IslandEdge.Top)
		{
			return asked;
		}
		foreach (PixelRect allMonitor in allMonitors)
		{
			if (!(allMonitor == monitor) && allMonitor.Top < monitor.Bottom && allMonitor.Bottom > monitor.Top)
			{
				if (asked == IslandEdge.Left && Math.Abs(allMonitor.Right - monitor.Left) <= 2)
				{
					return IslandEdge.Top;
				}
				if (asked == IslandEdge.Right && Math.Abs(allMonitor.Left - monitor.Right) <= 2)
				{
					return IslandEdge.Top;
				}
			}
		}
		return asked;
	}

	public static (int X, int Y, int CentreY) Place(IslandEdge edge, PixelRect work, int stageWidth, int stageHeight, int padding, int percent)
	{
		int num = work.Top + (int)Math.Round((double)(work.Height * Math.Clamp(percent, 0, 100)) / 100.0);
		int num2 = Math.Clamp(num - stageHeight / 2, work.Top, Math.Max(work.Top, work.Bottom - stageHeight));
		return (X: (edge == IslandEdge.Left) ? (work.Left - padding) : (work.Right - stageWidth + padding), Y: num2, CentreY: num - num2);
	}

	public static float Along(float centre, float length, float stageLength, float margin)
	{
		return Math.Clamp(centre - length / 2f, margin, Math.Max(margin, stageLength - margin - length));
	}
}
