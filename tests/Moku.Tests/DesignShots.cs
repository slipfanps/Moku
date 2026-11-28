using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Moku.Core.Taskbar;
using Moku.Scene;
using Moku.Services;
using Moku.Taskbar;
using SkiaSharp;
using Xunit;

namespace Moku.Tests;

// Renders the bottom bar with the real TaskbarRenderer into %TEMP%\moku-design, for design review.
public class DesignShots
{
	private static readonly string DesignDir = Path.Combine(Path.GetTempPath(), "moku-design");

	[Fact]
	public void RenderTaskbarStates()
	{
		Directory.CreateDirectory(DesignDir);
		CultureInfo culture = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
		var icons = new Dictionary<string, SKImage>();
		var tray = new List<TrayIconState>
		{
			new TrayIconState("a", "OneDrive", Glyph(new SKColor(0, 120, 212)), Shown: true),
			new TrayIconState("b", "Steam", Glyph(new SKColor(200, 200, 200)), Shown: true),
			new TrayIconState("c", "Razer", Glyph(new SKColor(68, 214, 44)), Shown: true),
			new TrayIconState("d", "NVIDIA", Glyph(new SKColor(118, 185, 0)), Shown: true),
			new TrayIconState("e", "Bluetooth", Glyph(new SKColor(0, 130, 252)), Shown: false)
		};
		try
		{
			var apps = new List<TaskbarApp>
			{
				App("explorer", "File Explorer", running: true, active: false, new SKColor(255, 196, 61), icons),
				App("chrome", "Google Chrome", running: true, active: true, new SKColor(66, 133, 244), icons),
				App("telegram", "Telegram", running: true, active: false, new SKColor(42, 171, 238), icons),
				App("code", "Visual Studio Code", running: false, active: false, new SKColor(35, 122, 205), icons),
				App("spotify", "Spotify", running: true, active: false, new SKColor(30, 215, 96), icons),
				App("discord", "Discord", running: false, active: false, new SKColor(88, 101, 242), icons),
				App("notion", "Notion", running: false, active: false, null, icons)
			};
			var quick = new QuickStatus(new NetworkSnapshot(NetworkKind.Wifi, 4), 0.62f, Muted: false, HasBattery: true, 81, Charging: false);
			var now = new DateTime(2026, 11, 22, 21, 40, 0);
			using SKImage art = Glyph(new SKColor(214, 69, 120), 64);
			string date = TaskbarRenderer.DateLabel(now);

			var grouped = new TaskbarScene(apps, icons, tray, TrayExpanded: false, quick, TaskbarExtras.None, now, _ => false) { Style = BarStyle.Grouped };
			Shot("taskbar_idle.png", grouped);
			Shot("taskbar_grouped_clock_hover.png", grouped, TaskbarSlotKind.Clock, date);
			Shot("taskbar_grouped_tray_hover.png", grouped, TaskbarSlotKind.Tray);
			Shot("taskbar_grouped_quick_hover.png", grouped, TaskbarSlotKind.Quick);
			Shot("taskbar_grouped_tray_open.png", grouped with { TrayExpanded = true }, TaskbarSlotKind.TrayMore);
			var busy = grouped with { Extras = new TaskbarExtras(HasMusic: true, Playing: true, art, "24:13") };
			Shot("taskbar_music_timer.png", busy, TaskbarSlotKind.App, "Google Chrome", 1);

			var dock = grouped with { Style = BarStyle.Dock };
			Shot("taskbar_dock.png", dock);
			Shot("taskbar_dock_more_hover.png", dock, TaskbarSlotKind.Cluster, "Show more");
			// Opened, the "•••" shows pressed; the tray, quick settings and clock are in the flyout (TrayFlyoutTests).
			Shot("taskbar_dock_open.png", dock with { ClusterOpen = true });

			var minimal = grouped with { Style = BarStyle.Minimal };
			Shot("taskbar_minimal.png", minimal, TaskbarSlotKind.Clock, date);
			Shot("taskbar_minimal_open.png", minimal with { ClusterOpen = true });
			Shot("taskbar_minimal_start_hover.png", minimal, TaskbarSlotKind.Start);

			// The macOS dock floats, so it is shot over a bright wallpaper where its translucency and shadow show.
			var mac = grouped with { Style = BarStyle.MacOS };
			Shot("taskbar_macos.png", mac, bright: true);
			Shot("taskbar_macos_open.png", mac with { ClusterOpen = true }, bright: true);
			Shot("taskbar_macos_hover.png", mac, TaskbarSlotKind.App, "Google Chrome", 1, bright: true);
			Shot("taskbar_macos_dark.png", mac, TaskbarSlotKind.Cluster, "Show more");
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
		Assert.True(File.Exists(Path.Combine(DesignDir, "taskbar_dock_open.png")));
	}

	[Fact]
	public void TrayKeepsThreeIconsOutBehindTheDots()
	{
		var tray = new List<TrayIconState>
		{
			new TrayIconState("a", "A", null, Shown: true),
			new TrayIconState("b", "B", null, Shown: false),
			new TrayIconState("c", "C", null, Shown: true),
			new TrayIconState("d", "D", null, Shown: true),
			new TrayIconState("e", "E", null, Shown: true)
		};
		var (shown, more) = TaskbarRenderer.TrayShown(tray, expanded: false, all: false);
		Assert.Equal(new[] { 0, 2, 3 }, shown);
		Assert.True(more);
		(shown, more) = TaskbarRenderer.TrayShown(tray, expanded: true, all: false);
		Assert.Equal(5, shown.Count);
		Assert.True(more);
		(shown, more) = TaskbarRenderer.TrayShown(tray, expanded: false, all: true);
		Assert.Equal(5, shown.Count);
		Assert.False(more);
		(shown, more) = TaskbarRenderer.TrayShown(tray.GetRange(0, 2), expanded: false, all: false);
		Assert.Equal(new[] { 0 }, shown);
		Assert.True(more);
	}

	[Fact]
	public void EachStyleKeepsItsOwnRightSide()
	{
		using var renderer = new TaskbarRenderer();
		var quick = new QuickStatus(new NetworkSnapshot(NetworkKind.Wifi, 4), 0.5f, Muted: false, HasBattery: false, 0, Charging: false);
		var scene = new TaskbarScene(new List<TaskbarApp>(), new Dictionary<string, SKImage>(), new List<TrayIconState>(), TrayExpanded: false, quick, TaskbarExtras.None, DateTime.Now, _ => false);
		Assert.Equal(new[] { TaskbarSlotKind.Start, TaskbarSlotKind.Divider, TaskbarSlotKind.Quick, TaskbarSlotKind.Gap, TaskbarSlotKind.Clock }, Kinds(renderer.Arrange(scene)));
		Assert.Equal(new[] { TaskbarSlotKind.Start, TaskbarSlotKind.Divider, TaskbarSlotKind.Cluster }, Kinds(renderer.Arrange(scene with { Style = BarStyle.Dock })));
		Assert.Equal(new[] { TaskbarSlotKind.Start, TaskbarSlotKind.Divider, TaskbarSlotKind.Clock }, Kinds(renderer.Arrange(scene with { Style = BarStyle.Minimal })));
		// Opened, nothing unfolds on the bar any more: the tray, quick settings and clock open in the tray flyout.
		Assert.Equal(new[] { TaskbarSlotKind.Start, TaskbarSlotKind.Divider, TaskbarSlotKind.Clock }, Kinds(renderer.Arrange(scene with { Style = BarStyle.Minimal, ClusterOpen = true })));
		Assert.Equal(new[] { TaskbarSlotKind.Start, TaskbarSlotKind.Divider, TaskbarSlotKind.Cluster }, Kinds(renderer.Arrange(scene with { Style = BarStyle.MacOS })));
		Assert.Equal(new[] { TaskbarSlotKind.Start, TaskbarSlotKind.Divider, TaskbarSlotKind.Cluster }, Kinds(renderer.Arrange(scene with { Style = BarStyle.MacOS, ClusterOpen = true })));
		Assert.Equal(54f, TaskbarRenderer.BarHeightFor(BarStyles.Parse("dock")));
		Assert.Equal(46f, TaskbarRenderer.BarHeightFor(BarStyles.Parse("nonsense")));
		Assert.Equal(BarStyle.MacOS, BarStyles.Parse("macos"));
		Assert.Equal("macos", BarStyles.KeyOf(BarStyle.MacOS));
		Assert.Equal(58f, TaskbarRenderer.BarHeightFor(BarStyle.MacOS));
		Assert.Equal(8f, TaskbarRenderer.FloatGapFor(BarStyle.MacOS));
		Assert.Equal(0f, TaskbarRenderer.FloatGapFor(BarStyle.Dock));
		Assert.True(TaskbarRenderer.SameFrame(BarStyle.Grouped, BarStyle.Minimal));
		Assert.False(TaskbarRenderer.SameFrame(BarStyle.Dock, BarStyle.MacOS));
		Assert.False(TaskbarRenderer.SameFrame(BarStyle.Grouped, BarStyle.Dock));
		// The floating bar's body sits the gap above the stage's bottom edge.
		SKRect body = TaskbarRenderer.NotchRect(1000f, 104f, 400f, 1f, 58f, 8f);
		Assert.Equal(38f, body.Top);
		Assert.Equal(96f, body.Bottom);
	}

	[Fact]
	public void TaskbarStyleIsSavedAndDefaultsToGrouped()
	{
		Assert.Equal("grouped", new Settings().TaskbarStyle);
		string json = System.Text.Json.JsonSerializer.Serialize(new Settings { TaskbarStyle = "dock" }, SettingsJsonContext.Default.Settings);
		Assert.Contains("\"TaskbarStyle\": \"dock\"", json);
		Settings? back = System.Text.Json.JsonSerializer.Deserialize(json, SettingsJsonContext.Default.Settings);
		Assert.Equal("dock", back?.TaskbarStyle);
		Settings? old = System.Text.Json.JsonSerializer.Deserialize("{}", SettingsJsonContext.Default.Settings);
		Assert.Equal(BarStyle.Grouped, BarStyles.Parse(old?.TaskbarStyle));
	}

	private static TaskbarSlotKind[] Kinds(TaskbarArrangement layout)
	{
		var kinds = new TaskbarSlotKind[layout.Slots.Count];
		for (int i = 0; i < kinds.Length; i++)
		{
			kinds[i] = layout.Slots[i].Slot.Kind;
		}
		return kinds;
	}

	private static void Shot(string name, TaskbarScene scene, TaskbarSlotKind? hover = null, string? label = null, int nth = 0, bool bright = false)
	{
		Render(Path.Combine(DesignDir, name), scene, hover, label, nth, bright);
	}

	private static void Render(string path, TaskbarScene scene, TaskbarSlotKind? hover, string? label, int nth, bool bright)
	{
		const float scale = 1.5f;
		const float stageWidth = 1280f;
		float barHeight = TaskbarRenderer.BarHeightFor(scene.Style);
		float gap = TaskbarRenderer.FloatGapFor(scene.Style);
		float stageHeight = barHeight + gap + TaskbarRenderer.LabelRoom;
		int w = (int)(stageWidth * scale);
		int h = (int)(stageHeight * scale);
		using SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
		SKCanvas canvas = surface.Canvas;
		using var renderer = new TaskbarRenderer { Theme = Theme.Resolve("black", "white"), Frame = scene.Style };
		TaskbarArrangement layout = renderer.Arrange(scene);
		TaskbarPointer pointer = TaskbarPointer.None;
		if (hover.HasValue)
		{
			int slot = -1;
			for (int i = 0, seen = 0; i < layout.Slots.Count; i++)
			{
				if (layout.Slots[i].Slot.Kind == hover.Value && seen++ == nth)
				{
					slot = i;
					break;
				}
			}
			Assert.True(slot >= 0, $"no {hover} slot in {Path.GetFileName(path)}");
			float content = TaskbarRenderer.ContentLeft(stageWidth, layout, scale);
			pointer = new TaskbarPointer(slot, -1, label, content + layout.Slots[slot].X + layout.Slots[slot].Slot.Width / 2f);
		}
		renderer.Draw(canvas, scale, stageWidth, stageHeight, scene, layout, layout.Width, pointer);
		using SKImage bar = surface.Snapshot();
		// The bar clears its own stage, so it is laid over a wallpaper afterwards; the shot keeps the bar and a margin.
		SKRect notch = TaskbarRenderer.NotchRect(stageWidth, stageHeight, layout.Width, scale, barHeight, gap);
		int left = (int)((notch.Left - 40f) * scale);
		int right = (int)MathF.Ceiling((notch.Right + 40f) * scale);
		int top = 0;
		using SKSurface shot = SKSurface.Create(new SKImageInfo(right - left, h - top, SKColorType.Rgba8888, SKAlphaType.Premul));
		using (var paint = new SKPaint())
		{
			SKColor[] wallpaper = bright
				? new[] { new SKColor(244, 186, 120), new SKColor(226, 120, 150), new SKColor(96, 132, 220) }
				: new[] { new SKColor(28, 44, 86), new SKColor(52, 28, 70) };
			paint.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(right - left, h), wallpaper, SKShaderTileMode.Clamp);
			shot.Canvas.DrawRect(0, 0, right - left, h + 40f * scale, paint);
		}
		shot.Canvas.DrawImage(bar, -left, -top);
		using SKImage image = shot.Snapshot();
		using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
		File.WriteAllBytes(path, data.ToArray());
	}

	private static TaskbarApp App(string key, string name, bool running, bool active, SKColor? colour, Dictionary<string, SKImage> icons)
	{
		if (colour.HasValue)
		{
			icons[key] = Glyph(colour.Value);
		}
		var windows = running ? new List<TaskWindow> { new TaskWindow(1, key, name, active, IsMinimized: false, IsFlashing: false) } : new List<TaskWindow>();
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
