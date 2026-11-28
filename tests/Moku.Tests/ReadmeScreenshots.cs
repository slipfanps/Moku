using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Moku.Configuration;
using Moku.Core.Activities;
using Moku.Core.Integrations;
using Moku.Localization;
using Moku.Core.Media;
using Moku.Core.Taskbar;
using Moku.Core.Widgets;
using Moku.Scene;
using Moku.Services;
using Moku.Taskbar;
using SkiaSharp;
using Xunit;

namespace Moku.Tests;

/// <summary>
/// Renders the screenshots in docs/screenshots with the real island, taskbar and Settings code, using made-up
/// demo data only (no real notifications, music, accounts or folders). It does nothing unless MOKU_GEN_SCREENSHOTS=1,
/// so ordinary test runs never rewrite tracked files:
///   $env:MOKU_GEN_SCREENSHOTS='1'; dotnet test tests\Moku.Tests -c Release --filter FullyQualifiedName~ReadmeScreenshots
/// The Settings shots open a real window for a few seconds each, in this test process and with a temporary data folder.
/// </summary>
public class ReadmeScreenshots
{
	private const float IslandScale = 2f;

	private const float IslandStage = 760f;

	private static bool Enabled => Environment.GetEnvironmentVariable("MOKU_GEN_SCREENSHOTS") == "1";

	[Fact]
	public void RenderIslandAndTaskbar()
	{
		if (!Enabled)
		{
			return;
		}
		string dir = OutDir();
		CultureInfo culture = CultureInfo.CurrentCulture;
		CultureInfo uiCulture = CultureInfo.CurrentUICulture;
		CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
		CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
		Loc.Apply("en");
		UseUtcAsLocalTime();
		try
		{
			RenderIsland(dir);
			RenderThemes(dir);
			RenderTaskbars(dir);
			RenderHero(dir);
		}
		finally
		{
			CultureInfo.CurrentCulture = culture;
			CultureInfo.CurrentUICulture = uiCulture;
		}
		Assert.True(File.Exists(Path.Combine(dir, "hero.png")));
	}

	[Fact]
	public void RenderSettingsPages()
	{
		if (!Enabled)
		{
			return;
		}
		string data = Path.Combine(Path.GetTempPath(), "moku-readme-data");
		Directory.CreateDirectory(data);
		Environment.SetEnvironmentVariable("MOKU_DATA_DIR", data);
		// Settings must never read the real data folder: AppPaths has to resolve to the temporary one.
		if (!AppPaths.DataDirectory.StartsWith(data, StringComparison.OrdinalIgnoreCase))
		{
			Assert.Fail("AppPaths was set up before this test; run it on its own (--filter FullyQualifiedName~RenderSettingsPages).");
		}
		Loc.Apply("en");
		UseUtcAsLocalTime();
		string dir = OutDir();
		var settings = new Settings { Language = "en", CustomTaskbar = true, Assistant = Moku.Services.Assistant.AssistantSettings.For("en") };
		var context = new SettingsContext(
			IsPackaged: false,
			NotificationsAllowed: true,
			IsStartupEnabled: () => true,
			SetStartup: on => on,
			MonitorCount: 1,
			HasFpsPermission: () => true,
			IsFpsGroupMember: () => true,
			GrantFpsPermission: () => true,
			License: () => Moku.Core.Store.LicenseState.Full,
			StorePrice: () => "",
			BuyClicked: () => { },
			RateClicked: () => { },
			MediaApps: () => Array.Empty<string>(),
			PrivacyApps: () => Array.Empty<string>(),
			IsVolumeFlyoutHidden: () => false);
		foreach (string page in new[] { "Appearance", "Taskbar", "Widgets", "Assistant" })
		{
			string path = Path.Combine(dir, "settings_" + page.ToLowerInvariant() + ".png");
			File.Delete(path);
			SettingsWindow.StartAt = (page, page);
			SettingsWindow.Show(settings, context, _ => { });
			Thread.Sleep(3500);
			SettingsWindow.SnapshotForBench(path);
			Thread.Sleep(1200);
			SettingsWindow.CloseForBench();
			Thread.Sleep(900);
			// The full-height page is only for design reviews.
			File.Delete(Path.ChangeExtension(path, null) + "_full.png");
		}
		Assert.True(File.Exists(Path.Combine(dir, "settings_appearance.png")));
	}

	// The world-clock widget shows its city's offset from the local time zone, which would tell where the shots were
	// made. For this test process only, the local zone becomes UTC (Windows ignores TZ, so this goes through the cache).
	private static void UseUtcAsLocalTime()
	{
		const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic;
		object? cache = typeof(TimeZoneInfo).GetField("s_cachedData", Hidden | System.Reflection.BindingFlags.Static)?.GetValue(null);
		System.Reflection.FieldInfo? local = cache?.GetType().GetField("_localTimeZone", Hidden | System.Reflection.BindingFlags.Instance);
		if (cache == null || local == null)
		{
			Assert.Fail("Could not set the local time zone to UTC; the screenshots would show this machine's offset.");
		}
		local.SetValue(cache, TimeZoneInfo.Utc);
		Assert.Equal(TimeSpan.Zero, TimeZoneInfo.Local.BaseUtcOffset);
	}

	// The island

	private static MediaSnapshot DemoMedia() => new MediaSnapshot(
		HasSession: true,
		IsPlaying: true,
		Title: "Paper Lanterns",
		Artist: "The Quiet Hours",
		AppId: "Music",
		Timeline: new MediaTimeline(TimeSpan.FromSeconds(98), TimeSpan.FromSeconds(214), DateTimeOffset.Now, true, 1.0),
		CanSeek: true,
		CanSkipNext: true,
		CanSkipPrevious: true,
		ArtworkVersion: 1,
		Album: "Night Market");

	private static ControlsState DemoControls() => new ControlsState(
		Brightness: new BrightnessSnapshot(true, 70),
		Volume: new VolumeSnapshot(0.64f, false),
		NightLight: true, NightLightAvailable: true,
		Bluetooth: true, BluetoothAvailable: true,
		WiFi: true, WiFiAvailable: true,
		FocusAssist: false, FocusAssistAvailable: true,
		Power: new PowerSnapshot(HasBattery: true, Percent: 84, OnAc: true, IsCharging: true),
		PowerMode: "Balanced",
		BatteryDetail: "84% • Charging",
		Mixer: AudioMixerState.Closed);

	private static PanelContent Panels(PomodoroTimer timer, DateTimeOffset now) => new PanelContent
	{
		Shelf = Array.Empty<ShelfItem>(),
		Clipboard = Array.Empty<ClipboardEntry>(),
		Notices = Array.Empty<NoticeEntry>(),
		Events = Array.Empty<CalendarEvent>(),
		Widgets = Array.Empty<WidgetTiles>(),
		Ticker = Array.Empty<Quote>(),
		Tiles = Array.Empty<Tile>(),
		Downloads = Array.Empty<DownloadProgress>(),
		Exports = Array.Empty<ExportProgress>(),
		Timer = timer,
		TimerNow = 0,
		CalendarStatus = "",
		TickerStatus = "",
		OutputName = "Speakers",
		InputName = "Microphone",
		Controls = DemoControls(),
		Reminders = new RemindersState(Array.Empty<Reminder>(), false, now),
		ShelfTabAvailable = true
	};

	private static void RenderIsland(string dir)
	{
		var timer = new PomodoroTimer();
		// Relative stamps ("2 min") are measured against the clock, so the demo items are dated from now.
		DateTimeOffset now = DateTimeOffset.Now;
		using SKImage cover = Cover();
		MediaSnapshot media = DemoMedia();
		PanelContent basic = Panels(timer, now);

		Save(IslandShot(CardPanel.Media, media, cover, basic, "black", "white", hovered: false), dir, "island_compact.png");
		Save(IslandShot(CardPanel.Media, media, cover, basic, "black", "white"), dir, "island_media.png");
		Save(IslandShot(CardPanel.Controls, MediaSnapshot.Empty, null, basic, "black", "blue"), dir, "island_controls.png");

		var entries = new List<AudioMixerEntry>
		{
			new AudioMixerEntry("music", "Music", 0.78f, false, 0.65f, true, false),
			new AudioMixerEntry("browser", "Browser", 0.50f, false, 0.22f, true, false),
			new AudioMixerEntry("call", "Video call", 0.90f, false, 0.35f, true, false),
			new AudioMixerEntry("game", "Game", 0.35f, true, 0.00f, false, false),
			new AudioMixerEntry(AudioMixerLogic.SystemSoundsKey, "System Sounds", 1.00f, false, 0.00f, false, true)
		};
		PanelContent mixer = basic with { Controls = DemoControls() with { Mixer = new AudioMixerState(true, entries, 0f, null) } };
		Save(IslandShot(CardPanel.Controls, MediaSnapshot.Empty, null, mixer, "black", "blue"), dir, "island_mixer.png");

		var notices = new List<NoticeEntry>
		{
			Notice("Messages", "Sam", "Are we still on for 7? I can bring the projector.", NoticeGlyph.Message, now.AddMinutes(-2)),
			Notice("Export done", "Export done", "harbour_final_4k.mp4, 240 MB in 0:17", NoticeGlyph.Media, now.AddMinutes(-9)),
			Notice("Script", "Build main", "142 tests, 38 s, passing", NoticeGlyph.Script, now.AddMinutes(-21)),
			Notice("From your phone", "From your phone", "IMG_2041.jpg is on the shelf", NoticeGlyph.Phone, now.AddMinutes(-35))
		};
		Save(IslandShot(CardPanel.Notifications, MediaSnapshot.Empty, null, basic with { Notices = notices }, "black", "white"), dir, "island_notifications.png");

		var clips = new List<ClipboardEntry>
		{
			Clip("The build is green: 142 tests, 38 s. Ship it after lunch.", now.AddMinutes(-1)),
			Clip("https://example.com/download", now.AddMinutes(-4)),
			Clip("git switch -c island-reminders", now.AddMinutes(-12)),
			Clip("#FF2D55", now.AddMinutes(-30)),
			Clip("docs/island-notes.md", now.AddHours(-2))
		};
		Save(IslandShot(CardPanel.Clipboard, MediaSnapshot.Empty, null, basic with { Clipboard = clips, ClipboardCurrent = clips[0].Text }, "black", "white"), dir, "island_clipboard.png");

		string shelfDir = Path.Combine(Path.GetTempPath(), "moku-readme-shelf");
		var shelf = new List<ShelfItem>();
		foreach (string name in new[] { "Launch film.mp4", "Night drive.mp3", "Invoice October.pdf", "Brand kit.zip", "Holiday photos" })
		{
			string ext = Path.GetExtension(name);
			shelf.Add(new ShelfItem(Path.Combine(shelfDir, name), Path.GetFileNameWithoutExtension(name), ext, ext.Length == 0));
		}
		Save(IslandShot(CardPanel.Shelf, MediaSnapshot.Empty, null, basic with { Shelf = shelf }, "black", "white", setup: m => m.SetShelfRows(1)), dir, "island_shelf.png");

		var weather = new WeatherSnapshot("Lisbon", 17.0, 19.0, 12.0, WeatherIcon.PartlyCloudy, false, now, Code: 2);
		var events = new List<CalendarEvent>
		{
			new CalendarEvent("Design review", now.AddMinutes(50), now.AddMinutes(95), false)
		};
		// No world clock: its second city shows the offset from this machine's time zone.
		var widgets = new[] { WidgetTiles.Date, WidgetTiles.Weather, WidgetTiles.Timer, WidgetTiles.Battery };
		PanelContent widgetPanels = basic with { Widgets = widgets, Weather = weather, Events = events };
		Save(IslandShot(CardPanel.Widgets, MediaSnapshot.Empty, null, widgetPanels, "black", "white", setup: m => m.SetWidgetRows(WidgetLayout.Rows(widgets))), dir, "island_widgets.png");
	}

	// The quick-controls card in every surface, each with its matching accent, laid out on one wallpaper.
	private static void RenderThemes(string dir)
	{
		const float scale = 1.5f;
		const int columns = 2;
		const float label = 44f;
		var timer = new PomodoroTimer();
		PanelContent panels = Panels(timer, DateTimeOffset.Now);
		(string Surface, string Accent, string Label)[] themes =
		{
			("black", "white", "Black"),
			("pureblack", "blue", "OLED"),
			("graphite", "orange", "Graphite"),
			("glass", "teal", "Glass"),
			("lavender", "lilac", "Lavender"),
			("peach", "peach", "Peach"),
			("sakura", "sakura", "Sakura"),
			("candyglass", "blush", "Pink glass")
		};
		IslandModel model = OpenModel(CardPanel.Controls, MediaSnapshot.Empty, null);
		SKRect island;
		using (var probe = new IslandRenderer(IslandMetrics.Default))
		{
			island = probe.IslandRect(model, IslandStage);
		}
		float cellW = island.Width + 48f;
		float cellH = island.Bottom + 16f + label;
		int rows = (themes.Length + columns - 1) / columns;
		int w = (int)(cellW * columns * scale);
		int h = (int)((cellH * rows + 16f) * scale);
		using SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
		SKCanvas canvas = surface.Canvas;
		Wallpaper(canvas, w, h);
		using SKTypeface? face = SKTypeface.FromFile(Path.Combine(RepoRoot(), "assets", "fonts", "Inter-Medium.ttf"));
		using var font = new SKFont(face ?? SKTypeface.Default, 17f * scale);
		using var text = new SKPaint { IsAntialias = true, Color = SKColors.White.WithAlpha(225) };
		for (int i = 0; i < themes.Length; i++)
		{
			int col = i % columns;
			int row = i / columns;
			float centre = (col + 0.5f) * cellW;
			float top = 16f + row * cellH;
			canvas.Save();
			canvas.Translate((centre - island.MidX) * scale, top * scale);
			using (var renderer = new IslandRenderer(IslandMetrics.Default))
			{
				renderer.Theme = Theme.Resolve(themes[i].Surface, themes[i].Accent);
				renderer.OpenScale = 1f;
				for (int pass = 0; pass < 3; pass++)
				{
					renderer.Draw(canvas, scale, IslandStage, model, MediaSnapshot.Empty, null, default, panels, DateTimeOffset.Now, 120.0 + pass * 0.5);
				}
			}
			canvas.Restore();
			float tw = font.MeasureText(themes[i].Label);
			canvas.DrawText(themes[i].Label, centre * scale - tw / 2f, (top + island.Bottom + 30f) * scale, font, text);
		}
		using SKImage grid = surface.Snapshot();
		WritePng(grid, Path.Combine(dir, "themes.png"));
	}

	private static IslandModel OpenModel(CardPanel panel, MediaSnapshot media, Action<IslandModel>? setup, bool hovered = true)
	{
		var model = new IslandModel(IslandMetrics.Default);
		model.SetMedia(media.HasSession);
		setup?.Invoke(model);
		model.SetHovered(hovered);
		if (hovered)
		{
			model.SetPanel(panel);
		}
		for (int i = 0; i < 90; i++)
		{
			model.Update(1f / 60f);
		}
		model.SnapToTargets();
		return model;
	}

	private static SKImage IslandShot(CardPanel panel, MediaSnapshot media, SKImage? cover, PanelContent panels, string surfaceKey, string accent, bool hovered = true, Action<IslandModel>? setup = null)
	{
		var metrics = IslandMetrics.Default;
		IslandModel model = OpenModel(panel, media, setup, hovered);

		using var renderer = new IslandRenderer(metrics);
		renderer.Theme = Theme.Resolve(surfaceKey, accent);
		renderer.OpenScale = 1f;

		int w = (int)(IslandStage * IslandScale);
		int h = (int)(420 * IslandScale);
		using SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
		SKCanvas canvas = surface.Canvas;
		Wallpaper(canvas, w, h);
		for (int pass = 0; pass < 3; pass++)
		{
			renderer.Draw(canvas, IslandScale, IslandStage, model, media, cover, default, panels, DateTimeOffset.Now, 120.0 + pass * 0.5);
		}
		SKRect island = renderer.IslandRect(model, IslandStage);
		float margin = hovered ? 24f : 120f;
		float bottom = hovered ? island.Bottom + 24f : island.Bottom + 30f;
		var crop = SKRectI.Round(new SKRect((island.Left - margin) * IslandScale, 0f, (island.Right + margin) * IslandScale, MathF.Min(h, bottom * IslandScale)));
		using SKImage full = surface.Snapshot();
		return full.Subset(crop);
	}

	private static NoticeEntry Notice(string app, string title, string body, NoticeGlyph glyph, DateTimeOffset at) =>
		new NoticeEntry(new NotificationItem(0u, app, "", title, body, null, glyph), at, null);

	private static ClipboardEntry Clip(string text, DateTimeOffset at) => new ClipboardEntry(text, text, at);

	// The taskbar

	private static void RenderTaskbars(string dir)
	{
		var icons = new Dictionary<string, SKImage>();
		var tray = new List<TrayIconState>
		{
			new TrayIconState("cloud", "Cloud sync", Glyph(new SKColor(10, 132, 255), new SKColor(90, 200, 250), "", 36), Shown: true),
			new TrayIconState("chat", "Chat", Glyph(new SKColor(48, 209, 88), new SKColor(0, 150, 110), "", 36), Shown: true),
			new TrayIconState("gpu", "Graphics", Glyph(new SKColor(120, 120, 128), new SKColor(60, 60, 66), "", 36), Shown: true),
			new TrayIconState("bt", "Bluetooth", Glyph(new SKColor(0, 122, 255), new SKColor(0, 80, 200), "", 36), Shown: false)
		};
		try
		{
			List<TaskbarApp> apps = DemoApps(icons);
			var quick = new QuickStatus(new NetworkSnapshot(NetworkKind.Wifi, 4), 0.62f, Muted: false, HasBattery: true, 84, Charging: false);
			var now = new DateTime(2026, 11, 24, 19, 40, 0);
			var grouped = new TaskbarScene(apps, icons, tray, TrayExpanded: false, quick, TaskbarExtras.None, now, _ => false) { Style = BarStyle.Grouped };
			using SKImage art = Cover(64);
			var busy = grouped with { Extras = new TaskbarExtras(HasMusic: true, Playing: true, art, "24:13") };
			SaveBar(dir, "taskbar_grouped.png", busy, bright: false);
			SaveBar(dir, "taskbar_dock.png", grouped with { Style = BarStyle.Dock }, bright: false);
			SaveBar(dir, "taskbar_minimal.png", grouped with { Style = BarStyle.Minimal }, bright: false);
			SaveBar(dir, "taskbar_floating.png", grouped with { Style = BarStyle.MacOS }, bright: true);
		}
		finally
		{
			foreach (SKImage icon in icons.Values)
			{
				icon.Dispose();
			}
			foreach (TrayIconState t in tray)
			{
				t.Icon?.Dispose();
			}
		}
	}

	private static List<TaskbarApp> DemoApps(Dictionary<string, SKImage> icons)
	{
		return new List<TaskbarApp>
		{
			DemoApp("files", "Files", running: true, active: false, new SKColor(255, 204, 0), new SKColor(255, 149, 0), "F", icons),
			DemoApp("browser", "Browser", running: true, active: true, new SKColor(90, 200, 250), new SKColor(0, 122, 255), "B", icons),
			DemoApp("messages", "Messages", running: true, active: false, new SKColor(52, 199, 89), new SKColor(0, 160, 120), "M", icons),
			DemoApp("code", "Code editor", running: false, active: false, new SKColor(94, 92, 230), new SKColor(50, 50, 160), "C", icons),
			DemoApp("music", "Music", running: true, active: false, new SKColor(255, 55, 95), new SKColor(200, 30, 120), "♪", icons),
			DemoApp("photos", "Photos", running: false, active: false, new SKColor(255, 159, 10), new SKColor(255, 69, 58), "P", icons),
			DemoApp("notes", "Notes", running: false, active: false, new SKColor(255, 214, 10), new SKColor(220, 170, 0), "N", icons)
		};
	}

	private static TaskbarApp DemoApp(string key, string name, bool running, bool active, SKColor top, SKColor bottom, string mark, Dictionary<string, SKImage> icons)
	{
		icons[key] = Glyph(top, bottom, mark, 64);
		var windows = running ? new List<TaskWindow> { new TaskWindow(1, key, name, active, IsMinimized: false, IsFlashing: false) } : new List<TaskWindow>();
		return new TaskbarApp(key, name, null, windows, IsPinned: true);
	}

	private static void SaveBar(string dir, string name, TaskbarScene scene, bool bright)
	{
		using SKImage image = BarShot(scene, bright, 1.5f, out _);
		WritePng(image, Path.Combine(dir, name));
	}

	// The bar on its own stage, laid over a wallpaper with a margin around it.
	private static SKImage BarShot(TaskbarScene scene, bool bright, float scale, out SKRect notch)
	{
		const float stageWidth = 1280f;
		float barHeight = TaskbarRenderer.BarHeightFor(scene.Style);
		float gap = TaskbarRenderer.FloatGapFor(scene.Style);
		float stageHeight = barHeight + gap + TaskbarRenderer.LabelRoom;
		int w = (int)(stageWidth * scale);
		int h = (int)(stageHeight * scale);
		using SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
		using var renderer = new TaskbarRenderer { Theme = Theme.Resolve("black", "white"), Frame = scene.Style };
		TaskbarArrangement layout = renderer.Arrange(scene);
		renderer.Draw(surface.Canvas, scale, stageWidth, stageHeight, scene, layout, layout.Width, TaskbarPointer.None);
		using SKImage bar = surface.Snapshot();
		notch = TaskbarRenderer.NotchRect(stageWidth, stageHeight, layout.Width, scale, barHeight, gap);
		int top = (int)((stageHeight - barHeight - gap - 28f) * scale);
		int left = (int)((notch.Left - 40f) * scale);
		int right = (int)MathF.Ceiling((notch.Right + 40f) * scale);
		using SKSurface shot = SKSurface.Create(new SKImageInfo(right - left, h - top, SKColorType.Rgba8888, SKAlphaType.Premul));
		if (bright)
		{
			BrightWallpaper(shot.Canvas, right - left, h - top);
		}
		else
		{
			Wallpaper(shot.Canvas, right - left, h - top);
		}
		shot.Canvas.DrawImage(bar, -left, -top);
		return shot.Snapshot();
	}

	// A desktop: the island open on music at the top, the floating Dock at the bottom.
	private static void RenderHero(string dir)
	{
		const float scale = 1.5f;
		const float stageW = 1280f;
		const float stageH = 720f;
		int w = (int)(stageW * scale);
		int h = (int)(stageH * scale);
		var timer = new PomodoroTimer();
		DateTimeOffset now = new DateTimeOffset(2026, 11, 24, 19, 40, 0, TimeSpan.Zero);
		using SKImage cover = Cover();
		MediaSnapshot media = DemoMedia();
		var icons = new Dictionary<string, SKImage>();
		try
		{
			using SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
			SKCanvas canvas = surface.Canvas;
			BrightWallpaper(canvas, w, h);

			var model = new IslandModel(IslandMetrics.Default);
			model.SetMedia(true);
			model.SetHovered(true);
			model.SetPanel(CardPanel.Media);
			for (int i = 0; i < 90; i++)
			{
				model.Update(1f / 60f);
			}
			model.SnapToTargets();
			using (var island = new IslandRenderer(IslandMetrics.Default))
			{
				island.Theme = Theme.Resolve("black", "white");
				island.OpenScale = 1f;
				for (int pass = 0; pass < 3; pass++)
				{
					island.Draw(canvas, scale, stageW, model, media, cover, default, Panels(timer, now), DateTimeOffset.Now, 120.0 + pass * 0.5);
				}
			}

			var quick = new QuickStatus(new NetworkSnapshot(NetworkKind.Wifi, 4), 0.62f, Muted: false, HasBattery: true, 84, Charging: false);
			var scene = new TaskbarScene(DemoApps(icons), icons, new List<TrayIconState>(), TrayExpanded: false, quick, TaskbarExtras.None, new DateTime(2026, 11, 24, 19, 40, 0), _ => false) { Style = BarStyle.MacOS };
			float barHeight = TaskbarRenderer.BarHeightFor(scene.Style);
			float gap = TaskbarRenderer.FloatGapFor(scene.Style);
			float barStageH = barHeight + gap + TaskbarRenderer.LabelRoom;
			using (SKSurface barSurface = SKSurface.Create(new SKImageInfo(w, (int)(barStageH * scale), SKColorType.Rgba8888, SKAlphaType.Premul)))
			using (var bar = new TaskbarRenderer { Theme = Theme.Resolve("black", "white"), Frame = scene.Style })
			{
				TaskbarArrangement layout = bar.Arrange(scene);
				bar.Draw(barSurface.Canvas, scale, stageW, barStageH, scene, layout, layout.Width, TaskbarPointer.None);
				using SKImage barImage = barSurface.Snapshot();
				canvas.DrawImage(barImage, 0, h - barImage.Height);
			}
			using SKImage hero = surface.Snapshot();
			WritePng(hero, Path.Combine(dir, "hero.png"));
		}
		finally
		{
			foreach (SKImage icon in icons.Values)
			{
				icon.Dispose();
			}
		}
	}

	// Art and output

	private static void Wallpaper(SKCanvas canvas, int w, int h)
	{
		using var paint = new SKPaint { IsAntialias = true };
		paint.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(w, h), new[] { new SKColor(24, 36, 74), new SKColor(46, 26, 66) }, SKShaderTileMode.Clamp);
		canvas.DrawRect(0, 0, w, h, paint);
		paint.Shader = SKShader.CreateRadialGradient(new SKPoint(w * 0.15f, h * 0.1f), Math.Max(w, h) * 0.6f, new[] { new SKColor(40, 120, 160, 90), new SKColor(40, 120, 160, 0) }, SKShaderTileMode.Clamp);
		canvas.DrawRect(0, 0, w, h, paint);
		paint.Shader = SKShader.CreateRadialGradient(new SKPoint(w * 0.9f, h * 0.95f), Math.Max(w, h) * 0.55f, new[] { new SKColor(190, 70, 120, 70), new SKColor(190, 70, 120, 0) }, SKShaderTileMode.Clamp);
		canvas.DrawRect(0, 0, w, h, paint);
	}

	private static void BrightWallpaper(SKCanvas canvas, int w, int h)
	{
		using var paint = new SKPaint { IsAntialias = true };
		paint.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(w, h), new[] { new SKColor(250, 196, 138), new SKColor(228, 126, 156), new SKColor(104, 128, 222) }, SKShaderTileMode.Clamp);
		canvas.DrawRect(0, 0, w, h, paint);
		paint.Shader = SKShader.CreateRadialGradient(new SKPoint(w * 0.8f, h * 0.2f), Math.Max(w, h) * 0.5f, new[] { new SKColor(255, 236, 200, 110), new SKColor(255, 236, 200, 0) }, SKShaderTileMode.Clamp);
		canvas.DrawRect(0, 0, w, h, paint);
	}

	private static SKImage Cover(int size = 240)
	{
		using SKSurface surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));
		SKCanvas c = surface.Canvas;
		using var paint = new SKPaint { IsAntialias = true };
		paint.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(size, size), new[] { new SKColor(255, 149, 0), new SKColor(255, 55, 95), new SKColor(120, 40, 170) }, SKShaderTileMode.Clamp);
		c.DrawRect(0, 0, size, size, paint);
		paint.Shader = null;
		paint.Color = new SKColor(255, 240, 210, 230);
		c.DrawCircle(size * 0.66f, size * 0.38f, size * 0.16f, paint);
		paint.Color = new SKColor(40, 16, 60, 150);
		using var hills = new SKPath();
		hills.MoveTo(0, size * 0.78f);
		hills.QuadTo(size * 0.3f, size * 0.6f, size * 0.55f, size * 0.74f);
		hills.QuadTo(size * 0.8f, size * 0.86f, size, size * 0.7f);
		hills.LineTo(size, size);
		hills.LineTo(0, size);
		hills.Close();
		c.DrawPath(hills, paint);
		return surface.Snapshot();
	}

	private static SKImage Glyph(SKColor top, SKColor bottom, string mark, int size)
	{
		using SKSurface surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));
		SKCanvas c = surface.Canvas;
		c.Clear(SKColors.Transparent);
		using var paint = new SKPaint { IsAntialias = true };
		paint.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, size), new[] { top, bottom }, SKShaderTileMode.Clamp);
		c.DrawRoundRect(new SKRect(size * 0.06f, size * 0.06f, size * 0.94f, size * 0.94f), size * 0.24f, size * 0.24f, paint);
		paint.Shader = null;
		if (mark.Length > 0)
		{
			using SKTypeface? face = SKTypeface.FromFile(Path.Combine(RepoRoot(), "assets", "fonts", "Inter-Bold.ttf"));
			using var font = new SKFont(mark == "♪" ? SKTypeface.FromFamilyName("Segoe UI Symbol") : face ?? SKTypeface.Default, size * 0.5f);
			paint.Color = SKColors.White.WithAlpha(235);
			font.MeasureText(mark, out SKRect bounds);
			c.DrawText(mark, size / 2f - bounds.MidX, size / 2f - bounds.MidY, font, paint);
		}
		else
		{
			paint.Color = SKColors.White.WithAlpha(220);
			c.DrawCircle(size / 2f, size / 2f, size * 0.18f, paint);
		}
		return surface.Snapshot();
	}

	private static void Save(SKImage image, string dir, string name)
	{
		using (image)
		{
			WritePng(image, Path.Combine(dir, name));
		}
	}

	private static void WritePng(SKImage image, string path)
	{
		using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
		File.WriteAllBytes(path, data.ToArray());
	}

	private static string OutDir()
	{
		string dir = Path.Combine(RepoRoot(), "docs", "screenshots");
		Directory.CreateDirectory(dir);
		return dir;
	}

	private static string RepoRoot()
	{
		foreach (string start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
		{
			for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
			{
				if (File.Exists(Path.Combine(dir.FullName, "Moku.sln")))
				{
					return dir.FullName;
				}
			}
		}
		throw new InvalidOperationException("Moku.sln not found above the test folder.");
	}
}
