using System;
using System.Collections.Generic;
using System.IO;
using Moku.Core.Media;
using Moku.Core.Widgets;
using Moku.Scene;
using Moku.Services;
using SkiaSharp;
using Xunit;

namespace Moku.Tests;

// Renders 2x crops of the open island with the real IslandRenderer into %TEMP%\moku-design, for design review.
public class IslandDesignShots
{
	private const float Scale = 2f;

	private const float StageWidth = 760f;

	private static readonly string DesignDir = Path.Combine(Path.GetTempPath(), "moku-design");

	[Fact]
	public void RenderIslandStates()
	{
		Directory.CreateDirectory(DesignDir);
		var timer = new PomodoroTimer();

		var controls = new ControlsState(
			Brightness: new BrightnessSnapshot(true, 85),
			Volume: new VolumeSnapshot(0.72f, false),
			NightLight: true, NightLightAvailable: true,
			Bluetooth: true, BluetoothAvailable: true,
			WiFi: true, WiFiAvailable: true,
			FocusAssist: false, FocusAssistAvailable: true,
			Power: new PowerSnapshot(HasBattery: true, Percent: 96, OnAc: true, IsCharging: true),
			PowerMode: "Best Performance",
			BatteryDetail: "96% • Fast Charging",
			Mixer: AudioMixerState.Closed);
		Shot("island_controls.png", CardPanel.Controls, MediaSnapshot.Empty, null, new PanelContent { Controls = controls, Timer = timer });

		var spare = controls with
		{
			Volume = new VolumeSnapshot(0.0f, true),
			FocusAssistAvailable = false,
			Bluetooth = false,
			Power = new PowerSnapshot(HasBattery: false, Percent: 0, OnAc: true, IsCharging: false),
			PowerMode = "Balanced",
			Tiles = new[] { ControlTile.WiFi, ControlTile.Bluetooth, ControlTile.Focus, ControlTile.Mute, ControlTile.Output, ControlTile.Microphone },
			OutputName = "Speakers (Realtek High Definition Audio)",
			Mic = new MicSnapshot(InUse: false, Muted: false, Available: true)
		};
		Shot("island_controls_spare.png", CardPanel.Controls, MediaSnapshot.Empty, null, new PanelContent { Controls = spare, Timer = timer });

		var entries = new List<AudioMixerEntry>
		{
			new AudioMixerEntry("spotify", "Spotify", 0.78f, false, 0.65f, true, false),
			new AudioMixerEntry("discord", "Discord", 0.90f, false, 0.35f, true, false),
			new AudioMixerEntry("chrome", "Google Chrome", 0.50f, false, 0.12f, true, false),
			new AudioMixerEntry("telegram", "Telegram", 0.35f, true, 0.00f, false, false),
			new AudioMixerEntry(AudioMixerLogic.SystemSoundsKey, "System Sounds", 1.00f, false, 0.00f, false, true)
		};
		var mixer = controls with { Mixer = new AudioMixerState(true, entries, 0f, null) };
		Shot("island_mixer.png", CardPanel.Controls, MediaSnapshot.Empty, null, new PanelContent { Controls = mixer, Timer = timer });
		var dragging = controls with { Mixer = new AudioMixerState(true, entries, 0f, "discord") };
		Shot("island_mixer_drag.png", CardPanel.Controls, MediaSnapshot.Empty, null, new PanelContent { Controls = dragging, Timer = timer });

		var media = new MediaSnapshot(
			HasSession: true,
			IsPlaying: true,
			Title: "Starboy (feat. Daft Punk)",
			Artist: "The Weeknd",
			AppId: "Spotify",
			Timeline: new MediaTimeline(TimeSpan.FromSeconds(124), TimeSpan.FromSeconds(230), DateTimeOffset.Now, true, 1.0),
			CanSeek: true,
			CanSkipNext: true,
			CanSkipPrevious: true,
			ArtworkVersion: 1,
			Album: "Starboy");
		using SKImage cover = Cover(new SKColor(230, 40, 80), new SKColor(80, 20, 160));
		Shot("island_media.png", CardPanel.Media, media, cover, new PanelContent { Timer = timer });
		Shot("island_media_more.png", CardPanel.Media, media, cover, new PanelContent { Timer = timer }, expandTabs: true);
		Shot("island_controls_more.png", CardPanel.Controls, MediaSnapshot.Empty, null, new PanelContent { Controls = controls, Timer = timer }, expandTabs: true);

		Assert.True(File.Exists(Path.Combine(DesignDir, "island_controls.png")));
	}

	private static void Shot(string name, CardPanel panel, MediaSnapshot media, SKImage? cover, PanelContent panels, bool expandTabs = false)
	{
		var metrics = IslandMetrics.Default;
		var model = new IslandModel(metrics);
		model.SetMedia(media.HasSession);
		model.SetHovered(true);
		model.SetPanel(panel);
		for (int i = 0; i < 60; i++)
		{
			model.Update(1f / 60f);
		}
		model.SnapToTargets();
		if (expandTabs)
		{
			ExpandTabs(model);
		}

		using var renderer = new IslandRenderer(metrics);
		renderer.Theme = Theme.Resolve("black", "blue");
		renderer.OpenScale = 1f;

		int w = (int)(StageWidth * Scale);
		int h = (int)(320 * Scale);
		using SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
		SKCanvas canvas = surface.Canvas;
		using (var paint = new SKPaint())
		{
			paint.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(w, h), new[] { new SKColor(28, 44, 86), new SKColor(52, 28, 70) }, SKShaderTileMode.Clamp);
			canvas.DrawRect(0, 0, w, h, paint);
		}
		// Two passes so eased values (hover, power-mode thumb) settle.
		for (int pass = 0; pass < 2; pass++)
		{
			renderer.Draw(canvas, Scale, StageWidth, model, media, cover, default, panels, DateTimeOffset.Now, 120.0 + pass);
		}
		SKRect island = renderer.IslandRect(model, StageWidth);
		var crop = SKRectI.Round(new SKRect((island.Left - 16f) * Scale, 0f, (island.Right + 16f) * Scale, MathF.Min(h, (island.Bottom + 16f) * Scale)));
		using SKImage full = surface.Snapshot();
		using SKImage cut = full.Subset(crop);
		using SKData data = cut.Encode(SKEncodedImageFormat.Png, 100);
		using FileStream stream = File.Open(Path.Combine(DesignDir, name), FileMode.Create, FileAccess.Write, FileShare.None);
		data.SaveTo(stream);
	}

	private static void ExpandTabs(IslandModel model)
	{
		model.ToggleTabs();
	}

	private static SKImage Cover(SKColor a, SKColor b)
	{
		using SKSurface surface = SKSurface.Create(new SKImageInfo(240, 240, SKColorType.Rgba8888, SKAlphaType.Premul));
		using var paint = new SKPaint { IsAntialias = true };
		paint.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(240, 240), new[] { a, b }, SKShaderTileMode.Clamp);
		surface.Canvas.DrawRect(0, 0, 240, 240, paint);
		return surface.Snapshot();
	}
}
