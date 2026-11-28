using System;
using System.Collections.Generic;
using System.IO;
using Moku.Core.Activities;
using Moku.Core.Integrations;
using Moku.Core.Media;
using Moku.Core.Widgets;
using Moku.Scene;
using Moku.Services;
using SkiaSharp;
using Xunit;

namespace Moku.Tests;

// Renders the sensor indicator (the pixel beside the resting pill, its hover capsule, and the line in the
// open card) at 2x into %TEMP%\moku-design, for design review; there is no --demo for it.
public class IslandSensorPixelShots
{
	private const float Scale = 2f;

	private const float StageWidth = 760f;

	private static readonly string DesignDir = Path.Combine(Path.GetTempPath(), "moku-design");

	private static readonly SensorUse[] Zoom =
	{
		new SensorUse(Sensor.Camera, "C:\\Program Files\\Zoom\\bin\\Zoom.exe"),
		new SensorUse(Sensor.Microphone, "C:\\Program Files\\Zoom\\bin\\Zoom.exe")
	};

	[Fact]
	public void RenderSensorPixel()
	{
		Directory.CreateDirectory(DesignDir);
		var panels = new PanelContent { Timer = new PomodoroTimer(), Privacy = new PrivacySnapshot(Microphone: true, Camera: true, Screen: false), PrivacyApps = Zoom };
		using (var renderer = Renderer())
		{
			IslandModel model = Settled(null);
			SKRect pixel = Draw(renderer, model, panels, null, "island_after_sensor_pixel.png");
			Assert.True(pixel.Right < renderer.IslandRect(model, StageWidth).Left, "the pixel sits outside the pill, on its left");
			Draw(renderer, model, panels, new SKPoint(pixel.MidX, pixel.MidY), "island_after_sensor_pixel_hover.png");
		}
		var mic = panels with { Privacy = new PrivacySnapshot(Microphone: true, Camera: false, Screen: false), PrivacyApps = new[] { new SensorUse(Sensor.Microphone, "C:\\Apps\\Telegram\\Telegram.exe") } };
		using (var renderer = Renderer())
		{
			Draw(renderer, Settled(null), mic, null, "island_after_sensor_pixel_mic.png");
		}
		var controls = new ControlsState(new BrightnessSnapshot(true, 70), new VolumeSnapshot(0.5f, false), false, true, true, true, true, true, false, true, new PowerSnapshot(HasBattery: false, Percent: 0, OnAc: true, IsCharging: false), "Balanced", "", Mixer: AudioMixerState.Closed);
		using (var renderer = Renderer())
		{
			Draw(renderer, Settled(CardPanel.Controls), panels with { Controls = controls }, null, "island_after_sensor_card.png");
		}
	}

	// The Tiles tab, flat (its --demo does not open the card on every run): white 7% tiles, a 6-dip state
	// dot and the value in the state's colour.
	[Fact]
	public void RenderFlatTiles()
	{
		Directory.CreateDirectory(DesignDir);
		DateTimeOffset now = DateTimeOffset.Now;
		Tile[] tiles =
		{
			new Tile("ci", "main", "passing", "142 tests, 38 s", null, TileState.Good, now, now.AddHours(1)),
			new Tile("deploy", "Deploy", "73%", "prod, eu-west", 0.73f, TileState.Neutral, now, now.AddHours(1)),
			new Tile("errors", "Errors 5xx", "0.4%", "last 5 min", null, TileState.Warn, now, now.AddHours(1)),
			new Tile("queue", "Render queue", "12", "oldest 4 min", null, TileState.Bad, now, now.AddHours(1))
		};
		var model = new IslandModel(IslandMetrics.Default);
		model.SetTiles(true);
		model.SetHovered(true);
		model.SetPanel(CardPanel.Tiles);
		using var renderer = Renderer();
		var panels = new PanelContent { Timer = new PomodoroTimer(), Tiles = tiles };
		// Let the card size itself to its rows (the renderer reports the content height every frame).
		for (int i = 0; i < 4; i++)
		{
			for (int f = 0; f < 60; f++)
			{
				model.Update(1f / 60f);
			}
			model.SnapToTargets();
			Draw(renderer, model, panels, null, "island_after_tiles_offscreen.png");
		}
		Assert.True(model.PanelHeight(CardPanel.Tiles) <= IslandMetrics.Default.TilesHeight);
	}

	// Notification pop-ups with long text: one-line title, two body lines at most, never under the icon
	// or past the edge, and the pop-up as tall as its text.
	[Fact]
	public void RenderLongNotices()
	{
		Directory.CreateDirectory(DesignDir);
		var notices = new (string Name, NotificationItem Item)[]
		{
			("screenshot", new NotificationItem(0u, "Moku", "", "Снимок экрана сохранён", "Папка «Pictures\\Screenshots». Перетащите снимок на полку, чтобы отправить его на телефон, или нажмите, чтобы открыть.", null, NoticeGlyph.Media)),
			("telegram", new NotificationItem(0u, "Telegram Desktop — рабочий чат дизайн-команды", "", "Анна Смирнова в «Дизайн острова, финальный обзор перед релизом»", "Посмотрела новые карточки: шрифт стал ровнее, а подписи под вкладками читаются. Осталось поправить отступы у таймера и проверить тёмную тему на светлых обоях.", null, NoticeGlyph.Message)),
			("tip", new NotificationItem(0u, "Moku", "", "Tip", "Hover the island to open it.", null, NoticeGlyph.None))
		};
		foreach (var (name, item) in notices)
		{
			var model = new IslandModel(IslandMetrics.Default);
			model.SetHud(active: true, HudKind.Notification);
			using var renderer = Renderer();
			var hud = new HudContent(HudKind.Notification, default, default, default, default, item);
			var panels = new PanelContent { Timer = new PomodoroTimer() };
			for (int i = 0; i < 3; i++)
			{
				for (int f = 0; f < 60; f++)
				{
					model.Update(1f / 60f);
				}
				model.SnapToTargets();
				DrawHud(renderer, model, panels, hud, "island_after_notice_" + name + ".png");
			}
			Assert.InRange(model.Height, IslandMetrics.Default.NotificationHeight - 8f, IslandMetrics.Default.NotificationHeight + 24f);
		}
	}

	private static void DrawHud(IslandRenderer renderer, IslandModel model, PanelContent panels, HudContent hud, string name)
	{
		int w = (int)(StageWidth * Scale);
		int h = (int)(200 * Scale);
		using SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
		SKCanvas canvas = surface.Canvas;
		for (int pass = 0; pass < 4; pass++)
		{
			canvas.Clear(new SKColor(46, 52, 64));
			renderer.Draw(canvas, Scale, StageWidth, model, MediaSnapshot.Empty, null, hud, panels, DateTimeOffset.Now, 120.0 + pass * 0.05);
		}
		SKRect island = renderer.IslandRect(model, StageWidth);
		var crop = SKRectI.Round(new SKRect((island.Left - 20f) * Scale, 0f, (island.Right + 20f) * Scale, MathF.Min(h, (island.Bottom + 20f) * Scale)));
		using SKImage full = surface.Snapshot();
		using SKImage cut = full.Subset(crop);
		using SKData data = cut.Encode(SKEncodedImageFormat.Png, 100);
		using FileStream stream = File.Open(Path.Combine(DesignDir, name), FileMode.Create, FileAccess.Write, FileShare.None);
		data.SaveTo(stream);
	}

	private static IslandRenderer Renderer()
	{
		var renderer = new IslandRenderer(IslandMetrics.Default);
		renderer.Theme = Theme.Resolve("black", "white");
		renderer.OpenScale = 1f;
		return renderer;
	}

	private static IslandModel Settled(CardPanel? panel)
	{
		var model = new IslandModel(IslandMetrics.Default);
		if (panel.HasValue)
		{
			model.SetHovered(true);
			model.SetPanel(panel.GetValueOrDefault());
		}
		for (int i = 0; i < 60; i++)
		{
			model.Update(1f / 60f);
		}
		model.SnapToTargets();
		return model;
	}

	private static SKRect Draw(IslandRenderer renderer, IslandModel model, PanelContent panels, SKPoint? pointer, string name)
	{
		int w = (int)(StageWidth * Scale);
		int h = (int)(320 * Scale);
		using SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
		SKCanvas canvas = surface.Canvas;
		renderer.Pointer = pointer;
		// Enough frames for the pixel's appear animation and the hover capsule to settle.
		for (int pass = 0; pass < 40; pass++)
		{
			canvas.Clear(new SKColor(46, 52, 64));
			renderer.Draw(canvas, Scale, StageWidth, model, MediaSnapshot.Empty, null, default, panels, DateTimeOffset.Now, 120.0 + pass * 0.05);
		}
		SKRect island = renderer.IslandRect(model, StageWidth);
		var crop = SKRectI.Round(new SKRect((island.Left - 60f) * Scale, 0f, (island.Right + 60f) * Scale, MathF.Min(h, (island.Bottom + 50f) * Scale)));
		using SKImage full = surface.Snapshot();
		using SKImage cut = full.Subset(crop);
		using SKData data = cut.Encode(SKEncodedImageFormat.Png, 100);
		using (FileStream stream = File.Open(Path.Combine(DesignDir, name), FileMode.Create, FileAccess.Write, FileShare.None))
		{
			data.SaveTo(stream);
		}
		return renderer.PrivacyPixelRect(island);
	}
}
