using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Widgets;

public static class WidgetLayout
{
	public static int Rows(WidgetTiles shown)
	{
		return Rows(WidgetChoice.InOrder(shown));
	}

	public static int Rows(IReadOnlyList<WidgetTiles> tiles)
	{
		if (Math.Min(tiles.Count, 4) < 3)
		{
			return 1;
		}
		return 2;
	}

	public static WidgetArrangement Arrange(WidgetTiles shown, float left, float top, float width, float rowHeight, float gap, float dialSize)
	{
		return Arrange(WidgetChoice.InOrder(shown), left, top, width, rowHeight, gap, dialSize);
	}

	public static WidgetArrangement Arrange(IReadOnlyList<WidgetTiles> chosen, float left, float top, float width, float rowHeight, float gap, float dialSize)
	{
		WidgetTiles[] array = chosen.Take(4).ToArray();
		if (array.Length == 4)
		{
			float num = (width - gap) / 2f;
			float y = top + rowHeight + gap;
			return new WidgetArrangement(new _003C_003Ez__ReadOnlyArray<WidgetSlot>(new WidgetSlot[4]
			{
				new WidgetSlot(array[0], new WidgetBox(left, top, num, rowHeight)),
				new WidgetSlot(array[1], new WidgetBox(left + num + gap, top, num, rowHeight)),
				new WidgetSlot(array[2], new WidgetBox(left, y, num, rowHeight)),
				new WidgetSlot(array[3], new WidgetBox(left + num + gap, y, num, rowHeight))
			}), left + width / 2f, top + rowHeight + gap / 2f, 2);
		}
		float dialY = top + rowHeight / 2f;
		if (array.Length <= 1)
		{
			return new WidgetArrangement(new _003C_003Ez__ReadOnlySingleElementList<WidgetSlot>(new WidgetSlot((array.Length == 1) ? array[0] : WidgetTiles.None, new WidgetBox(left, top, width - dialSize - gap, rowHeight))), left + width - dialSize / 2f, dialY, 1);
		}
		float num2 = (width - dialSize - gap * 2f) / 2f;
		List<WidgetSlot> list = new List<WidgetSlot>
		{
			new WidgetSlot(array[0], new WidgetBox(left, top, num2, rowHeight)),
			new WidgetSlot(array[1], new WidgetBox(left + width - num2, top, num2, rowHeight))
		};
		if (array.Length == 3)
		{
			list.Add(new WidgetSlot(array[2], new WidgetBox(left, top + rowHeight + gap, width, rowHeight)));
		}
		return new WidgetArrangement(list, left + width / 2f, dialY, (array.Length != 3) ? 1 : 2);
	}
}
