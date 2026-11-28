using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Taskbar;

// What a drop does to the dragged app: nothing, a new place among the pins, a new pin, a pin taken off while the app
// keeps running, or a pin taken off an app that is not running, which leaves the bar.
public enum DockDropKind
{
	Stay,
	Move,
	Pin,
	Unpin,
	Remove
}

// Where a dragged app lands. Pinned and Index say where its gap sits while it is held: a place among the other pinned
// apps, or among the other running ones after the divider. Remove keeps the gap where the app was, since it goes.
public readonly record struct DockDrop(DockDropKind Kind, bool Pinned, int Index)
{
	public bool Changes => Kind != DockDropKind.Stay;
}

// One app on the bar as a drag sees it: its slot, whether it is pinned and running, and for a running app where its
// first window sits among all the windows (the running apps after the divider follow that order).
public readonly record struct DockEntry(int Slot, bool Pinned, bool Running, int Order = int.MaxValue);

// The Dock's drag rules, kept apart from the window so they can be tested: the pinned apps come first, then (after the
// divider, when both sides have apps) the running apps that are not pinned. Positions are the arrangement's own, from
// the left of the bar's content.
public static class DockDrag
{
	// How far an icon is pulled up off the bar before letting go removes it, as the Dock's "Remove" does.
	public const float RemoveLift = 40f;

	public static DockDrop Drop(TaskbarArrangement layout, IReadOnlyList<DockEntry> apps, int divider, int dragged, float x, float lift)
	{
		DockEntry me = apps[dragged];
		int home = PlaceOnSide(apps, dragged);
		if (lift > RemoveLift)
		{
			if (!me.Pinned)
			{
				return new DockDrop(DockDropKind.Stay, Pinned: false, home);
			}
			return me.Running ? new DockDrop(DockDropKind.Unpin, Pinned: false, RunningPlace(apps, dragged)) : new DockDrop(DockDropKind.Remove, Pinned: true, home);
		}
		if (x < Boundary(layout, apps, divider))
		{
			int index = PinnedGap(layout, apps, dragged, x);
			if (!me.Pinned)
			{
				return new DockDrop(DockDropKind.Pin, Pinned: true, index);
			}
			return new DockDrop((index == home) ? DockDropKind.Stay : DockDropKind.Move, Pinned: true, index);
		}
		if (!me.Pinned)
		{
			// The running apps keep Windows' order, so one dragged among them goes back where it was.
			return new DockDrop(DockDropKind.Stay, Pinned: false, home);
		}
		return me.Running ? new DockDrop(DockDropKind.Unpin, Pinned: false, RunningPlace(apps, dragged)) : new DockDrop(DockDropKind.Remove, Pinned: true, home);
	}

	// Where the pinned side ends: the divider's middle; with no divider, the edge between the two sides, or past the
	// last app when nothing runs unpinned, or before the first one when nothing is pinned.
	public static float Boundary(TaskbarArrangement layout, IReadOnlyList<DockEntry> apps, int divider)
	{
		if (divider >= 0 && divider < layout.Slots.Count)
		{
			PlacedSlot d = layout.Slots[divider];
			return d.X + d.Slot.Width / 2f;
		}
		int lastPinned = -1;
		int firstRunning = -1;
		for (int i = 0; i < apps.Count; i++)
		{
			if (apps[i].Pinned)
			{
				lastPinned = i;
			}
			else if (firstRunning < 0)
			{
				firstRunning = i;
			}
		}
		if (apps.Count == 0)
		{
			return float.MaxValue;
		}
		if (lastPinned >= 0 && firstRunning >= 0)
		{
			PlacedSlot a = layout.Slots[apps[lastPinned].Slot];
			PlacedSlot b = layout.Slots[apps[firstRunning].Slot];
			return (a.X + a.Slot.Width + b.X) / 2f;
		}
		if (firstRunning < 0)
		{
			// Only pins: the running side starts past the divider that closes the apps, or just past the last app.
			int last = apps[^1].Slot;
			for (int i = last + 1; i < layout.Slots.Count; i++)
			{
				if (layout.Slots[i].Slot.Kind == TaskbarSlotKind.Divider)
				{
					return layout.Slots[i].X + layout.Slots[i].Slot.Width / 2f;
				}
				if (layout.Slots[i].Slot.Kind != TaskbarSlotKind.Gap)
				{
					break;
				}
			}
			PlacedSlot l = layout.Slots[last];
			return l.X + l.Slot.Width + TaskbarLayout.Gap / 2f;
		}
		PlacedSlot f = layout.Slots[apps[0].Slot];
		return f.X - TaskbarLayout.Gap / 2f;
	}

	// The gap among the other pinned apps nearest the pointer.
	private static int PinnedGap(TaskbarArrangement layout, IReadOnlyList<DockEntry> apps, int dragged, float x)
	{
		int others = 0;
		for (int i = 0; i < apps.Count; i++)
		{
			if (i != dragged && apps[i].Pinned)
			{
				others++;
			}
		}
		float start = layout.Slots[apps[0].Slot].X;
		float w = layout.Slots[apps[dragged].Slot].Slot.Width;
		float step = w + TaskbarLayout.Gap;
		int index = (int)MathF.Round((x - start - w / 2f) / step);
		return Math.Clamp(index, 0, others);
	}

	// The app's place among the others on its own side.
	private static int PlaceOnSide(IReadOnlyList<DockEntry> apps, int dragged)
	{
		int place = 0;
		for (int i = 0; i < dragged; i++)
		{
			if (apps[i].Pinned == apps[dragged].Pinned)
			{
				place++;
			}
		}
		return place;
	}

	// Where a pinned app lands among the running ones once it is unpinned: by its first window, as Windows orders them.
	private static int RunningPlace(IReadOnlyList<DockEntry> apps, int dragged)
	{
		int place = 0;
		for (int i = 0; i < apps.Count; i++)
		{
			if (i != dragged && !apps[i].Pinned && apps[i].Order < apps[dragged].Order)
			{
				place++;
			}
		}
		return place;
	}

	// Where every app and the divider sit while the dragged one is held over its drop: the others close up and open a
	// gap where it lands. The dragged app's own slot maps to the gap. Slots after the apps do not move.
	public static Dictionary<int, float> Positions(TaskbarArrangement layout, IReadOnlyList<DockEntry> apps, int divider, int dragged, DockDrop drop)
	{
		Dictionary<int, float> at = new Dictionary<int, float>(apps.Count + 1);
		if (apps.Count == 0)
		{
			return at;
		}
		float start = layout.Slots[apps[0].Slot].X;
		float step = layout.Slots[apps[dragged].Slot].Slot.Width + TaskbarLayout.Gap;
		List<int> pinned = new List<int>();
		List<int> running = new List<int>();
		for (int i = 0; i < apps.Count; i++)
		{
			if (i != dragged)
			{
				(apps[i].Pinned ? pinned : running).Add(apps[i].Slot);
			}
		}
		float x = start;
		Place(pinned, drop.Pinned);
		if (divider >= 0 && divider < layout.Slots.Count)
		{
			at[divider] = x;
			x += layout.Slots[divider].Slot.Width + TaskbarLayout.Gap;
		}
		Place(running, !drop.Pinned);
		return at;
		void Place(List<int> side, bool gapHere)
		{
			int gap = gapHere ? Math.Clamp(drop.Index, 0, side.Count) : -1;
			for (int k = 0; k <= side.Count; k++)
			{
				if (k == gap)
				{
					at[apps[dragged].Slot] = x;
					x += step;
				}
				if (k < side.Count)
				{
					at[side[k]] = x;
					x += step;
				}
			}
		}
	}

	// The pinned apps' order after the drop, by key.
	public static IReadOnlyList<string> PinnedOrder(IReadOnlyList<string> pinned, string key, DockDrop drop)
	{
		List<string> rest = pinned.Where((string k) => !string.Equals(k, key, StringComparison.OrdinalIgnoreCase)).ToList();
		switch (drop.Kind)
		{
		case DockDropKind.Move:
		case DockDropKind.Pin:
			rest.Insert(Math.Clamp(drop.Index, 0, rest.Count), key);
			return rest;
		case DockDropKind.Unpin:
		case DockDropKind.Remove:
			return rest;
		default:
			return pinned;
		}
	}

	// A tray icon dropped on the "•••" or past it goes behind it; dropped before it, it sits on the bar.
	public static bool TrayDropShows(TaskbarArrangement layout, int more, float x)
	{
		if (more < 0 || more >= layout.Slots.Count)
		{
			return true;
		}
		return x < layout.Slots[more].X;
	}
}

// Which tray icons sit on the bar once the user has arranged them: until then Windows' own choice is followed; from
// the first drag on, exactly the icons the user keeps there, so hiding one never brings another out.
public static class TrayChoice
{
	public static IReadOnlyList<string> Choose(IReadOnlyList<string> onBarNow, string key, bool show)
	{
		List<string> list = new List<string>(onBarNow.Count + 1);
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string k in onBarNow)
		{
			if (k.Length > 0 && (show || !string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) && seen.Add(k))
			{
				list.Add(k);
			}
		}
		if (show && key.Length > 0 && seen.Add(key))
		{
			list.Add(key);
		}
		return list;
	}

	public static bool Shown(IReadOnlyList<string> chosen, string key)
	{
		if (key.Length > 0)
		{
			return chosen.Contains(key, StringComparer.OrdinalIgnoreCase);
		}
		return false;
	}
}
