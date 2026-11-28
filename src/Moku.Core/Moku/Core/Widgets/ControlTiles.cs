using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Widgets;

public static class ControlTiles
{
	public const int Slots = 6;

	private static readonly ControlTile[] Spares = new ControlTile[3]
	{
		ControlTile.Output,
		ControlTile.Microphone,
		ControlTile.Input
	};

	public static IReadOnlyList<ControlTile> Pick(bool wifi, bool bluetooth, bool nightLight, bool focus, bool battery)
	{
		List<ControlTile> list = new List<ControlTile>(6);
		if (wifi)
		{
			list.Add(ControlTile.WiFi);
		}
		if (bluetooth)
		{
			list.Add(ControlTile.Bluetooth);
		}
		if (nightLight)
		{
			list.Add(ControlTile.NightLight);
		}
		if (focus)
		{
			list.Add(ControlTile.Focus);
		}
		list.Add(ControlTile.Mute);
		if (battery)
		{
			list.Add(ControlTile.Battery);
		}
		ControlTile[] spares = Spares;
		foreach (ControlTile item in spares)
		{
			if (list.Count < 6)
			{
				list.Add(item);
			}
		}
		return list;
	}

	public static bool NeedsDevices(IReadOnlyList<ControlTile> tiles)
	{
		if (!tiles.Contains(ControlTile.Output))
		{
			return tiles.Contains(ControlTile.Input);
		}
		return true;
	}
}
