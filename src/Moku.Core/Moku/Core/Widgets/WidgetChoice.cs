using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Widgets;

public static class WidgetChoice
{
	public const int MaxTiles = 4;

	public static readonly IReadOnlyList<WidgetTiles> Catalogue = new _003C_003Ez__ReadOnlyArray<WidgetTiles>(new WidgetTiles[20]
	{
		WidgetTiles.Date,
		WidgetTiles.Timer,
		WidgetTiles.Weather,
		WidgetTiles.Stats,
		WidgetTiles.Clock,
		WidgetTiles.Todo,
		WidgetTiles.Photos,
		WidgetTiles.Battery,
		WidgetTiles.DayClock,
		WidgetTiles.Note,
		WidgetTiles.Countdown,
		WidgetTiles.Calculator,
		WidgetTiles.Currency,
		WidgetTiles.Website,
		WidgetTiles.Ping,
		WidgetTiles.PlayTime,
		WidgetTiles.ScreenTime,
		WidgetTiles.Air,
		WidgetTiles.Sun,
		WidgetTiles.Progress
	});

	public static IReadOnlyList<WidgetTiles> Parse(IReadOnlyList<string>? names, WidgetTiles fallback)
	{
		if (names == null)
		{
			return InOrder(fallback);
		}
		List<WidgetTiles> list = new List<WidgetTiles>();
		foreach (string name in names)
		{
			if (Enum.TryParse<WidgetTiles>(name, ignoreCase: true, out var result) && Catalogue.Contains(result) && !list.Contains(result))
			{
				list.Add(result);
				if (list.Count == 4)
				{
					break;
				}
			}
		}
		return list;
	}

	public static IReadOnlyList<string> Names(IReadOnlyList<WidgetTiles> tiles)
	{
		List<string> list = new List<string>();
		list.AddRange(tiles.Select((WidgetTiles t) => t.ToString()));
		return new _003C_003Ez__ReadOnlyList<string>(list);
	}

	public static IReadOnlyList<WidgetTiles> Toggle(IReadOnlyList<WidgetTiles> tiles, WidgetTiles tile)
	{
		if (tiles.Contains(tile))
		{
			List<WidgetTiles> list = new List<WidgetTiles>();
			list.AddRange(tiles.Where((WidgetTiles t) => t != tile));
			return new _003C_003Ez__ReadOnlyList<WidgetTiles>(list);
		}
		if (tiles.Count >= 4)
		{
			return tiles;
		}
		int num = 0;
		WidgetTiles[] array = new WidgetTiles[1 + tiles.Count];
		foreach (WidgetTiles tile2 in tiles)
		{
			array[num] = tile2;
			num++;
		}
		array[num] = tile;
		return new _003C_003Ez__ReadOnlyArray<WidgetTiles>(array);
	}

	public static IReadOnlyList<WidgetTiles> InOrder(WidgetTiles flags)
	{
		List<WidgetTiles> list = new List<WidgetTiles>();
		list.AddRange(Catalogue.Where((WidgetTiles t) => flags.HasFlag(t)).Take(4));
		return new _003C_003Ez__ReadOnlyList<WidgetTiles>(list);
	}
}
