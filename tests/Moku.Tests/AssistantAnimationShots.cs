using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Moku.Core.Media;
using Moku.Core.Motion;
using Moku.Core.Widgets;
using Moku.Scene;
using Moku.Services;
using Moku.Services.Assistant;
using SkiaSharp;
using Xunit;

namespace Moku.Tests;

/// <summary>
/// The five Moku looks in every state, drawn by the real IslandRenderer at 2× into
/// %TEMP%\claude\moku-anim (one strip per look), plus the per-frame cost of the assistant (the island
/// with Moku minus the same island idle). Runs only with MOKU_ANIM_SHOTS=1; it needs no app instance.
/// </summary>
public class AssistantAnimationShots
{
	private const float Scale = 2f;

	private const float StageWidth = 760f;

	private static readonly string OutDir = Path.Combine(Path.GetTempPath(), "claude", "moku-anim");

	private static readonly string LongAnswer = "Небо голубое, потому что воздух рассеивает короткие волны сильнее длинных. Синий свет рассеивается примерно в пять раз сильнее красного и приходит к нам со всех сторон неба. На закате путь света через атмосферу длиннее, синий успевает рассеяться по дороге, и остаются оранжевые и красные тона. А ещё наши глаза чувствительнее к синему, чем к фиолетовому, поэтому небо кажется именно голубым, а не фиолетовым. Вот такая физика за окном.";

	private sealed record Pose(string Name, AssistantView View, float Level, bool Hover = false, bool Reduce = false);

	[Fact]
	public void RenderLooksAndMeasure()
	{
		if (Environment.GetEnvironmentVariable("MOKU_ANIM_SHOTS") != "1")
		{
			return;
		}
		Directory.CreateDirectory(OutDir);
		StringBuilder report = new StringBuilder();
		foreach (string look in AssistantSettings.Looks)
		{
			Pose[] poses = Poses(look);
			SKImage[] shots = new SKImage[poses.Length];
			int total = 0;
			for (int i = 0; i < poses.Length; i++)
			{
				shots[i] = Shot(poses[i], out double ms, out double idleMs);
				total += shots[i].Height;
				report.AppendLine($"{look,-10} {poses[i].Name,-22} {ms:0.000} ms/frame (idle island {idleMs:0.000}, Moku ≈ {Math.Max(0, ms - idleMs):0.000})");
			}
			using (SKSurface strip = SKSurface.Create(new SKImageInfo((int)(540 * Scale), total, SKColorType.Rgba8888, SKAlphaType.Premul)))
			{
				strip.Canvas.Clear(new SKColor(30, 34, 52));
				int y = 0;
				foreach (SKImage shot in shots)
				{
					strip.Canvas.DrawImage(shot, 0f, y);
					y += shot.Height;
					shot.Dispose();
				}
				using SKImage image = strip.Snapshot();
				using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
				File.WriteAllBytes(Path.Combine(OutDir, look + ".png"), data.ToArray());
			}
		}
		File.WriteAllText(Path.Combine(OutDir, "frame-cost.txt"), report.ToString());
	}

	private static Pose[] Poses(string look)
	{
		double now = AssistantHub.Now;
		AssistantView listen = new AssistantView(AssistantPhase.Listening, now - 2.0, "", "", "local", LlmProviders.LocalTint, look);
		AssistantView heard = listen with { Transcript = "Сделай потише и поставь фокус на двадцать пять минут" };
		AssistantView think = heard with { Phase = AssistantPhase.Thinking, PhaseAt = now - 1.3, Provider = "anthropic", Tint = LlmProviders.TintOf("anthropic") };
		AssistantView answer = think with { Phase = AssistantPhase.Answering, PhaseAt = now - 1.0, Answer = "Громкость 30%. Фокус на 25 минут запущен — скажу, когда пора отдохнуть.", Speaking = true };
		return new Pose[11]
		{
			new Pose("waiting", listen, 0f),
			new Pose("hearing", heard, 0.7f),
			new Pose("thinking", think, 0f),
			new Pose("thinking reduced", think, 0f, Reduce: true),
			new Pose("speaking", answer, 0.6f),
			new Pose("done", answer with { Speaking = false, DoneAt = now - 0.15 }, 0f),
			new Pose("error", answer with { Speaking = false, Error = true, ErrorAt = now - 0.25, CanRetry = true, Answer = "Claude: сеть недоступна. Проверьте подключение и попробуйте ещё раз." }, 0f),
			new Pose("long + More", answer with { Speaking = false, Answer = LongAnswer, DoneAt = now - 5.0 }, 0f),
			new Pose("expanded", answer with { Speaking = false, Answer = LongAnswer, Expanded = true, DoneAt = now - 5.0 }, 0f),
			new Pose("hover actions", answer with { Speaking = false, DoneAt = now - 5.0 }, 0f, Hover: true),
			new Pose("follow-up", answer with { Phase = AssistantPhase.FollowUp, Speaking = false, DoneAt = now - 5.0, FollowUntil = now + 3.0 }, 0f)
		};
	}

	private static SKImage Shot(Pose pose, out double ms, out double idleMs)
	{
		IslandMetrics metrics = IslandMetrics.Default;
		AssistantHub.View = pose.View;
		AssistantHub.Level = () => pose.Level;
		IslandModel model = new IslandModel(metrics);
		model.SetActivity(LiveActivity.Assistant);
		AssistantView view = pose.View;
		bool card = (view.Phase == AssistantPhase.Answering || view.Phase == AssistantPhase.FollowUp) && view.Answer.Length > 0;
		using IslandRenderer renderer = new IslandRenderer(metrics);
		renderer.Theme = Theme.Resolve("black", "white");
		renderer.OpenScale = 1f;
		renderer.ReduceMotion = pose.Reduce;
		float height;
		float width;
		if (card)
		{
			width = metrics.ExpandedWidth;
			(int Shown, int Total) layout = renderer.AssistantAnswerLayout(view.Answer, width, view.Lines, view.Expanded, 14);
			height = IslandRenderer.AssistantCardHeight(layout.Shown, !view.Expanded && layout.Total > layout.Shown);
		}
		else
		{
			width = 304f;
			height = metrics.CompactHeight + ((view.Transcript.Length > 0 && !IslandRenderer.AssistantTranscriptInBand(view.Look)) ? 22f : 0f);
		}
		model.SetAssistantSize(new Vec2(width, height));
		for (int i = 0; i < 90; i++)
		{
			model.Update(1f / 60f);
		}
		model.SnapToTargets();
		int w = (int)(StageWidth * Scale);
		int h = (int)(400 * Scale);
		using SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
		SKCanvas canvas = surface.Canvas;
		SKRect island0 = renderer.IslandRect(model, StageWidth);
		if (pose.Hover)
		{
			renderer.Pointer = new SKPoint(island0.Right - 40f, island0.Top + 18f);
		}
		double seconds = 100.0;
		// Warm up: eased values settle and the text shapes are cached.
		for (int j = 0; j < 40; j++)
		{
			canvas.Clear(new SKColor(30, 34, 52));
			renderer.Draw(canvas, Scale, StageWidth, model, MediaSnapshot.Empty, null, default, new PanelContent { Timer = new PomodoroTimer() }, DateTimeOffset.Now, seconds);
			seconds += 1.0 / 60.0;
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		for (int k = 0; k < 120; k++)
		{
			renderer.Draw(canvas, Scale, StageWidth, model, MediaSnapshot.Empty, null, default, new PanelContent { Timer = new PomodoroTimer() }, DateTimeOffset.Now, seconds);
			seconds += 1.0 / 60.0;
		}
		ms = stopwatch.Elapsed.TotalMilliseconds / 120.0;
		canvas.Clear(new SKColor(30, 34, 52));
		renderer.Draw(canvas, Scale, StageWidth, model, MediaSnapshot.Empty, null, default, new PanelContent { Timer = new PomodoroTimer() }, DateTimeOffset.Now, seconds);
		SKRect island = renderer.IslandRect(model, StageWidth);
		SKRectI crop = SKRectI.Round(new SKRect((StageWidth / 2f - 270f) * Scale, 0f, (StageWidth / 2f + 270f) * Scale, MathF.Max(96f, island.Bottom + 12f) * Scale));
		using SKImage full = surface.Snapshot();
		SKImage result = full.Subset(crop);
		// The same island without Moku, for the difference.
		IslandModel idle = new IslandModel(metrics);
		idle.SetMedia(true);
		for (int l = 0; l < 90; l++)
		{
			idle.Update(1f / 60f);
		}
		idle.SnapToTargets();
		using IslandRenderer renderer2 = new IslandRenderer(metrics);
		renderer2.Theme = renderer.Theme;
		for (int m = 0; m < 40; m++)
		{
			renderer2.Draw(canvas, Scale, StageWidth, idle, MediaSnapshot.Empty, null, default, new PanelContent { Timer = new PomodoroTimer() }, DateTimeOffset.Now, seconds);
		}
		stopwatch.Restart();
		for (int n = 0; n < 120; n++)
		{
			renderer2.Draw(canvas, Scale, StageWidth, idle, MediaSnapshot.Empty, null, default, new PanelContent { Timer = new PomodoroTimer() }, DateTimeOffset.Now, seconds);
			seconds += 1.0 / 60.0;
		}
		idleMs = stopwatch.Elapsed.TotalMilliseconds / 120.0;
		_ = island;
		return result;
	}
}
