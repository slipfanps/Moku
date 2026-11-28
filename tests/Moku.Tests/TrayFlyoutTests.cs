using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Moku.Core.Motion;
using Moku.Core.Taskbar;
using Moku.Scene;
using Moku.Services;
using Moku.Taskbar;
using SkiaSharp;
using Xunit;

namespace Moku.Tests;

// The tray flyout (hidden icons in a grid above the chevron) and the optional top-right status capsule: their layout,
// placement and motion, the bar without its tray, and shots of both into %TEMP%\moku-design for review.
public class TrayFlyoutTests
{
	private static readonly string DesignDir = Path.Combine(Path.GetTempPath(), "moku-design");

	[Theory]
	[InlineData(0, 0)]
	[InlineData(1, 1)]
	[InlineData(3, 3)]
	[InlineData(5, 5)]
	[InlineData(6, 4)]
	[InlineData(7, 4)]
	[InlineData(8, 4)]
	[InlineData(9, 5)]
	[InlineData(10, 5)]
	[InlineData(11, 4)]
	[InlineData(12, 4)]
	[InlineData(13, 5)]
	[InlineData(16, 4)]
	public void GridKeepsFourOrFiveToARow(int icons, int columns)
	{
		Assert.Equal(columns, TrayFlyoutLayout.ColumnsFor(icons));
	}

	[Fact]
	public void GridCellsArePaddedThirtyTwoDipSquares()
	{
		TrayFlyoutLayout one = TrayFlyoutLayout.Build(1, status: false);
		Assert.Equal(48f, one.Width);
		Assert.Equal(48f, one.Height);
		Assert.Equal(new StageRect(8f, 8f, 40f, 40f), one.Cells[0]);
		Assert.False(one.HasStatus);
		Assert.True(one.HairlineY < 0f);

		TrayFlyoutLayout seven = TrayFlyoutLayout.Build(7, status: false);
		Assert.Equal(4, seven.Columns);
		Assert.Equal(2, seven.Rows);
		Assert.Equal(8f + 4 * 32f + 8f, seven.Width);
		Assert.Equal(8f + 2 * 32f + 8f, seven.Height);
		// The fifth icon starts the second row.
		Assert.Equal(new StageRect(8f, 40f, 40f, 72f), seven.Cells[4]);
		Assert.Equal(new FlyoutHit(FlyoutPart.Icon, 5), seven.Hit(50f, 50f));
		Assert.Equal(FlyoutHit.None, seven.Hit(120f, 50f));
		Assert.Equal(FlyoutHit.None, seven.Hit(4f, 4f));

		TrayFlyoutLayout ten = TrayFlyoutLayout.Build(10, status: false);
		Assert.Equal(8f + 5 * 32f + 8f, ten.Width);
		Assert.Equal(2, ten.Rows);
	}

	[Fact]
	public void StatusRowSitsUnderAHairline()
	{
		TrayFlyoutLayout layout = TrayFlyoutLayout.Build(3, status: true, quickWidth: 88f, clockWidth: 70f);
		Assert.True(layout.HasStatus);
		float width = 8f + 88f + TrayFlyoutLayout.StatusGap + 70f + 8f;
		Assert.Equal(width, layout.Width);
		// The narrower grid is centred over the row.
		Assert.Equal((width - 3 * 32f) / 2f, layout.Cells[0].Left);
		Assert.Equal(8f + 32f + TrayFlyoutLayout.SectionGap, layout.HairlineY);
		Assert.Equal(layout.HairlineY + 1f + TrayFlyoutLayout.SectionGap, layout.Quick.Top);
		Assert.Equal(8f, layout.Quick.Left);
		Assert.Equal(width - 8f, layout.Clock.Right);
		Assert.Equal(layout.Quick.Bottom + 8f, layout.Height);
		Assert.Equal(FlyoutPart.Quick, layout.Hit(20f, layout.Quick.Top + 10f).Part);
		Assert.Equal(FlyoutPart.Clock, layout.Hit(width - 20f, layout.Clock.Top + 10f).Part);

		// No tray icons at all: just the row, no hairline.
		TrayFlyoutLayout bare = TrayFlyoutLayout.Build(0, status: true, quickWidth: 88f, clockWidth: 70f);
		Assert.Empty(bare.Cells);
		Assert.True(bare.HairlineY < 0f);
		Assert.Equal(8f, bare.Quick.Top);
	}

	[Fact]
	public void FlyoutHangsJustAboveItsButtonInsideTheScreen()
	{
		StageRect screen = new StageRect(0f, 0f, 2560f, 1440f);
		StageRect chevron = new StageRect(2000f, 1371f, 2039f, 1440f);
		StageRect panel = TrayFlyoutLayout.Place(chevron, 264f, 120f, screen, FlyoutSide.Above, 12f, 12f);
		Assert.Equal(2019.5f - 132f, panel.Left);
		Assert.Equal(1371f - 12f, panel.Bottom);
		Assert.Equal(120f, panel.Bottom - panel.Top);

		// By the screen's right edge it is pushed back in, keeping the margin.
		StageRect corner = new StageRect(2520f, 1371f, 2550f, 1440f);
		Assert.Equal(2560f - 12f, TrayFlyoutLayout.Place(corner, 264f, 120f, screen, FlyoutSide.Above, 12f, 12f).Right);

		// From the top capsule it opens downward.
		StageRect capsuleChevron = new StageRect(2200f, 9f, 2233f, 57f);
		StageRect below = TrayFlyoutLayout.Place(capsuleChevron, 200f, 80f, screen, FlyoutSide.Below, 12f, 12f);
		Assert.Equal(57f + 12f, below.Top);
	}

	[Fact]
	public void FlyoutScalesAndFadesInQuicklyAndEasesOut()
	{
		Assert.Equal(0f, FlyoutMotion.Opening(0f));
		Assert.Equal(1f, FlyoutMotion.Opening(FlyoutMotion.OpenMs));
		Assert.Equal(1f, FlyoutMotion.Opening(1000f));
		// Ease-out: well past half way at half the time.
		Assert.True(FlyoutMotion.Opening(FlyoutMotion.OpenMs / 2f) > 0.8f);
		Assert.Equal(0.5f, FlyoutMotion.Closing(0.5f, 0f));
		Assert.Equal(0f, FlyoutMotion.Closing(1f, FlyoutMotion.CloseMs));
		var (scale, alpha) = FlyoutMotion.At(0f, reduceMotion: false);
		Assert.Equal(FlyoutMotion.StartScale, scale);
		Assert.Equal(0f, alpha);
		Assert.Equal((1f, 1f), FlyoutMotion.At(1f, reduceMotion: false));
		// Reduce Motion: the fade alone.
		Assert.Equal((1f, 0.25f), FlyoutMotion.At(0.25f, reduceMotion: true));
	}

	[Fact]
	public void CapsuleHoldsTrayChevronQuickSettingsAndClock()
	{
		TaskbarArrangement layout = StatusCapsuleLayout.Arrange(new[] { 0, 2 }, more: true, quickWidth: 72f, clockWidth: 110f);
		Assert.Equal(new[] { TaskbarSlotKind.Tray, TaskbarSlotKind.Tray, TaskbarSlotKind.TrayMore, TaskbarSlotKind.Gap, TaskbarSlotKind.Quick, TaskbarSlotKind.Clock }, layout.Slots.Select((PlacedSlot s) => s.Slot.Kind));
		Assert.Equal(2, layout.Slots[1].Slot.Index);
		Assert.Equal(StatusCapsuleLayout.Padding, layout.Slots[0].X);
		float expected = StatusCapsuleLayout.Padding * 2f + StatusCapsuleLayout.TraySlot * 2f + StatusCapsuleLayout.MoreSlot + StatusCapsuleLayout.GroupGap + 72f + 110f + 5 * TaskbarLayout.Gap;
		Assert.Equal(expected, layout.Width);
		// The chevron is what a dragged icon crosses to go behind it.
		Assert.False(DockDrag.TrayDropShows(layout, 2, layout.Slots[2].X + 4f));
		Assert.True(DockDrag.TrayDropShows(layout, 2, layout.Slots[1].X + 4f));

		// Nothing in the tray: just the quick settings and the clock.
		TaskbarArrangement bare = StatusCapsuleLayout.Arrange(Array.Empty<int>(), more: false, 72f, 110f);
		Assert.Equal(new[] { TaskbarSlotKind.Quick, TaskbarSlotKind.Clock }, bare.Slots.Select((PlacedSlot s) => s.Slot.Kind));
	}

	[Fact]
	public void CapsuleIsLevelWithTheIslandAndKeepsItsMargin()
	{
		// At the top: the island's own gap and resting height.
		Assert.Equal((10f, 32f), StatusCapsuleLayout.Band(islandAtTop: true, notch: false, islandGap: 10f, pillHeight: 32f, defaultGap: 6f));
		// On a side edge, or as a notch hanging from the edge: the default gap.
		Assert.Equal((6f, 32f), StatusCapsuleLayout.Band(islandAtTop: false, notch: false, islandGap: 10f, pillHeight: 32f, defaultGap: 6f));
		Assert.Equal((6f, 32f), StatusCapsuleLayout.Band(islandAtTop: true, notch: true, islandGap: 0f, pillHeight: 32f, defaultGap: 6f));

		StageRect at = StatusCapsuleLayout.Place(2560f, 9f, 300f, 48f, 18f);
		Assert.Equal(2560f - 18f, at.Right);
		Assert.Equal(2560f - 18f - 300f, at.Left);
		Assert.Equal(9f, at.Top);
		Assert.Equal(57f, at.Bottom);
		// An island resting in the top-right corner: the capsule sits left of it.
		Assert.Equal(2100f - 18f, StatusCapsuleLayout.Place(2560f, 9f, 300f, 48f, 18f, islandLeft: 2100f).Right);
	}

	[Fact]
	public void CapsuleComesAndGoesWithTheIsland()
	{
		// Shown while the island shows its pill: resting, compact, a HUD, the card open.
		Assert.True(StatusCapsule.ShowsWithIsland(IslandMode.Idle, windowHidden: false));
		Assert.True(StatusCapsule.ShowsWithIsland(IslandMode.Compact, windowHidden: false));
		Assert.True(StatusCapsule.ShowsWithIsland(IslandMode.Hud, windowHidden: false));
		Assert.True(StatusCapsule.ShowsWithIsland(IslandMode.Expanded, windowHidden: false));
		// Slim under a maximized window, hidden until hover, the game strip: the capsule hides too.
		Assert.False(StatusCapsule.ShowsWithIsland(IslandMode.Slim, windowHidden: false));
		Assert.False(StatusCapsule.ShowsWithIsland(IslandMode.Hidden, windowHidden: false));
		Assert.False(StatusCapsule.ShowsWithIsland(IslandMode.Overlay, windowHidden: false));
		// The island's window hidden (a fullscreen app, hidden by the user): hidden, whatever the mode.
		Assert.False(StatusCapsule.ShowsWithIsland(IslandMode.Idle, windowHidden: true));
	}

	[Fact]
	public void CapsuleStaysOnlyWhileHeadedForFromTheIsland()
	{
		// It may stay after an island hover only where the island itself is slim or hidden until hover.
		Assert.True(StatusCapsule.HoldsAfterIslandHover(IslandMode.Slim, windowHidden: false));
		Assert.True(StatusCapsule.HoldsAfterIslandHover(IslandMode.Hidden, windowHidden: false));
		Assert.False(StatusCapsule.HoldsAfterIslandHover(IslandMode.Overlay, windowHidden: false));
		Assert.False(StatusCapsule.HoldsAfterIslandHover(IslandMode.Slim, windowHidden: true));

		// Island resting at 1174..1386, capsule at 2302..2546 x 7..45 px, the band 14 px under it.
		StageRect capsule = new StageRect(2302f, 7f, 2546f, 45f);
		const float islandRight = 1386f;
		const float band = 14f;

		// Its own corner never reveals it: with the island slim, resting on the capsule's spot or the top strip does nothing.
		var corner = new CapsuleReveal();
		Assert.False(corner.Update(0.0, islandShows: false, holds: true, 2530f, 15f, islandRight, capsule, band, flyoutOpen: false));
		Assert.False(corner.Update(1.0, islandShows: false, holds: true, 2530f, 2f, islandRight, capsule, band, flyoutOpen: false));

		// Shown with the island as it is hovered; then held while the pointer heads right along the band to the capsule.
		var reveal = new CapsuleReveal();
		Assert.True(reveal.Update(0.00, islandShows: true, holds: false, 1300f, 10f, islandRight, capsule, band, false));
		Assert.True(reveal.Update(0.05, islandShows: false, holds: true, 1500f, 20f, islandRight, capsule, band, false));
		Assert.True(reveal.Update(0.10, islandShows: false, holds: true, 1900f, 30f, islandRight, capsule, band, false));
		Assert.True(reveal.Update(0.15, islandShows: false, holds: true, 2350f, 25f, islandRight, capsule, band, false));
		// Over the capsule it stays however long, and while its flyout is open.
		Assert.True(reveal.Update(3.00, islandShows: false, holds: true, 2350f, 25f, islandRight, capsule, band, false));
		Assert.True(reveal.Update(5.00, islandShows: false, holds: true, 2000f, 400f, islandRight, capsule, band, flyoutOpen: true));
		// 400 ms after all of these end, it goes.
		Assert.True(reveal.Update(6.00, islandShows: false, holds: true, 2000f, 400f, islandRight, capsule, band, false));
		Assert.True(reveal.Update(6.39, islandShows: false, holds: true, 2000f, 400f, islandRight, capsule, band, false));
		Assert.False(reveal.Update(6.41, islandShows: false, holds: true, 2000f, 400f, islandRight, capsule, band, false));
		// Gone, it does not come back from the corner.
		Assert.False(reveal.Update(7.00, islandShows: false, holds: true, 2400f, 20f, islandRight, capsule, band, false));

		// Leaving the island any other way lets it go: downwards out of the band, or back to the left.
		var down = new CapsuleReveal();
		down.Update(0.0, true, false, 1300f, 10f, islandRight, capsule, band, false);
		down.Update(0.05, false, true, 1450f, 120f, islandRight, capsule, band, false);
		Assert.False(down.Update(0.50, false, true, 1500f, 200f, islandRight, capsule, band, false));
		var left = new CapsuleReveal();
		left.Update(0.0, true, false, 1500f, 10f, islandRight, capsule, band, false);
		left.Update(0.05, false, true, 1450f, 10f, islandRight, capsule, band, false);
		Assert.False(left.Update(0.50, false, true, 1400f, 10f, islandRight, capsule, band, false));
		// A pause of under 400 ms on the way is fine; parked in the band it goes.
		var pause = new CapsuleReveal();
		pause.Update(0.0, true, false, 1300f, 10f, islandRight, capsule, band, false);
		pause.Update(0.05, false, true, 1600f, 10f, islandRight, capsule, band, false);
		Assert.True(pause.Update(0.35, false, true, 1600f, 10f, islandRight, capsule, band, false));
		Assert.True(pause.Update(0.40, false, true, 1700f, 10f, islandRight, capsule, band, false));
		Assert.True(pause.Update(0.45, false, true, 1700f, 10f, islandRight, capsule, band, false));
		Assert.False(pause.Update(0.86, false, true, 1700f, 10f, islandRight, capsule, band, false));
		// A hidden island window (fullscreen) or the game strip: hidden at once.
		var gone = new CapsuleReveal();
		gone.Update(0.0, true, false, 1300f, 10f, islandRight, capsule, band, false);
		Assert.False(gone.Update(0.05, false, false, 1500f, 10f, islandRight, capsule, band, false));

		Assert.True(CapsuleReveal.Heading(2000f, 50f, 1990f, islandRight, capsule, band));
		Assert.False(CapsuleReveal.Heading(2000f, 60f, 1990f, islandRight, capsule, band));
		Assert.False(CapsuleReveal.Heading(1300f, 10f, 1290f, islandRight, capsule, band));
	}
	// WCAG 2.2 on the bar: its text and marks against its surface at its least legible (see-through looks over a white
	// desktop with their legible tint). The measured table goes to %TEMP%\moku-design\taskbar_contrast.csv.
	[Fact]
	public void BarTextAndMarksStayLegibleOverAWhiteDesktop()
	{
		var rows = new List<string> { "look,accent,style,item,ratio,needs" };
		foreach (string look in new[] { "black", "graphite", "glass", "acrylic", "candyglass", "rose", "pureblack" })
		{
			foreach (string accent in new[] { "white", "blue", "purple", "pink", "orange", "green", "teal", "blush", "lilac", "peach", "sakura" })
			{
				Theme theme = Theme.Resolve(look, accent);
				foreach (BarStyle style in new[] { BarStyle.Grouped, BarStyle.Dock, BarStyle.MacOS })
				{
					foreach (var (item, ratio, need) in TaskbarRenderer.Contrasts(theme, style))
					{
						rows.Add(FormattableString.Invariant($"{look},{accent},{BarStyles.KeyOf(style)},{item},{ratio:0.00},{need:0.0}"));
						Assert.True(ratio >= need, FormattableString.Invariant($"{look}/{accent}/{style}: {item} {ratio:0.00} < {need}"));
					}
				}
			}
		}
		// A see-through look over white is darkened to its legible tint; an accent that would not read falls back to ink.
		Theme glass = Theme.Resolve("glass", "white");
		Assert.True(TaskbarRenderer.LegibleFlat(glass).Alpha > glass.Pill.Alpha);
		Assert.Equal(glass.Pill, TaskbarRenderer.LegibleFlat(glass).WithAlpha(glass.Pill.Alpha));
		Assert.Equal(Theme.Resolve("black", "white").Pill, TaskbarRenderer.LegibleFlat(Theme.Resolve("black", "white")));
		Directory.CreateDirectory(DesignDir);
		File.WriteAllLines(Path.Combine(DesignDir, "taskbar_contrast.csv"), rows);
	}

	[Fact]
	public void RestingTrayIconsKeepTheirWarningColours()
	{
		float[] m = TrayLook.SaturationMatrix();
		// Greys stay grey: every colour row sums to one.
		for (int row = 0; row < 3; row++)
		{
			Assert.Equal(1f, m[row * 5] + m[row * 5 + 1] + m[row * 5 + 2], 4);
		}
		Assert.Equal(0.85f, m[18]);
		// A pure red badge keeps red well ahead of green and blue (full greyscale would make them equal).
		float r = m[0], g = m[5], b = m[10];
		Assert.True(r - g > 0.4f);
		Assert.Equal(0.2126f * 0.55f + 0.45f, r, 4);
		Assert.Equal(g, b, 4);
		// Yellow (red + green) stays clearly warmer than its blue.
		float yr = m[0] + m[1], yb = m[10] + m[11];
		Assert.True(yr - yb > 0.4f);
		// Saturation 0 is the old full greyscale.
		float[] grey = TrayLook.SaturationMatrix(0f, 1f);
		Assert.Equal(new[] { 0.2126f, 0.7152f, 0.0722f }, new[] { grey[5], grey[6], grey[7] });
	}

	[Theory]
	[InlineData("d MMMM", "d MMM")]
	[InlineData("MMMM d", "MMM d")]
	[InlineData("d. MMMM", "d. MMM")]
	[InlineData("M月d日", "M月d日")]
	[InlineData("", "d MMM")]
	[InlineData(null, "d MMM")]
	public void ClockDateShortensTheMonth(string? pattern, string expected)
	{
		Assert.Equal(expected, ClockDate.ShortPattern(pattern));
	}

	[Fact]
	public void ClockDateReadsInRussian()
	{
		CultureInfo ru = CultureInfo.GetCultureInfo("ru");
		string text = new DateTime(2026, 11, 22).ToString(ClockDate.ShortPattern(ru.DateTimeFormat.MonthDayPattern), ru);
		Assert.Equal("22 нояб.", text);
	}

	[Fact]
	public void PlacementAndStyleNames()
	{
		Assert.True(TrayPlacements.IsTop("top"));
		Assert.True(TrayPlacements.IsTop(" TOP "));
		Assert.False(TrayPlacements.IsTop("bar"));
		Assert.False(TrayPlacements.IsTop(null));
		Assert.Equal("bar", new Settings().TrayPlacement);
		string json = System.Text.Json.JsonSerializer.Serialize(new Settings { TrayPlacement = "top" }, SettingsJsonContext.Default.Settings);
		Assert.Contains("\"TrayPlacement\": \"top\"", json);
		Assert.Equal("top", System.Text.Json.JsonSerializer.Deserialize(json, SettingsJsonContext.Default.Settings)?.TrayPlacement);
		Assert.Equal("Dock at the edge", BarStyles.EnglishName(BarStyle.Dock));
		Assert.Equal("Floating Dock", BarStyles.EnglishName(BarStyle.MacOS));
		Assert.Equal("dock", BarStyles.KeyOf(BarStyle.Dock));
		Assert.Equal("macos", BarStyles.KeyOf(BarStyle.MacOS));
	}

	[Fact]
	public void WithTheTrayAtTheTopTheBarIsAppsOnly()
	{
		using var renderer = new TaskbarRenderer();
		var quick = new QuickStatus(new NetworkSnapshot(NetworkKind.Wifi, 4), 0.5f, Muted: false, HasBattery: false, 0, Charging: false);
		var tray = new List<TrayIconState> { new TrayIconState("1", "A", null, Shown: true) { Key = "a.exe" } };
		TaskbarApp app = new TaskbarApp("a", "A", null, new List<TaskWindow>(), IsPinned: true);
		var scene = new TaskbarScene(new List<TaskbarApp> { app }, new Dictionary<string, SKImage>(), tray, TrayExpanded: false, quick, TaskbarExtras.None, DateTime.Now, _ => false) { TrayOnTop = true };
		foreach (BarStyle style in new[] { BarStyle.Grouped, BarStyle.Dock, BarStyle.Minimal, BarStyle.MacOS })
		{
			TaskbarSlotKind[] kinds = renderer.Arrange(scene with { Style = style }).Slots.Select((PlacedSlot s) => s.Slot.Kind).ToArray();
			Assert.Equal(new[] { TaskbarSlotKind.Start, TaskbarSlotKind.App }, kinds);
		}
		// The song and the timer are not the tray's: on the grouped bar they stay.
		var busy = scene with { Extras = new TaskbarExtras(HasMusic: true, Playing: false, null, null) };
		Assert.Equal(new[] { TaskbarSlotKind.Start, TaskbarSlotKind.App, TaskbarSlotKind.Divider, TaskbarSlotKind.Extra }, renderer.Arrange(busy).Slots.Select((PlacedSlot s) => s.Slot.Kind));
	}

	// ---- Design shots: reports/design/tray_after_*.png ----

	[Fact]
	public void RenderFlyoutAndCapsule()
	{
		Directory.CreateDirectory(DesignDir);
		CultureInfo culture = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
		var icons = new Dictionary<string, SKImage>();
		var tray = new List<TrayIconState>
		{
			new TrayIconState("a", "OneDrive", Glyph(new SKColor(0, 120, 212)), Shown: true) { Key = "onedrive.exe" },
			new TrayIconState("b", "Steam", Glyph(new SKColor(200, 200, 200)), Shown: true) { Key = "steam.exe" },
			new TrayIconState("c", "Razer", Glyph(new SKColor(68, 214, 44)), Shown: true) { Key = "razer.exe" },
			new TrayIconState("d", "NVIDIA", Glyph(new SKColor(118, 185, 0)), Shown: false) { Key = "nvidia.exe" },
			new TrayIconState("e", "Bluetooth", Glyph(new SKColor(0, 130, 252)), Shown: false) { Key = "bt.exe" },
			new TrayIconState("f", "Discord", Glyph(new SKColor(88, 101, 242)), Shown: false) { Key = "discord.exe" },
			new TrayIconState("g", "Telegram", Glyph(new SKColor(42, 171, 238)), Shown: false) { Key = "telegram.exe" },
			new TrayIconState("h", "Logitech", Glyph(new SKColor(0, 200, 180)), Shown: false) { Key = "lghub.exe" },
			new TrayIconState("i", "Defender", Glyph(new SKColor(230, 230, 230)), Shown: false) { Key = "defender.exe" }
		};
		try
		{
			var apps = new List<TaskbarApp>
			{
				App("explorer", "File Explorer", true, new SKColor(255, 196, 61), icons),
				App("chrome", "Google Chrome", true, new SKColor(66, 133, 244), icons),
				App("telegram", "Telegram", true, new SKColor(42, 171, 238), icons),
				App("code", "Visual Studio Code", false, new SKColor(35, 122, 205), icons),
				App("spotify", "Spotify", true, new SKColor(30, 215, 96), icons)
			};
			var quick = new QuickStatus(new NetworkSnapshot(NetworkKind.Wifi, 4), 0.62f, Muted: false, HasBattery: true, 81, Charging: false);
			var now = new DateTime(2026, 11, 22, 21, 40, 0);
			var grouped = new TaskbarScene(apps, icons, tray, TrayExpanded: false, quick, TaskbarExtras.None, now, _ => false) { Style = BarStyle.Grouped };

			var (shown, behind) = TaskbarRenderer.TraySplit(grouped);
			ShotBar("tray_after_grouped_flyout.png", grouped with { TrayExpanded = true }, TaskbarSlotKind.TrayMore, new TrayFlyoutContent(grouped, behind, false, false), hover: 1);
			var all = shown.Concat(behind).ToList();
			var dock = grouped with { Style = BarStyle.Dock };
			ShotBar("tray_after_dock_flyout.png", dock with { ClusterOpen = true }, TaskbarSlotKind.Cluster, new TrayFlyoutContent(dock, all, true, true), hover: -1);
			var minimal = grouped with { Style = BarStyle.Minimal };
			ShotBar("tray_after_minimal_flyout.png", minimal with { ClusterOpen = true }, TaskbarSlotKind.Clock, new TrayFlyoutContent(minimal, all, true, false), hover: -1);
			var mac = grouped with { Style = BarStyle.MacOS };
			ShotBar("tray_after_macos_flyout.png", mac with { ClusterOpen = true }, TaskbarSlotKind.Cluster, new TrayFlyoutContent(mac, all, true, true), hover: -1, bright: true);
			ShotBar("tray_after_grouped_bar.png", grouped, null, null, hover: -1);
			ShotBar("tray_after_macos_pure_dock.png", mac with { TrayOnTop = true }, null, null, hover: -1, bright: true);
			ShotCapsule("tray_after_capsule.png", grouped with { TrayOnTop = true }, flyout: false);
			ShotCapsule("tray_after_capsule_flyout.png", grouped with { TrayOnTop = true, TrayExpanded = true }, flyout: true);
		}
		finally
		{
			CultureInfo.CurrentCulture = culture;
			foreach (SKImage icon in icons.Values)
			{
				icon.Dispose();
			}
			foreach (TrayIconState t in tray)
			{
				t.Icon?.Dispose();
			}
		}
		Assert.True(File.Exists(Path.Combine(DesignDir, "tray_after_grouped_flyout.png")));
		Assert.True(File.Exists(Path.Combine(DesignDir, "tray_after_capsule_flyout.png")));
	}

	private const float ShotScale = 1.5f;

	private const float ShotWidth = 1280f;

	private const float FlyoutRoom = 190f;

	private static void ShotBar(string name, TaskbarScene scene, TaskbarSlotKind? anchorKind, TrayFlyoutContent? content, int hover, bool bright = false)
	{
		float barHeight = TaskbarRenderer.BarHeightFor(scene.Style);
		float gap = TaskbarRenderer.FloatGapFor(scene.Style);
		float stageHeight = barHeight + gap + TaskbarRenderer.LabelRoom;
		int w = (int)(ShotWidth * ShotScale);
		int barH = (int)(stageHeight * ShotScale);
		int room = (int)(FlyoutRoom * ShotScale);
		using var renderer = new TaskbarRenderer { Theme = Theme.Resolve("black", "white"), Frame = scene.Style };
		TaskbarArrangement layout = renderer.Arrange(scene);
		using SKSurface barSurface = SKSurface.Create(new SKImageInfo(w, barH, SKColorType.Rgba8888, SKAlphaType.Premul));
		renderer.Draw(barSurface.Canvas, ShotScale, ShotWidth, stageHeight, scene, layout, layout.Width, TaskbarPointer.None);
		using SKImage bar = barSurface.Snapshot();
		SKRect notch = TaskbarRenderer.NotchRect(ShotWidth, stageHeight, layout.Width, ShotScale, barHeight, gap);
		using SKSurface shot = SKSurface.Create(new SKImageInfo(w, barH + room, SKColorType.Rgba8888, SKAlphaType.Premul));
		Wallpaper(shot.Canvas, w, barH + room, bright);
		shot.Canvas.DrawImage(bar, 0, room);
		float cropLeft = notch.Left - 60f;
		float cropRight = notch.Right + 60f;
		if (anchorKind.HasValue && content != null)
		{
			int slot = Enumerable.Range(0, layout.Slots.Count).First((int i) => layout.Slots[i].Slot.Kind == anchorKind.Value);
			float left = TaskbarRenderer.ContentLeft(ShotWidth, layout, ShotScale) + layout.Slots[slot].X;
			StageRect anchor = new StageRect(left, FlyoutRoom + notch.Top, left + layout.Slots[slot].Slot.Width, FlyoutRoom + notch.Bottom);
			SKRect panel = DrawFlyoutInto(shot.Canvas, w, barH + room, content, anchor, FlyoutSide.Above, hover, (scene.Style == BarStyle.MacOS) ? TaskbarRenderer.MacFill : null);
			cropLeft = MathF.Min(cropLeft, panel.Left - 40f);
			cropRight = MathF.Max(cropRight, panel.Right + 40f);
		}
		Save(shot, name, cropTop: anchorKind.HasValue ? 0 : room, cropLeftDip: cropLeft, cropRightDip: cropRight);
	}

	private static SKRect DrawFlyoutInto(SKCanvas target, int w, int h, TrayFlyoutContent content, StageRect anchor, FlyoutSide side, int hover, SKColor? fill = null)
	{
		using var extras = new TrayExtrasRenderer { Theme = Theme.Resolve("black", "white"), Surface = fill };
		TrayFlyoutLayout layout = extras.FlyoutLayout(content);
		StageRect screen = new StageRect(0f, 0f, ShotWidth, (float)h / ShotScale);
		StageRect panel = TrayFlyoutLayout.Place(anchor, layout.Width, layout.Height, screen, side, TrayFlyoutLayout.AnchorGap, TrayFlyoutLayout.ScreenMargin);
		SKRect rect = new SKRect(panel.Left, panel.Top, panel.Right, panel.Bottom);
		using SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
		FlyoutHit hit = (hover >= 0) ? new FlyoutHit(FlyoutPart.Icon, hover) : FlyoutHit.None;
		string? label = (hover >= 0) ? content.Scene.Tray[content.Items[hover]].Title : null;
		var pointer = new FlyoutPointer(hit, FlyoutHit.None, -1, default(SKPoint), DragLands: false, label);
		extras.DrawFlyout(surface.Canvas, ShotScale, new SKSize(ShotWidth, (float)h / ShotScale), rect, layout, content, pointer, 1f, new SKPoint(rect.MidX, rect.Bottom), reduceMotion: false, side);
		using SKImage image = surface.Snapshot();
		target.DrawImage(image, 0, 0);
		return rect;
	}

	private static void ShotCapsule(string name, TaskbarScene scene, bool flyout)
	{
		const float stripHeight = 230f;
		int w = (int)(ShotWidth * ShotScale);
		int h = (int)(stripHeight * ShotScale);
		using var extras = new TrayExtrasRenderer { Theme = Theme.Resolve("black", "white") };
		TaskbarArrangement layout = extras.CapsuleLayout(scene);
		var (top, height) = StatusCapsuleLayout.Band(islandAtTop: true, notch: false, islandGap: 6f, pillHeight: 32f, defaultGap: 6f);
		StageRect at = StatusCapsuleLayout.Place(ShotWidth, top, layout.Width, height, StatusCapsuleLayout.Margin);
		SKRect body = new SKRect(at.Left, at.Top, at.Right, at.Bottom);
		using SKSurface shot = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
		Wallpaper(shot.Canvas, w, h, bright: false);
		// The island's resting pill, for reference: the capsule shares its line and height.
		using (var paint = new SKPaint { IsAntialias = true, Color = SKColors.Black })
		{
			shot.Canvas.DrawRoundRect(new SKRect((ShotWidth / 2f - 64f) * ShotScale, top * ShotScale, (ShotWidth / 2f + 64f) * ShotScale, (top + height) * ShotScale), height / 2f * ShotScale, height / 2f * ShotScale, paint);
		}
		using (SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul)))
		{
			extras.DrawCapsule(surface.Canvas, ShotScale, new SKSize(ShotWidth, stripHeight), body, height / 2f, layout, scene, TaskbarPointer.None);
			using SKImage image = surface.Snapshot();
			shot.Canvas.DrawImage(image, 0, 0);
		}
		if (flyout)
		{
			int more = Enumerable.Range(0, layout.Slots.Count).First((int i) => layout.Slots[i].Slot.Kind == TaskbarSlotKind.TrayMore);
			float left = body.Left + layout.Slots[more].X;
			StageRect anchor = new StageRect(left, body.Top, left + layout.Slots[more].Slot.Width, body.Bottom);
			DrawFlyoutInto(shot.Canvas, w, h, new TrayFlyoutContent(scene, TaskbarRenderer.TraySplit(scene).Behind, false, false), anchor, FlyoutSide.Below, hover: -1);
		}
		Save(shot, name, cropTop: 0, cropLeftDip: ShotWidth / 2f - 120f, cropRightDip: ShotWidth);
	}

	private static void Wallpaper(SKCanvas canvas, int w, int h, bool bright)
	{
		using var paint = new SKPaint();
		SKColor[] colours = bright
			? new[] { new SKColor(244, 186, 120), new SKColor(226, 120, 150), new SKColor(96, 132, 220) }
			: new[] { new SKColor(28, 44, 86), new SKColor(52, 28, 70) };
		paint.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(w, h), colours, SKShaderTileMode.Clamp);
		canvas.DrawRect(0, 0, w, h, paint);
	}

	private static void Save(SKSurface shot, string name, int cropTop, float cropLeftDip, float cropRightDip)
	{
		using SKImage whole = shot.Snapshot();
		int left = Math.Max(0, (int)(cropLeftDip * ShotScale));
		int right = Math.Min(whole.Width, (int)MathF.Ceiling(cropRightDip * ShotScale));
		using SKImage part = whole.Subset(new SKRectI(left, cropTop, right, whole.Height));
		using SKData data = part.Encode(SKEncodedImageFormat.Png, 100);
		File.WriteAllBytes(Path.Combine(DesignDir, name), data.ToArray());
	}

	private static TaskbarApp App(string key, string name, bool running, SKColor colour, Dictionary<string, SKImage> icons)
	{
		icons[key] = Glyph(colour);
		var windows = running ? new List<TaskWindow> { new TaskWindow(1, key, name, false, IsMinimized: false, IsFlashing: false) } : new List<TaskWindow>();
		return new TaskbarApp(key, name, null, windows, IsPinned: true);
	}

	private static SKImage Glyph(SKColor colour, int size = 36)
	{
		using SKSurface surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));
		surface.Canvas.Clear(SKColors.Transparent);
		using var paint = new SKPaint { IsAntialias = true, Color = colour };
		surface.Canvas.DrawRoundRect(new SKRect(size * 0.06f, size * 0.06f, size * 0.94f, size * 0.94f), size * 0.22f, size * 0.22f, paint);
		paint.Color = SKColors.White.WithAlpha(210);
		surface.Canvas.DrawCircle(size / 2f, size / 2f, size * 0.18f, paint);
		return surface.Snapshot();
	}
}
