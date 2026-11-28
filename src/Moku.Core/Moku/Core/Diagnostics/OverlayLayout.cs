using System;

namespace Moku.Core.Diagnostics;

public static class OverlayLayout
{
	public const float MinWidth = 76f;

	public const float Padding = 14f;

	public const float Gap = 12f;

	public const float BarWidth = 30f;

	public static readonly OverlayItem[] Order = new OverlayItem[7]
	{
		OverlayItem.Fps,
		OverlayItem.Cpu,
		OverlayItem.Gpu,
		OverlayItem.Ram,
		OverlayItem.Network,
		OverlayItem.Upload,
		OverlayItem.Clock
	};

	public static readonly OverlayItem[] DropOrder = new OverlayItem[7]
	{
		OverlayItem.Upload,
		OverlayItem.Network,
		OverlayItem.Clock,
		OverlayItem.Ram,
		OverlayItem.Gpu,
		OverlayItem.Cpu,
		OverlayItem.Fps
	};

	private static readonly (OverlayItem Item, float Width)[] Widths = new(OverlayItem, float)[7]
	{
		(OverlayItem.Fps, 48f),
		(OverlayItem.Cpu, 58f),
		(OverlayItem.Gpu, 58f),
		(OverlayItem.Ram, 60f),
		(OverlayItem.Network, 84f),
		(OverlayItem.Upload, 84f),
		(OverlayItem.Clock, 36f)
	};

	private const float TemperatureWidth = 36f;

	private const float TwelveHourWidth = 22f;

	public static bool HasBar(OverlayItem item)
	{
		if (item == OverlayItem.Cpu || item == OverlayItem.Gpu || item == OverlayItem.Ram)
		{
			return true;
		}
		return false;
	}

	public static float Width(OverlayItem items, bool cpuTemperature = false, bool gpuTemperature = false, bool twelveHourClock = false, bool bars = false)
	{
		return Width(items, bars, (OverlayItem item) => EstimatedSlot(item, cpuTemperature, gpuTemperature, twelveHourClock));
	}

	public static float WidestWidth(OverlayItem items, bool bars)
	{
		return Width(items, cpuTemperature: true, gpuTemperature: true, twelveHourClock: true, bars);
	}

	public static float Width(OverlayItem items, bool bars, Func<OverlayItem, float> slot)
	{
		if (!ShowsAnything(items))
		{
			return 0f;
		}
		float num = 28f;
		int num2 = 0;
		OverlayItem[] order = Order;
		foreach (OverlayItem overlayItem in order)
		{
			if (items.HasFlag(overlayItem))
			{
				num += slot(overlayItem) + ((bars && HasBar(overlayItem)) ? 30f : 0f);
				num2++;
			}
		}
		num += 12f * (float)Math.Max(0, num2 - 1);
		return MathF.Max(76f, num);
	}

	public static StripPlan Plan(OverlayItem chosen, bool bars, Func<OverlayItem, float> slot, float room)
	{
		chosen &= OverlayItem.All;
		if (!ShowsAnything(chosen))
		{
			return StripPlan.Empty;
		}
		if (bars && Width(chosen, bars: true, slot) <= room + 0.5f)
		{
			return new StripPlan(chosen, Bars: true, Width(chosen, bars: true, slot));
		}
		OverlayItem overlayItem = chosen;
		OverlayItem[] dropOrder = DropOrder;
		foreach (OverlayItem overlayItem2 in dropOrder)
		{
			float num = Width(overlayItem, bars: false, slot);
			if (num <= room + 0.5f)
			{
				return new StripPlan(overlayItem, Bars: false, num);
			}
			OverlayItem overlayItem3 = overlayItem & ~overlayItem2;
			if (!ShowsAnything(overlayItem3))
			{
				break;
			}
			overlayItem = overlayItem3;
		}
		return new StripPlan(overlayItem, Bars: false, Width(overlayItem, bars: false, slot));
	}

	private static float EstimatedSlot(OverlayItem item, bool cpuTemperature, bool gpuTemperature, bool twelveHourClock)
	{
		float num = 0f;
		(OverlayItem, float)[] widths = Widths;
		for (int i = 0; i < widths.Length; i++)
		{
			var (overlayItem, num2) = widths[i];
			if (overlayItem == item)
			{
				num = num2;
			}
		}
		if (item == OverlayItem.Cpu && cpuTemperature)
		{
			num += 36f;
		}
		if (item == OverlayItem.Gpu && gpuTemperature)
		{
			num += 36f;
		}
		if (item == OverlayItem.Clock && twelveHourClock)
		{
			num += 22f;
		}
		return num;
	}

	public static bool ShowsAnything(OverlayItem items)
	{
		return items != OverlayItem.None;
	}

	public static bool NeedsStats(OverlayItem items)
	{
		return (items & (OverlayItem.Cpu | OverlayItem.Gpu | OverlayItem.Ram | OverlayItem.Network | OverlayItem.Upload)) != 0;
	}

	public static OverlayItem Compose(bool fps, bool cpu, bool gpu, bool ram, bool network, bool clock, bool upload = false)
	{
		return (OverlayItem)((fps ? 1 : 0) | (cpu ? 2 : 0) | (gpu ? 4 : 0) | (ram ? 8 : 0) | (network ? 16 : 0) | (upload ? 64 : 0) | (clock ? 32 : 0));
	}
}
