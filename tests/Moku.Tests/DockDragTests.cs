using System;
using System.Collections.Generic;
using System.Linq;
using Moku.Core.Taskbar;
using Moku.Services;
using Moku.Taskbar;
using SkiaSharp;
using Xunit;

namespace Moku.Tests;

// The taskbar's Dock-like drag and drop: where a dragged app lands across the divider, what it does to the pins, and
// the order afterwards; and the tray icons crossing the "•••".
public class DockDragTests
{
	// Start, three pinned apps (a b c), the divider, two running apps (d e), the closing divider and the "•••".
	//   Start 10, a 58, b 106, c 154, divider 202 (middle 207.5), d 215, e 263, divider 311, cluster 324.
	private static readonly TaskbarArrangement Bar = TaskbarLayout.Arrange(new[]
	{
		new TaskbarSlot(TaskbarSlotKind.Start, 46f),
		new TaskbarSlot(TaskbarSlotKind.App, 46f, 0),
		new TaskbarSlot(TaskbarSlotKind.App, 46f, 1),
		new TaskbarSlot(TaskbarSlotKind.App, 46f, 2),
		new TaskbarSlot(TaskbarSlotKind.Divider, 11f, TaskbarRenderer.AppsDividerIndex),
		new TaskbarSlot(TaskbarSlotKind.App, 46f, 3),
		new TaskbarSlot(TaskbarSlotKind.App, 46f, 4),
		new TaskbarSlot(TaskbarSlotKind.Divider, 11f),
		new TaskbarSlot(TaskbarSlotKind.Cluster, 34f)
	});

	private const int Divider = 4;

	// a: pinned, not running; b: pinned and running (its first window is the 6th); c: pinned, not running;
	// d, e: running, not pinned, first windows 4th and 8th.
	private static readonly DockEntry[] Apps =
	{
		new DockEntry(1, Pinned: true, Running: false),
		new DockEntry(2, Pinned: true, Running: true, Order: 5),
		new DockEntry(3, Pinned: true, Running: false),
		new DockEntry(5, Pinned: false, Running: true, Order: 3),
		new DockEntry(6, Pinned: false, Running: true, Order: 7)
	};

	private static readonly string[] Pinned = { "a", "b", "c" };

	private static float Middle(int slot) => Bar.Slots[slot].X + Bar.Slots[slot].Slot.Width / 2f;

	[Fact]
	public void LayoutIsWhatTheTestsAssume()
	{
		Assert.Equal(58f, Bar.Slots[1].X);
		Assert.Equal(202f, Bar.Slots[Divider].X);
		Assert.Equal(215f, Bar.Slots[5].X);
		Assert.Equal(207.5f, DockDrag.Boundary(Bar, Apps, Divider));
	}

	[Fact]
	public void PinnedAppMovesAmongThePins()
	{
		DockDrop drop = DockDrag.Drop(Bar, Apps, Divider, dragged: 0, x: Middle(3), lift: 0f);
		Assert.Equal(new DockDrop(DockDropKind.Move, Pinned: true, Index: 2), drop);
		Assert.Equal(new[] { "b", "c", "a" }, DockDrag.PinnedOrder(Pinned, "a", drop));

		drop = DockDrag.Drop(Bar, Apps, Divider, dragged: 2, x: Middle(1) - 10f, lift: 0f);
		Assert.Equal(new DockDrop(DockDropKind.Move, Pinned: true, Index: 0), drop);
		Assert.Equal(new[] { "c", "a", "b" }, DockDrag.PinnedOrder(Pinned, "c", drop));
	}

	[Fact]
	public void LessThanHalfASlotKeepsThePlace()
	{
		DockDrop drop = DockDrag.Drop(Bar, Apps, Divider, dragged: 0, x: Middle(1) + 20f, lift: 0f);
		Assert.Equal(DockDropKind.Stay, drop.Kind);
		Assert.False(drop.Changes);
		Assert.Equal(Pinned, DockDrag.PinnedOrder(Pinned, "a", drop));
		// Short of the divider's middle, the last pinned app stays pinned.
		drop = DockDrag.Drop(Bar, Apps, Divider, dragged: 2, x: 206f, lift: 0f);
		Assert.Equal(DockDropKind.Stay, drop.Kind);
	}

	[Fact]
	public void RunningAppDraggedAcrossTheDividerIsPinnedWhereItLands()
	{
		DockDrop drop = DockDrag.Drop(Bar, Apps, Divider, dragged: 3, x: Middle(2) + 1f, lift: 0f);
		Assert.Equal(new DockDrop(DockDropKind.Pin, Pinned: true, Index: 1), drop);
		Assert.Equal(new[] { "a", "d", "b", "c" }, DockDrag.PinnedOrder(Pinned, "d", drop));

		// Just across the divider: pinned at the end.
		drop = DockDrag.Drop(Bar, Apps, Divider, dragged: 3, x: 205f, lift: 0f);
		Assert.Equal(new DockDrop(DockDropKind.Pin, Pinned: true, Index: 3), drop);
		Assert.Equal(new[] { "a", "b", "c", "d" }, DockDrag.PinnedOrder(Pinned, "d", drop));

		// Far to the left, over Start: the first pin.
		drop = DockDrag.Drop(Bar, Apps, Divider, dragged: 4, x: 0f, lift: 0f);
		Assert.Equal(new DockDrop(DockDropKind.Pin, Pinned: true, Index: 0), drop);
		Assert.Equal(new[] { "e", "a", "b", "c" }, DockDrag.PinnedOrder(Pinned, "e", drop));
	}

	[Fact]
	public void RunningAppsKeepWindowsOrder()
	{
		DockDrop drop = DockDrag.Drop(Bar, Apps, Divider, dragged: 3, x: Middle(6) + 30f, lift: 0f);
		Assert.Equal(new DockDrop(DockDropKind.Stay, Pinned: false, Index: 0), drop);
		drop = DockDrag.Drop(Bar, Apps, Divider, dragged: 4, x: Middle(5), lift: 0f);
		Assert.Equal(new DockDrop(DockDropKind.Stay, Pinned: false, Index: 1), drop);
	}

	[Fact]
	public void PinnedAppPastTheDividerIsUnpinned()
	{
		// b runs, so it stays on the bar among the running apps, placed by its first window: after d, before e.
		DockDrop drop = DockDrag.Drop(Bar, Apps, Divider, dragged: 1, x: 240f, lift: 0f);
		Assert.Equal(new DockDrop(DockDropKind.Unpin, Pinned: false, Index: 1), drop);
		Assert.Equal(new[] { "a", "c" }, DockDrag.PinnedOrder(Pinned, "b", drop));

		// a does not run: past the divider it leaves the bar, its gap staying where it was until then.
		drop = DockDrag.Drop(Bar, Apps, Divider, dragged: 0, x: 300f, lift: 0f);
		Assert.Equal(new DockDrop(DockDropKind.Remove, Pinned: true, Index: 0), drop);
		Assert.Equal(new[] { "b", "c" }, DockDrag.PinnedOrder(Pinned, "a", drop));
	}

	[Fact]
	public void PullingAnIconUpOffTheBarRemovesThePin()
	{
		float x = Middle(3);
		Assert.Equal(DockDropKind.Move, DockDrag.Drop(Bar, Apps, Divider, 0, x, DockDrag.RemoveLift - 1f).Kind);
		Assert.Equal(new DockDrop(DockDropKind.Remove, Pinned: true, Index: 0), DockDrag.Drop(Bar, Apps, Divider, 0, x, DockDrag.RemoveLift + 1f));
		Assert.Equal(new DockDrop(DockDropKind.Unpin, Pinned: false, Index: 1), DockDrag.Drop(Bar, Apps, Divider, 1, x, 60f));
		// A running app that is not pinned has no pin to lose: it goes back.
		Assert.Equal(new DockDrop(DockDropKind.Stay, Pinned: false, Index: 0), DockDrag.Drop(Bar, Apps, Divider, 3, x, 60f));
	}

	[Fact]
	public void NeighboursSlideAsideForTheGap()
	{
		// d held over the pins at place 1: a stays, the gap (d's own slot) opens after it, b and c and the divider step
		// right, e stays put.
		Dictionary<int, float> at = DockDrag.Positions(Bar, Apps, Divider, 3, new DockDrop(DockDropKind.Pin, true, 1));
		Assert.Equal(58f, at[1]);
		Assert.Equal(106f, at[5]);
		Assert.Equal(154f, at[2]);
		Assert.Equal(202f, at[3]);
		Assert.Equal(250f, at[Divider]);
		Assert.Equal(263f, at[6]);

		// a moved to the end of the pins: b and c close up, the rest does not move.
		at = DockDrag.Positions(Bar, Apps, Divider, 0, new DockDrop(DockDropKind.Move, true, 2));
		Assert.Equal(new float[] { 58f, 106f, 154f, 202f, 215f, 263f }, new[] { at[2], at[3], at[1], at[Divider], at[5], at[6] });

		// b unpinned: the divider steps left, b's gap opens between d and e.
		at = DockDrag.Positions(Bar, Apps, Divider, 1, new DockDrop(DockDropKind.Unpin, false, 1));
		Assert.Equal(new float[] { 58f, 106f, 154f, 167f, 215f, 263f }, new[] { at[1], at[3], at[Divider], at[5], at[2], at[6] });

		// Staying put changes nothing.
		at = DockDrag.Positions(Bar, Apps, Divider, 1, new DockDrop(DockDropKind.Stay, true, 1));
		foreach (KeyValuePair<int, float> p in at)
		{
			Assert.Equal(Bar.Slots[p.Key].X, p.Value);
		}
	}

	[Fact]
	public void WithoutADividerTheEdgeBetweenTheSidesDecides()
	{
		// Windows' own style has no divider: the line falls between the last pin and the first running app.
		TaskbarArrangement bar = TaskbarLayout.Arrange(new[]
		{
			new TaskbarSlot(TaskbarSlotKind.Start, 42f),
			new TaskbarSlot(TaskbarSlotKind.App, 42f, 0),
			new TaskbarSlot(TaskbarSlotKind.App, 42f, 1),
			new TaskbarSlot(TaskbarSlotKind.Divider, 11f),
			new TaskbarSlot(TaskbarSlotKind.Clock, 50f)
		});
		DockEntry[] apps = { new DockEntry(1, true, true, 0), new DockEntry(2, false, true, 1) };
		float edge = DockDrag.Boundary(bar, apps, -1);
		Assert.Equal(bar.Slots[2].X - 1f, edge);
		Assert.Equal(DockDropKind.Pin, DockDrag.Drop(bar, apps, -1, 1, edge - 1f, 0f).Kind);
		Assert.Equal(DockDropKind.Unpin, DockDrag.Drop(bar, apps, -1, 0, edge + 1f, 0f).Kind);

		// Only pins: the running side begins past the divider closing the apps.
		DockEntry[] pins = { new DockEntry(1, true, true, 0), new DockEntry(2, true, false) };
		Assert.Equal(bar.Slots[3].X + 5.5f, DockDrag.Boundary(bar, pins, -1));
		Assert.Equal(DockDropKind.Unpin, DockDrag.Drop(bar, pins, -1, 0, bar.Slots[3].X + 8f, 0f).Kind);
		Assert.Equal(DockDropKind.Move, DockDrag.Drop(bar, pins, -1, 0, bar.Slots[2].X + 30f, 0f).Kind);

		// Nothing pinned: an app dragged left of the first one becomes the first pin.
		DockEntry[] running = { new DockEntry(1, false, true, 0), new DockEntry(2, false, true, 1) };
		Assert.Equal(bar.Slots[1].X - 1f, DockDrag.Boundary(bar, running, -1));
		Assert.Equal(new DockDrop(DockDropKind.Pin, true, 0), DockDrag.Drop(bar, running, -1, 1, 20f, 0f));
	}

	[Fact]
	public void PinnedAtTheDropPlaceInTheSavedPins()
	{
		// What App does with a drop: the new pin is added, then every pin follows the order the drag gave.
		IReadOnlyList<TaskbarPin> pins = new[]
		{
			new TaskbarPin(@"C:\Apps\a.exe", "A", "a"),
			new TaskbarPin(@"C:\Apps\b.exe", "B", "b"),
			new TaskbarPin(@"C:\Apps\c.exe", "C", "c")
		};
		DockDrop drop = DockDrag.Drop(Bar, Apps, Divider, dragged: 3, x: Middle(2) + 1f, lift: 0f);
		IReadOnlyList<string> order = DockDrag.PinnedOrder(Pinned, "d", drop);
		List<TaskbarPin> added = pins.ToList();
		added.Add(new TaskbarPin(@"C:\Apps\d.exe", "D", "d"));
		IReadOnlyList<TaskbarPin> after = PinOrder.Follow(added, TaskbarPins.KeyOf, order);
		Assert.Equal(new[] { "A", "D", "B", "C" }, after.Select((TaskbarPin p) => p.Name));
		Assert.Equal(new[] { "a", "d", "b", "c" }, after.Select((TaskbarPin p) => TaskbarPins.KeyOf(p)));
	}

	[Fact]
	public void TrayIconsCrossTheDots()
	{
		TaskbarArrangement bar = TaskbarLayout.Arrange(new[]
		{
			new TaskbarSlot(TaskbarSlotKind.Tray, 28f, 0),
			new TaskbarSlot(TaskbarSlotKind.Tray, 28f, 1),
			new TaskbarSlot(TaskbarSlotKind.TrayMore, 26f),
			new TaskbarSlot(TaskbarSlotKind.Tray, 28f, 2)
		});
		Assert.True(DockDrag.TrayDropShows(bar, 2, bar.Slots[2].X - 0.5f));
		Assert.False(DockDrag.TrayDropShows(bar, 2, bar.Slots[2].X + 1f));
		Assert.False(DockDrag.TrayDropShows(bar, 2, bar.Slots[3].X + 14f));

		Assert.Equal(new[] { "a", "c" }, TrayChoice.Choose(new[] { "a", "b", "c" }, "B", show: false));
		Assert.Equal(new[] { "a", "c", "d" }, TrayChoice.Choose(new[] { "a", "c" }, "d", show: true));
		Assert.Equal(new[] { "a", "c" }, TrayChoice.Choose(new[] { "a", "c", "A" }, "c", show: true));
		Assert.True(TrayChoice.Shown(new[] { "steam.exe" }, "STEAM.exe"));
		Assert.False(TrayChoice.Shown(new[] { "steam.exe" }, ""));
	}

	[Fact]
	public void DockStylesSplitPinnedFromRunning()
	{
		using var renderer = new TaskbarRenderer();
		var quick = new QuickStatus(new NetworkSnapshot(NetworkKind.Wifi, 4), 0.5f, Muted: false, HasBattery: false, 0, Charging: false);
		TaskbarApp App(string key, bool pinned, bool running) => new TaskbarApp(key, key, null, running ? new List<TaskWindow> { new TaskWindow(1, key, key, false, false, false) } : new List<TaskWindow>(), pinned);
		var mixed = new List<TaskbarApp> { App("a", true, false), App("b", true, true), App("c", false, true) };
		var scene = new TaskbarScene(mixed, new Dictionary<string, SKImage>(), new List<TrayIconState>(), TrayExpanded: false, quick, TaskbarExtras.None, DateTime.Now, _ => false) { Style = BarStyle.Dock };
		Assert.Equal(new[] { TaskbarSlotKind.Start, TaskbarSlotKind.App, TaskbarSlotKind.App, TaskbarSlotKind.Divider, TaskbarSlotKind.App, TaskbarSlotKind.Divider, TaskbarSlotKind.Cluster }, Kinds(renderer.Arrange(scene)));
		Assert.Equal(TaskbarRenderer.AppsDividerIndex, renderer.Arrange(scene).Slots[3].Slot.Index);
		Assert.Equal(TaskbarSlotKind.Divider, renderer.Arrange(scene with { Style = BarStyle.MacOS }).Slots[3].Slot.Kind);
		// One side empty: no divider between them. Windows' own style never has one.
		var pinnedOnly = scene with { Apps = mixed.Take(2).ToList() };
		Assert.Equal(new[] { TaskbarSlotKind.Start, TaskbarSlotKind.App, TaskbarSlotKind.App, TaskbarSlotKind.Divider, TaskbarSlotKind.Cluster }, Kinds(renderer.Arrange(pinnedOnly)));
		var runningOnly = scene with { Apps = mixed.Skip(2).ToList() };
		Assert.Equal(new[] { TaskbarSlotKind.Start, TaskbarSlotKind.App, TaskbarSlotKind.Divider, TaskbarSlotKind.Cluster }, Kinds(renderer.Arrange(runningOnly)));
		Assert.DoesNotContain(TaskbarSlotKind.Divider, Kinds(renderer.Arrange(scene with { Style = BarStyle.Grouped })).Take(4));
		// Every slot has its own key, an app's following the app.
		string[] keys = TaskbarRenderer.SlotKeys(renderer.Arrange(scene), scene);
		Assert.Equal(keys.Length, keys.Distinct().Count());
		Assert.Equal("app:c", keys[4]);
	}

	[Fact]
	public void OpenedTrayShowsTheHiddenIconsAfterTheDots()
	{
		using var renderer = new TaskbarRenderer();
		var quick = new QuickStatus(new NetworkSnapshot(NetworkKind.Wifi, 4), 0.5f, Muted: false, HasBattery: false, 0, Charging: false);
		var tray = new List<TrayIconState>
		{
			new TrayIconState("1", "A", null, Shown: true) { Key = "a.exe" },
			new TrayIconState("2", "B", null, Shown: false) { Key = "b.exe" },
			new TrayIconState("3", "C", null, Shown: true) { Key = "c.exe" }
		};
		var scene = new TaskbarScene(new List<TaskbarApp>(), new Dictionary<string, SKImage>(), tray, TrayExpanded: true, quick, TaskbarExtras.None, DateTime.Now, _ => false);
		TaskbarArrangement layout = renderer.Arrange(scene);
		var trayPart = layout.Slots.Where((PlacedSlot s) => s.Slot.Kind is TaskbarSlotKind.Tray or TaskbarSlotKind.TrayMore).Select((PlacedSlot s) => (s.Slot.Kind, s.Slot.Index)).ToArray();
		// Opened, the hidden icon goes to the tray flyout above the chevron, not onto the bar after it.
		Assert.Equal(new[] { (TaskbarSlotKind.Tray, 0), (TaskbarSlotKind.Tray, 2), (TaskbarSlotKind.TrayMore, -1) }, trayPart);
		Assert.Equal(new List<int> { 0, 2 }, TaskbarRenderer.TrayOnBar(scene));
		Assert.Equal(new List<int> { 1 }, TaskbarRenderer.TraySplit(scene).Behind);
		// Once the user has chosen, there is no cap of three.
		var many = Enumerable.Range(0, 5).Select((int i) => new TrayIconState(i.ToString(), "", null, Shown: true)).ToList();
		Assert.Equal(3, TaskbarRenderer.TrayOnBar(scene with { Tray = many }).Count);
		Assert.Equal(5, TaskbarRenderer.TrayOnBar(scene with { Tray = many, TrayChosen = true }).Count);
	}

	// Draws the dock while an app is dragged, with the real renderer, into %TEMP%\moku-design for review.
	[Fact]
	public void RenderDragStates()
	{
		string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "moku-design");
		System.IO.Directory.CreateDirectory(dir);
		var icons = new Dictionary<string, SKImage>();
		var colours = new Dictionary<string, SKColor>
		{
			["explorer"] = new SKColor(255, 196, 61),
			["chrome"] = new SKColor(66, 133, 244),
			["code"] = new SKColor(35, 122, 205),
			["telegram"] = new SKColor(42, 171, 238),
			["spotify"] = new SKColor(30, 215, 96)
		};
		foreach (var c in colours)
		{
			icons[c.Key] = Glyph(c.Value);
		}
		try
		{
			TaskbarApp App(string key, bool pinned, bool running) => new TaskbarApp(key, key, null, running ? new List<TaskWindow> { new TaskWindow(1, key, key, false, false, false) } : new List<TaskWindow>(), pinned);
			var apps = new List<TaskbarApp> { App("explorer", true, true), App("chrome", true, true), App("code", true, false), App("telegram", false, true), App("spotify", false, true) };
			var quick = new QuickStatus(new NetworkSnapshot(NetworkKind.Wifi, 4), 0.62f, Muted: false, HasBattery: false, 0, Charging: false);
			foreach (BarStyle style in new[] { BarStyle.Dock, BarStyle.MacOS })
			{
				var scene = new TaskbarScene(apps, icons, new List<TrayIconState>(), TrayExpanded: false, quick, TaskbarExtras.None, new DateTime(2026, 11, 22, 21, 40, 0), _ => false) { Style = style };
				string name = (style == BarStyle.Dock) ? "dock" : "macos";
				Shot(System.IO.Path.Combine(dir, $"taskbar_{name}_divider.png"), scene, null);
				// Telegram (running) held over the pins, between Explorer and Chrome: it will be pinned there.
				Shot(System.IO.Path.Combine(dir, $"taskbar_{name}_drag_pin.png"), scene, (layout, entries, divider) =>
				{
					int dragged = 3;
					float x = layout.Slots[2].X + 10f;
					DockDrop drop = DockDrag.Drop(layout, entries, divider, dragged, x, 6f);
					Assert.Equal(DockDropKind.Pin, drop.Kind);
					Dictionary<int, float> at = DockDrag.Positions(layout, entries, divider, dragged, drop);
					at[entries[dragged].Slot] = x - layout.Slots[entries[dragged].Slot].Slot.Width / 2f;
					return (entries[dragged].Slot, at, 6f, false);
				});
				// VS Code (pinned, not running) pulled up off the bar: "Remove".
				Shot(System.IO.Path.Combine(dir, $"taskbar_{name}_drag_remove.png"), scene, (layout, entries, divider) =>
				{
					int dragged = 2;
					DockDrop drop = DockDrag.Drop(layout, entries, divider, dragged, layout.Slots[3].X + 20f, 50f);
					Assert.Equal(DockDropKind.Remove, drop.Kind);
					Dictionary<int, float> at = DockDrag.Positions(layout, entries, divider, dragged, drop);
					at[entries[dragged].Slot] = layout.Slots[3].X - 4f;
					return (entries[dragged].Slot, at, 50f, true);
				});
			}
		}
		finally
		{
			foreach (SKImage icon in icons.Values)
			{
				icon.Dispose();
			}
		}
		Assert.True(System.IO.File.Exists(System.IO.Path.Combine(dir, "taskbar_dock_drag_pin.png")));
	}

	private static void Shot(string path, TaskbarScene scene, Func<TaskbarArrangement, DockEntry[], int, (int Slot, Dictionary<int, float> At, float Lift, bool Removes)>? drag)
	{
		const float scale = 1.5f;
		const float stageWidth = 900f;
		float barHeight = TaskbarRenderer.BarHeightFor(scene.Style);
		float gap = TaskbarRenderer.FloatGapFor(scene.Style);
		float stageHeight = barHeight + gap + TaskbarRenderer.LabelRoom;
		int w = (int)(stageWidth * scale);
		int h = (int)(stageHeight * scale);
		using var renderer = new TaskbarRenderer { Theme = Moku.Scene.Theme.Resolve("black", "white"), Frame = scene.Style };
		TaskbarArrangement layout = renderer.Arrange(scene);
		TaskbarPointer pointer = TaskbarPointer.None;
		if (drag != null)
		{
			var entries = new List<DockEntry>();
			int divider = -1;
			for (int i = 0; i < layout.Slots.Count; i++)
			{
				TaskbarSlot slot = layout.Slots[i].Slot;
				if (slot.Kind == TaskbarSlotKind.App)
				{
					TaskbarApp app = scene.Apps[slot.Index];
					entries.Add(new DockEntry(i, app.IsPinned, app.IsRunning, slot.Index));
				}
				else if (slot.Kind == TaskbarSlotKind.Divider && slot.Index == TaskbarRenderer.AppsDividerIndex)
				{
					divider = i;
				}
			}
			var (dragged, at, lift, removes) = drag(layout, entries.ToArray(), divider);
			pointer = TaskbarPointer.None with { Dragged = dragged, Moved = at, DragLift = lift, DragScale = TaskbarRenderer.LiftScale, DragRemoves = removes, DragHint = removes ? "Remove" : null };
		}
		using SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
		using (var paint = new SKPaint())
		{
			paint.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(w, h), new[] { new SKColor(244, 186, 120), new SKColor(226, 120, 150), new SKColor(96, 132, 220) }, SKShaderTileMode.Clamp);
			surface.Canvas.DrawRect(0, 0, w, h, paint);
		}
		using (SKSurface bar = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul)))
		{
			renderer.Draw(bar.Canvas, scale, stageWidth, stageHeight, scene, layout, layout.Width, pointer);
			using SKImage image = bar.Snapshot();
			surface.Canvas.DrawImage(image, 0, 0);
		}
		using SKImage shot = surface.Snapshot();
		using SKData data = shot.Encode(SKEncodedImageFormat.Png, 100);
		System.IO.File.WriteAllBytes(path, data.ToArray());
	}

	// The bar's sides go straight down into the screen's edge unless the flare is asked for; the floating macOS bar has
	// neither, as it does not touch the edge.
	[Fact]
	public void BarSidesGoStraightDownUnlessFlared()
	{
		string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "moku-design");
		System.IO.Directory.CreateDirectory(dir);
		var quick = new QuickStatus(new NetworkSnapshot(NetworkKind.Wifi, 4), 0.5f, Muted: false, HasBattery: false, 0, Charging: false);
		var apps = new List<TaskbarApp> { new TaskbarApp("a", "A", null, new List<TaskWindow>(), IsPinned: true) };
		foreach (BarStyle style in new[] { BarStyle.Grouped, BarStyle.Dock, BarStyle.Minimal, BarStyle.MacOS })
		{
			var scene = new TaskbarScene(apps, new Dictionary<string, SKImage>(), new List<TrayIconState>(), TrayExpanded: false, quick, TaskbarExtras.None, DateTime.Now, _ => false) { Style = style };
			foreach (bool flared in new[] { false, true })
			{
				const float stageWidth = 600f;
				float barHeight = TaskbarRenderer.BarHeightFor(style);
				float gap = TaskbarRenderer.FloatGapFor(style);
				float stageHeight = barHeight + gap + TaskbarRenderer.LabelRoom;
				using var renderer = new TaskbarRenderer { Theme = Moku.Scene.Theme.Resolve("black", "white"), Frame = style, Flared = flared };
				TaskbarArrangement layout = renderer.Arrange(scene);
				using var bitmap = new SKBitmap((int)stageWidth, (int)stageHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
				using (var canvas = new SKCanvas(bitmap))
				{
					renderer.Draw(canvas, 1f, stageWidth, stageHeight, scene, layout, layout.Width, TaskbarPointer.None);
				}
				SKRect notch = TaskbarRenderer.NotchRect(stageWidth, stageHeight, layout.Width, 1f, barHeight, gap);
				int bottom = (int)stageHeight - 1;
				byte outside = bitmap.GetPixel((int)notch.Left - 4, bottom).Alpha;
				byte inside = bitmap.GetPixel((int)notch.Left + 4, (int)notch.Bottom - 8).Alpha;
				string what = $"{style} flared={flared} inside={inside} outside={outside}";
				// The macOS bar's own fill is translucent; the others are solid.
				Assert.True(inside > ((style == BarStyle.MacOS) ? 150 : 200), what);
				if (style == BarStyle.MacOS)
				{
					// Floating: only its soft shadow reaches the screen's edge, never a solid shoulder.
					Assert.True(outside < 60, what);
				}
				else if (flared)
				{
					Assert.True(outside > 200, what);
				}
				else
				{
					Assert.Equal(0, outside);
					// Straight: the side is filled right down to the last row and nothing spills past it.
					Assert.True(bitmap.GetPixel((int)notch.Left + 1, bottom).Alpha > 200, what);
					Assert.Equal(0, bitmap.GetPixel((int)notch.Left - 1, bottom).Alpha);
				}
				if (style == BarStyle.Dock)
				{
					using SKImage image = SKImage.FromBitmap(bitmap);
					using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
					System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, flared ? "taskbar_dock_flared_before.png" : "taskbar_dock_straight_after.png"), data.ToArray());
				}
			}
		}
	}

	private static SKImage Glyph(SKColor colour, int size = 60)
	{
		using SKSurface surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));
		surface.Canvas.Clear(SKColors.Transparent);
		using var paint = new SKPaint { IsAntialias = true, Color = colour };
		surface.Canvas.DrawRoundRect(new SKRect(size * 0.06f, size * 0.06f, size * 0.94f, size * 0.94f), size * 0.22f, size * 0.22f, paint);
		paint.Color = SKColors.White.WithAlpha(210);
		surface.Canvas.DrawCircle(size / 2f, size / 2f, size * 0.18f, paint);
		return surface.Snapshot();
	}

	private static TaskbarSlotKind[] Kinds(TaskbarArrangement layout)
	{
		return layout.Slots.Select((PlacedSlot s) => s.Slot.Kind).ToArray();
	}
}
