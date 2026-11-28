using System;
using System.Collections.Generic;

namespace Moku.Core.Taskbar;

public static class TaskbarLayout
{
	public const float Padding = 10f;

	public const float Gap = 2f;

	public static TaskbarArrangement Arrange(IReadOnlyList<TaskbarSlot> slots, float padding = Padding)
	{
		List<PlacedSlot> list = new List<PlacedSlot>(slots.Count);
		float num = padding;
		for (int i = 0; i < slots.Count; i++)
		{
			if (i > 0)
			{
				num += 2f;
			}
			list.Add(new PlacedSlot(slots[i], num));
			num += slots[i].Width;
		}
		return new TaskbarArrangement(list, num + padding);
	}

	public static int HitIndex(TaskbarArrangement arrangement, float x)
	{
		for (int i = 0; i < arrangement.Slots.Count; i++)
		{
			PlacedSlot placedSlot = arrangement.Slots[i];
			if (!(x < placedSlot.X) && !(x >= placedSlot.X + placedSlot.Slot.Width))
			{
				if (placedSlot.Slot.Kind != TaskbarSlotKind.Divider && placedSlot.Slot.Kind != TaskbarSlotKind.Gap)
				{
					return i;
				}
				return -1;
			}
		}
		return -1;
	}

	public static float CentredLeft(float screenWidth, float width)
	{
		return MathF.Max(0f, (screenWidth - width) / 2f);
	}
}
