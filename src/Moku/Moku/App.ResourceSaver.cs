using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Moku.Configuration;
using Moku.Core.Motion;
using Moku.Core.Performance;
using Moku.Core.Rules;
using Moku.Platform;
using Moku.Rendering;
using Moku.Services;
using SkiaSharp;

namespace Moku;

/// <summary>
/// Auto mode for games: the island loop's side of <see cref="ResourceSaverService"/>. It tells the service
/// what is in front, and when the level changes it hands the new <see cref="ResourceProfile"/> to everything
/// that draws: frame rate (vsync interval), the visualizer and decorations, the glass (faded to a flat
/// fill before the capture stops, and back), the stats sampler, the liquid morph, process and GPU priority,
/// and the GPU caches. Levels and triggers live in Moku.Core/Performance.
/// </summary>
internal sealed partial class App
{
	private const double FlatFadeSeconds = 0.35;

	private const double GlassReturnTimeoutSeconds = 1.5;

	private readonly ResourceSaverService _saver = new ResourceSaverService();

	private ResourceProfile _profile = ResourceProfile.Normal;

	private double _saverCheckAt;

	private float _flatMix;

	private bool _flatMoving;

	private bool _glassOff;

	private double _flatLastAt;

	private double _flatReturnAt;

	private bool _purgePending;

	private bool ResourceFading => _flatMoving;

	private void ApplyResourceSaverSettings(Settings s)
	{
		_saver.Configure(s.ResourceSaver ?? ResourceSaverSettings.Default);
	}

	/// <summary>The vsync interval for a host: what Smoothness asks, the frame pacer's slow-down and the resource level's cap.</summary>
	private int SaverSyncInterval(IslandHost host, bool onBattery)
	{
		bool attended = Attended(host);
		int cap = attended ? 1 : _profile.SyncInterval(host.RefreshHz);
		// host.GameInFront is true for any fullscreen window; an attended island over a fullscreen app that is
		// not a game is not held to the game cap either. The Smoothness setting's own Saver and battery still apply.
		return Math.Max(MotionPacing.SyncInterval(_settings.Motion, host.RefreshHz, onBattery, host.GameInFront && !attended), cap);
	}

	/// <summary>
	/// Whether the person is looking at this island while the only reason to save is a fullscreen app that is
	/// not a game (a maximised browser or editor): the pointer is on it, a card or HUD is open, or the voice
	/// assistant is speaking. Then its motion runs at the display's rate (165 Hz stays 165, not 55): the frame
	/// cap is for what moves on its own in the background (the visualizer, a scrolling title), not for an
	/// open/close the person just asked for. Games (by rule, by detection, exclusive fullscreen, a fullscreen
	/// launcher), heavy load, battery and the Minimal level keep the cap.
	/// </summary>
	private bool Attended(IslandHost host)
	{
		ResourceTrigger cause = _saver.Cause;
		if (_profile.Level == ResourceLevel.Minimal || (cause != ResourceTrigger.None && cause != ResourceTrigger.FullscreenApp))
		{
			return false;
		}
		ForegroundSnapshot watch = host.Watcher.Current;
		RuleBehaviour? rule = AppRuleSet.Match(watch.ForegroundProcess);
		if (rule == RuleBehaviour.Game || (!rule.HasValue && watch.ForegroundIsGame) || watch.ExclusiveFullscreen || HeavyApps.IsLauncher(watch.ForegroundProcess))
		{
			return false;
		}
		Moku.Scene.IslandModel model = host.Model;
		double now = _clock.Elapsed.TotalSeconds;
		if (host.Hovered || host.Held || model.Mode == Moku.Scene.IslandMode.Expanded || model.Mode == Moku.Scene.IslandMode.Hud || model.Activity == Moku.Scene.LiveActivity.Assistant)
		{
			host.AttendedAt = now;
			return true;
		}
		// The close that follows (the pointer left, the card folds away) finishes at the same rate it opened at,
		// rather than dropping to a third of it half-way through.
		return model.IsAnimating && now - host.AttendedAt < 0.8;
	}

	/// <summary>The vsync interval for the bar's flyouts and the top capsule: as the level says, or the display's rate while they are open over a fullscreen app.</summary>
	private int FlyoutSyncInterval(double refreshHz, bool open)
	{
		if (open && _saver.Cause == ResourceTrigger.FullscreenApp && _profile.Level == ResourceLevel.Saver)
		{
			return 1;
		}
		return _profile.SyncInterval(refreshHz);
	}

	/// <summary>Once per loop pass, after occlusion is known.</summary>
	private void SyncResourceSaver(double seconds)
	{
		if (seconds >= _saverCheckAt)
		{
			_saverCheckAt = seconds + 0.25;
			ResourceFacts facts = ResourceFactsNow(out string process);
			if (_saver.Update(seconds, facts, process))
			{
				ResourceProfile was = _profile;
				_profile = _saver.Profile;
				ApplyResourceProfile(was, seconds);
			}
		}
		TickFlat(seconds);
	}

	private ResourceFacts ResourceFactsNow(out string process)
	{
		bool fullscreen = false;
		bool exclusive = false;
		bool game = false;
		process = "";
		RuleSet rules = AppRuleSet;
		foreach (IslandHost host in _hosts)
		{
			ForegroundSnapshot watch = host.Watcher.Current;
			RuleBehaviour? rule = rules.Match(watch.ForegroundProcess);
			bool covers = watch.State == Occlusion.Fullscreen;
			fullscreen |= covers;
			exclusive |= watch.ExclusiveFullscreen;
			game |= rule == RuleBehaviour.Game || (!rule.HasValue && watch.ForegroundIsGame) || (covers && HeavyApps.IsLauncher(watch.ForegroundProcess));
			if (process.Length == 0)
			{
				process = watch.ForegroundProcess;
			}
		}
		ResourceSaverSettings settings = _saver.Settings;
		return new ResourceFacts(
			Fullscreen: fullscreen,
			ExclusiveFullscreen: exclusive,
			GameInFront: game,
			HeavyAppInFront: HeavyApps.IsHeavy(process),
			Excluded: HeavyApps.IsListed(settings.Exceptions, process));
	}

	private void ApplyResourceProfile(ResourceProfile was, double seconds)
	{
		ResourceProfile now = _profile;
		ProcessThrottle.Apply(now.BelowNormalPriority, now.EcoQos, now.LowGpuPriority);
		ResourceSaverState.SlowPreview = now.Level != ResourceLevel.Normal;
		foreach (IslandHost host in _hosts)
		{
			// Renderer.ReduceMotion carries the level's still decorations; the island's own springs stay as they are.
			ApplyAccessibility(host);
		}
		if (!now.FlatSurfaces && _glassOff)
		{
			// Back from flat: the glass and acrylic start now; the flat fill fades out once the glass has a picture.
			_glassOff = false;
			_flatReturnAt = seconds;
			SetAcrylicForLevel();
		}
		if (now.ReleaseCaches && !was.ReleaseCaches)
		{
			_purgePending = true;
		}
		SyncCaptureExclusion();
		_needsRedraw = true;
		if (_bar != null)
		{
			_bar.NeedsRedraw = true;
		}
		Wake();
	}

	private void SetAcrylicForLevel()
	{
		foreach (IslandHost host in _hosts)
		{
			host.SetAcrylic(host.Renderer.Theme.Acrylic && !_glassOff);
		}
	}

	/// <summary>
	/// Moves the glass-to-flat fade a step. Going flat: the opaque tint fades in over the glass, then the
	/// capture and acrylic stop. Coming back: the capture starts first and the tint fades out once the glass
	/// has a picture (or after a short wait if it never gets one, say behind a game).
	/// </summary>
	private void TickFlat(double seconds)
	{
		double dt = Math.Clamp(seconds - _flatLastAt, 0.0, 0.1);
		_flatLastAt = seconds;
		float target;
		if (_profile.FlatSurfaces)
		{
			target = 1f;
		}
		else if (_flatMix <= 0f)
		{
			target = 0f;
		}
		else
		{
			bool ready = true;
			foreach (IslandHost h in _hosts)
			{
				ready &= h.WindowHidden || !h.LiquidGlass || h.GlassReady;
			}
			target = (ready || seconds - _flatReturnAt >= GlassReturnTimeoutSeconds) ? 0f : _flatMix;
		}
		bool moving = _flatMix != target;
		if (moving)
		{
			// Solid looks have nothing to fade: jump, and spare the frames.
			bool glassy = Moku.Scene.Theme.IsLiquidGlass(_settings.Surface) || _settings.Surface == "acrylic";
			float step = glassy ? (float)(dt / FlatFadeSeconds) : 1f;
			_flatMix = (target > _flatMix) ? Math.Min(target, _flatMix + step) : Math.Max(target, _flatMix - step);
			foreach (IslandHost host in _hosts)
			{
				host.Renderer.FlatGlass = _flatMix;
				host.NeedsRedraw = true;
			}
			if (_bar != null)
			{
				_bar.Renderer.FlatGlass = _flatMix;
				_bar.NeedsRedraw = true;
			}
		}
		_flatMoving = moving && _flatMix != target;
		if (_profile.FlatSurfaces && _flatMix >= 1f && !_glassOff)
		{
			_glassOff = true;
			SyncCaptureExclusion();
			SetAcrylicForLevel();
			Log.Write("Resource saver: glass and acrylic replaced by a flat fill, desktop capture stopped");
		}
		if (_purgePending && _glassOff)
		{
			_purgePending = false;
			ReleaseGpuCaches();
		}
	}

	private void ReleaseGpuCaches()
	{
		long before = 0L;
		long after = 0L;
		try
		{
			foreach (IslandHost host in _hosts)
			{
				before += host.Gpu.CacheBytes;
				host.Gpu.PurgeCaches();
				after += host.Gpu.CacheBytes;
			}
			_bar?.PurgeCaches();
			PurgeTrayExtrasCaches();
			SKGraphics.PurgeFontCache();
			SKGraphics.PurgeResourceCache();
			GC.Collect(2, GCCollectionMode.Optimized, blocking: false, compacting: false);
			Log.Write($"Resource saver: GPU caches handed back ({before / 1024} KB → {after / 1024} KB on the island), font cache purged");
		}
		catch (Exception ex)
		{
			Log.Write("Resource saver: releasing caches failed: " + ex.Message);
		}
		foreach (IslandHost host in _hosts)
		{
			host.NeedsRedraw = true;
		}
	}

	private void DisposeResourceSaver()
	{
		_saver.Dispose();
	}

	// ---- Measurement run: Moku.exe --demo-resource-bench ----------------------------------------

	private sealed record BenchRow(string Scenario, ResourceLevel Level, UsageSummary Summary);

	/// <summary>
	/// Pins each level in turn under the same workload and logs what Moku used (D3DKMT per-process GPU
	/// time, process CPU time), then writes resource-bench.md to the data folder and quits. Workloads:
	/// "island" opens and closes the island every 2 s; "island + busy desktop" adds a window under the
	/// island that changes every frame, as a video or a game would under the glass.
	/// </summary>
	private void StartResourceBench()
	{
		int measureSeconds = int.TryParse(Environment.GetEnvironmentVariable("MOKU_BENCH_SECONDS"), out int s) && s >= 5 ? s : 25;
		Thread thread = new Thread((ThreadStart)delegate
		{
			RunResourceBench(measureSeconds);
		})
		{
			IsBackground = true,
			Name = "Moku resource bench"
		};
		thread.Start();
	}

	private void RunResourceBench(int measureSeconds)
	{
		List<BenchRow> rows = new List<BenchRow>();
		ResourceLevel[] levels = new ResourceLevel[3]
		{
			ResourceLevel.Normal,
			ResourceLevel.Saver,
			ResourceLevel.Minimal
		};
		bool toggling = false;
		Timer toggler = new Timer(delegate
		{
			if (!Volatile.Read(ref toggling))
			{
				return;
			}
			OnLoop(delegate
			{
				IslandHost primary = Primary;
				primary.ForceOpen(!primary.Hovered, _clock.Elapsed.TotalSeconds);
				_needsRedraw = true;
			});
		}, null, 2000, 2000);
		try
		{
			Log.Write($"Resource bench: starting, {measureSeconds} s a level and scenario");
			Thread.Sleep(9000);
			foreach (string scenario in new string[2] { "island", "island + busy desktop" })
			{
				BenchBackdrop? backdrop = scenario.Contains("busy") ? BenchBackdrop.Show(Primary.VisibleIslandScreenRect()) : null;
				try
				{
					foreach (ResourceLevel level in levels)
					{
						OnLoop(delegate
						{
							_saver.Forced = level;
						});
						Volatile.Write(ref toggling, value: true);
						Thread.Sleep(3500);
						_saver.ResetMeter();
						Thread.Sleep(measureSeconds * 1000);
						UsageSummary summary = _saver.Measure(level);
						rows.Add(new BenchRow(scenario, level, summary));
						Log.Write($"Resource bench [{scenario}] {level}: {summary.Describe()}");
					}
				}
				finally
				{
					Volatile.Write(ref toggling, value: false);
					backdrop?.Close();
				}
			}
			// Idle: nothing moves, nothing toggles; what each level costs at rest.
			foreach (ResourceLevel level in levels)
			{
				OnLoop(delegate
				{
					_saver.Forced = level;
					Primary.ForceOpen(open: false, _clock.Elapsed.TotalSeconds);
				});
				Thread.Sleep(3500);
				_saver.ResetMeter();
				Thread.Sleep(Math.Max(10, measureSeconds / 2) * 1000);
				UsageSummary summary = _saver.Measure(level);
				rows.Add(new BenchRow("idle", level, summary));
				Log.Write($"Resource bench [idle] {level}: {summary.Describe()}");
			}
			WriteBenchReport(rows, measureSeconds);
		}
		catch (Exception ex)
		{
			Log.Write("Resource bench failed: " + ex);
		}
		finally
		{
			toggler.Dispose();
			OnLoop(delegate
			{
				_saver.Forced = null;
				_running = false;
			});
		}
	}

	private void WriteBenchReport(List<BenchRow> rows, int measureSeconds)
	{
		StringBuilder text = new StringBuilder();
		text.AppendLine("# Resource bench");
		text.AppendLine();
		text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:yyyy-MM-dd HH:mm}, display {Primary.RefreshHz:0} Hz, adapter {Primary.Gpu.AdapterName}, surface {_settings.Surface}, {measureSeconds} s per row"));
		text.AppendLine();
		text.AppendLine("| Scenario | Level | Frame rate | Moku CPU, % of a core | Moku GPU, busiest engine % | Moku GPU, ms/s | Others GPU % |");
		text.AppendLine("|---|---|---|---|---|---|---|");
		foreach (BenchRow row in rows)
		{
			UsageSummary u = row.Summary;
			double fps = ResourceProfile.For(row.Level).FramesPerSecond(Primary.RefreshHz);
			text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"| {row.Scenario} | {row.Level} | {fps:0} | {u.OwnCpuCores:0.00} | {u.OwnGpu:0.00} | {u.OwnGpuMsPerSecond:0.00} | {(u.OthersGpu.HasValue ? u.OthersGpu.Value.ToString("0", CultureInfo.InvariantCulture) : "?")} |"));
		}
		string path = Path.Combine(AppPaths.DataDirectory, "resource-bench.md");
		File.WriteAllText(path, text.ToString());
		Log.Write("Resource bench: written to " + path);
	}

	/// <summary>
	/// A plain window under the island whose colours drift every frame, standing in for a video or game under
	/// the glass. With MOKU_BENCH_BACKDROP set to a program, that program draws it in its own process
	/// (started as "&lt;program&gt; backdrop x y w h"), so its cost is not counted as Moku's; otherwise a WPF
	/// window in this process does, and its own drawing shows up in the figures.
	/// </summary>
	private sealed class BenchBackdrop
	{
		private System.Windows.Window? _window;

		private System.Diagnostics.Process? _process;

		public static BenchBackdrop Show(RECT island)
		{
			BenchBackdrop backdrop = new BenchBackdrop();
			int width = Math.Max(900, island.Right - island.Left + 400);
			int height = 420;
			int x = (island.Left + island.Right) / 2 - width / 2;
			int y = island.Top;
			string? external = Environment.GetEnvironmentVariable("MOKU_BENCH_BACKDROP");
			if (!string.IsNullOrWhiteSpace(external) && File.Exists(external))
			{
				try
				{
					backdrop._process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(external, string.Create(CultureInfo.InvariantCulture, $"backdrop {x} {y} {width} {height}"))
					{
						UseShellExecute = false
					});
					Thread.Sleep(1500);
					Log.Write("Resource bench: backdrop drawn by " + Path.GetFileName(external) + " in its own process");
					return backdrop;
				}
				catch (Exception ex)
				{
					Log.Write("Resource bench: external backdrop failed (" + ex.Message + "); drawing it in-process");
				}
			}
			using ManualResetEventSlim shown = new ManualResetEventSlim();
			UiThread.Post(delegate
			{
				try
				{
					System.Windows.Media.SolidColorBrush brush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(40, 60, 90));
					System.Windows.Window window = new System.Windows.Window
					{
						WindowStyle = System.Windows.WindowStyle.None,
						ResizeMode = System.Windows.ResizeMode.NoResize,
						ShowInTaskbar = false,
						ShowActivated = false,
						Topmost = false,
						Width = 10.0,
						Height = 10.0,
						Background = brush,
						Title = "Moku resource bench"
					};
					window.SourceInitialized += delegate
					{
						nint hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
						Win32.SetWindowPos(hwnd, 0, x, y, width, height, 0x0010u /* SWP_NOACTIVATE */);
					};
					double t = 0.0;
					EventHandler tick = delegate
					{
						t += 0.02;
						brush.Color = System.Windows.Media.Color.FromRgb((byte)(90 + 70 * Math.Sin(t)), (byte)(90 + 70 * Math.Sin(t * 1.3 + 2.0)), (byte)(110 + 70 * Math.Sin(t * 0.7 + 4.0)));
					};
					System.Windows.Media.CompositionTarget.Rendering += tick;
					window.Closed += delegate
					{
						System.Windows.Media.CompositionTarget.Rendering -= tick;
					};
					window.Show();
					backdrop._window = window;
				}
				catch (Exception ex)
				{
					Log.Write("Resource bench: backdrop window failed: " + ex.Message);
				}
				finally
				{
					shown.Set();
				}
			});
			shown.Wait(5000);
			return backdrop;
		}

		public void Close()
		{
			System.Windows.Window? window = _window;
			if (window != null)
			{
				UiThread.Post(window.Close);
			}
			try
			{
				if (_process != null && !_process.HasExited)
				{
					_process.Kill();
				}
			}
			catch (Exception)
			{
			}
			_process?.Dispose();
		}
	}
}

/// <summary>Read from other threads (the Settings preview) to follow the resource level without a reference to the app.</summary>
internal static class ResourceSaverState
{
	public static volatile bool SlowPreview;
}
