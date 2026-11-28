using System;
using System.Collections.Generic;
using Moku.Core.Motion;

namespace Moku.Core.Taskbar;

// Where the tray, the quick settings and the clock live while Moku's taskbar is on (Settings.TrayPlacement): on the
// bottom bar, or in a small capsule at the top-right corner of the main screen, as macOS keeps its menu extras.
public static class TrayPlacements
{
	public const string BarKey = "bar";

	public const string TopKey = "top";

	public static bool IsTop(string? key)
	{
		return string.Equals(key?.Trim(), TopKey, StringComparison.OrdinalIgnoreCase);
	}

	public static string KeyOf(bool top)
	{
		return top ? TopKey : BarKey;
	}
}

// Which way the flyout opens from its button: up from one on the bottom bar, down from one in the top capsule.
public enum FlyoutSide
{
	Above,
	Below
}

public enum FlyoutPart
{
	None,
	Icon,
	Quick,
	Clock
}

// What is under the pointer in the flyout: a tray icon's cell (by its place in the grid), the quick settings or the clock.
public readonly record struct FlyoutHit(FlyoutPart Part, int Index)
{
	public static readonly FlyoutHit None = new FlyoutHit(FlyoutPart.None, -1);
}

// The tray overflow flyout: Windows 11's, drawn the macOS way. The hidden tray icons sit in a tidy grid (4 or 5 to a
// row, 32-dip cells, 8-dip padding); where the "•••" also held the quick settings and the clock, a hairline follows and
// a row with the quick settings capsule on the left and the clock on the right. Positions are in dip from the panel's
// top-left corner.
public sealed record TrayFlyoutLayout(float Width, float Height, int Columns, int Rows, IReadOnlyList<StageRect> Cells, float HairlineY, StageRect Quick, StageRect Clock)
{
	public const float Cell = 32f;

	public const float IconSize = 16f;

	public const float Padding = 8f;

	public const float Radius = 12f;

	public const float StatusHeight = 40f;

	public const float SectionGap = 6f;

	public const float StatusGap = 12f;

	// Between the button and the panel, and between the panel and the screen's edges.
	public const float AnchorGap = 8f;

	public const float ScreenMargin = 8f;

	public bool HasStatus => Quick.Right > Quick.Left;

	public static TrayFlyoutLayout Build(int icons, bool status, float quickWidth = 0f, float clockWidth = 0f)
	{
		icons = Math.Max(0, icons);
		int columns = ColumnsFor(icons);
		int rows = (columns == 0) ? 0 : ((icons + columns - 1) / columns);
		float gridWidth = (float)columns * Cell;
		float statusWidth = status ? (MathF.Max(0f, quickWidth) + StatusGap + MathF.Max(0f, clockWidth)) : 0f;
		float width = Padding * 2f + MathF.Max(MathF.Max(gridWidth, statusWidth), Cell);
		// A grid narrower than the status row below it sits in the middle.
		float gridLeft = (width - gridWidth) / 2f;
		float y = Padding;
		List<StageRect> cells = new List<StageRect>(icons);
		for (int i = 0; i < icons; i++)
		{
			int row = i / columns;
			int column = i % columns;
			float left = gridLeft + (float)column * Cell;
			float top = y + (float)row * Cell;
			cells.Add(new StageRect(left, top, left + Cell, top + Cell));
		}
		y += (float)rows * Cell;
		float hairline = -1f;
		StageRect quick = default(StageRect);
		StageRect clock = default(StageRect);
		if (status)
		{
			if (rows > 0)
			{
				y += SectionGap;
				hairline = y;
				y += 1f + SectionGap;
			}
			quick = new StageRect(Padding, y, Padding + MathF.Max(0f, quickWidth), y + StatusHeight);
			clock = new StageRect(width - Padding - MathF.Max(0f, clockWidth), y, width - Padding, y + StatusHeight);
			y += StatusHeight;
		}
		if (rows == 0 && !status)
		{
			y += Cell;
		}
		y += Padding;
		return new TrayFlyoutLayout(width, y, columns, rows, cells, hairline, quick, clock);
	}

	// Four or five to a row: as few rows as can be, then as few empty cells in the last row. Up to five sit in one row.
	public static int ColumnsFor(int icons)
	{
		if (icons <= 5)
		{
			return Math.Max(0, icons);
		}
		int four = (icons + 3) / 4;
		int five = (icons + 4) / 5;
		if (four != five)
		{
			return (five < four) ? 5 : 4;
		}
		return (four * 4 - icons <= five * 5 - icons) ? 4 : 5;
	}

	public FlyoutHit Hit(float x, float y)
	{
		for (int i = 0; i < Cells.Count; i++)
		{
			StageRect c = Cells[i];
			if (x >= c.Left && x < c.Right && y >= c.Top && y < c.Bottom)
			{
				return new FlyoutHit(FlyoutPart.Icon, i);
			}
		}
		if (HasStatus)
		{
			if (Quick.Contains(x, y))
			{
				return new FlyoutHit(FlyoutPart.Quick, -1);
			}
			if (Clock.Contains(x, y))
			{
				return new FlyoutHit(FlyoutPart.Clock, -1);
			}
		}
		return FlyoutHit.None;
	}

	// Where the panel goes: centred on its button, a small gap above it (below it, for the capsule), kept a margin inside
	// the screen. Any unit will do as long as every argument uses it.
	public static StageRect Place(StageRect anchor, float width, float height, StageRect screen, FlyoutSide side, float gap, float margin)
	{
		float left = (anchor.Left + anchor.Right) / 2f - width / 2f;
		left = Math.Clamp(left, screen.Left + margin, MathF.Max(screen.Left + margin, screen.Right - margin - width));
		float top = (side == FlyoutSide.Above) ? (anchor.Top - gap - height) : (anchor.Bottom + gap);
		top = Math.Clamp(top, screen.Top + margin, MathF.Max(screen.Top + margin, screen.Bottom - margin - height));
		return new StageRect(left, top, left + width, top + height);
	}
}

// The flyout's open and close: a short scale-and-fade from its button, eased out; with Reduce Motion only the fade.
public static class FlyoutMotion
{
	public const float OpenMs = 160f;

	public const float CloseMs = 120f;

	public const float StartScale = 0.92f;

	public static float Ease(float t)
	{
		float u = 1f - Math.Clamp(t, 0f, 1f);
		return 1f - u * u * u;
	}

	// How far open the flyout is, ms after it was asked to open.
	public static float Opening(float ms)
	{
		return Ease(ms / OpenMs);
	}

	// How far open it is, ms after it was asked to close from where it then was.
	public static float Closing(float from, float ms)
	{
		return Math.Clamp(from, 0f, 1f) * (1f - Ease(ms / CloseMs));
	}

	public static (float Scale, float Alpha) At(float progress, bool reduceMotion)
	{
		float p = Math.Clamp(progress, 0f, 1f);
		return (Scale: reduceMotion ? 1f : (StartScale + (1f - StartScale) * p), Alpha: p);
	}
}

// The optional top-right status capsule (TrayPlacements.TopKey): the tray icons kept out, the chevron to the hidden ones,
// the quick settings and the clock with the date, in a pill as tall as the island's resting pill and level with it.
public static class StatusCapsuleLayout
{
	public const float Margin = 12f;

	public const float Padding = 6f;

	public const float TraySlot = 26f;

	public const float MoreSlot = 22f;

	public const float GroupGap = 4f;

	public static TaskbarArrangement Arrange(IReadOnlyList<int> shown, bool more, float quickWidth, float clockWidth)
	{
		List<TaskbarSlot> slots = new List<TaskbarSlot>(shown.Count + 4);
		foreach (int i in shown)
		{
			slots.Add(new TaskbarSlot(TaskbarSlotKind.Tray, TraySlot, i));
		}
		if (more)
		{
			slots.Add(new TaskbarSlot(TaskbarSlotKind.TrayMore, MoreSlot));
		}
		if (slots.Count > 0)
		{
			slots.Add(new TaskbarSlot(TaskbarSlotKind.Gap, GroupGap));
		}
		slots.Add(new TaskbarSlot(TaskbarSlotKind.Quick, quickWidth));
		slots.Add(new TaskbarSlot(TaskbarSlotKind.Clock, clockWidth));
		return TaskbarLayout.Arrange(slots, Padding);
	}

	// The pill's band, in dip from the screen's top: level with the island when it rests at the top (its gap, its resting
	// height). An island on a side edge, or the notch, which hangs from the edge itself, leaves it at the default gap.
	public static (float Top, float Height) Band(bool islandAtTop, bool notch, float islandGap, float pillHeight, float defaultGap)
	{
		float top = (islandAtTop && !notch) ? islandGap : defaultGap;
		return (Top: MathF.Max(0f, top), Height: MathF.Max(1f, pillHeight));
	}

	// Where the pill sits: its right edge a margin in from the screen's, or a margin left of the island when the island
	// itself rests in the top-right corner (islandLeft below screenRight).
	public static StageRect Place(float screenRight, float top, float width, float height, float margin, float islandLeft = float.MaxValue)
	{
		float right = screenRight - margin;
		if (islandLeft < screenRight)
		{
			right = MathF.Min(right, islandLeft - margin);
		}
		return new StageRect(right - width, top, right, top + height);
	}
}

// How long the capsule stays after the island that showed it goes slim again (or hides until hover). It never reveals
// itself from its own corner, where a maximized window keeps its caption buttons: it shows with the island, when the
// island is hovered, and then stays only while the pointer heads from the island towards it along the top band
// (moving right, between the island's right edge and the capsule, no lower than a little under the capsule), or is
// over it, or its flyout is open; 400 ms after all of these end it goes. Positions in px, times in seconds.
public sealed class CapsuleReveal
{
	public const double LeaveSeconds = 0.4;

	// How far under the capsule the top band reaches, in dip.
	public const float BandBelowDip = 12f;

	private double _leftAt = -1.0;

	private float _lastX = float.NaN;

	public bool Shown { get; private set; }

	// islandShows: the island shows its pill (the base rule). holds: the island is slim or hidden until hover, so a
	// capsule already shown may stay while the user heads to it (not when the island's window is hidden or the strip
	// shows). (x, y): the pointer. islandRight: the island's right edge. capsule: the capsule's box. band: BandBelowDip in px.
	public bool Update(double now, bool islandShows, bool holds, float x, float y, float islandRight, StageRect capsule, float band, bool flyoutOpen)
	{
		bool heading = !float.IsNaN(_lastX) && Heading(x, y, _lastX, islandRight, capsule, band);
		_lastX = x;
		if (islandShows)
		{
			Shown = true;
			_leftAt = -1.0;
			return true;
		}
		if (!holds || !Shown)
		{
			Reset();
			return false;
		}
		bool over = x >= capsule.Left && x < capsule.Right && y >= capsule.Top && y < capsule.Bottom;
		if (heading || over || flyoutOpen)
		{
			_leftAt = -1.0;
			return true;
		}
		if (_leftAt < 0.0)
		{
			_leftAt = now;
		}
		if (now - _leftAt >= LeaveSeconds)
		{
			Reset();
			return false;
		}
		return true;
	}

	// Heading to the capsule: inside the top band, between the island's right edge and the capsule's, and moving right.
	public static bool Heading(float x, float y, float lastX, float islandRight, StageRect capsule, float band)
	{
		if (y <= capsule.Bottom + band && x >= islandRight && x <= capsule.Right)
		{
			return x > lastX;
		}
		return false;
	}

	public void Reset()
	{
		Shown = false;
		_leftAt = -1.0;
	}
}

// The short date beside the clock: the culture's month-and-day pattern with the month shortened ("22 нояб.", "Nov 22",
// "22. Nov.", "11月22日").
public static class ClockDate
{
	public static string ShortPattern(string? monthDay)
	{
		if (string.IsNullOrWhiteSpace(monthDay))
		{
			return "d MMM";
		}
		if (!monthDay.Contains("MMMM", StringComparison.Ordinal))
		{
			return monthDay;
		}
		return monthDay.Replace("MMMM", "MMM", StringComparison.Ordinal);
	}
}

// How tray icons rest on the bar, in the flyout and in the capsule: partly desaturated and a little faded, so they stay
// calm beside the apps while a red unread badge or a yellow warning still reads. The icon under the pointer, or pressed,
// gets its full colour back.
public static class TrayLook
{
	public const float RestingSaturation = 0.45f;

	public const float RestingAlpha = 0.85f;

	public const float LumaRed = 0.2126f;

	public const float LumaGreen = 0.7152f;

	public const float LumaBlue = 0.0722f;

	// A 4x5 colour matrix (row-major, as Skia takes it) that scales saturation about the Rec. 709 luma, and alpha.
	public static float[] SaturationMatrix(float saturation = RestingSaturation, float alpha = RestingAlpha)
	{
		float s = Math.Clamp(saturation, 0f, 1f);
		float k = 1f - s;
		float r = LumaRed * k;
		float g = LumaGreen * k;
		float b = LumaBlue * k;
		return new float[20]
		{
			r + s, g, b, 0f, 0f,
			r, g + s, b, 0f, 0f,
			r, g, b + s, 0f, 0f,
			0f, 0f, 0f, Math.Clamp(alpha, 0f, 1f), 0f
		};
	}
}
