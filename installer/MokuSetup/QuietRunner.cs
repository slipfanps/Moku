using System.Diagnostics;
using MokuSetup.Core;

namespace MokuSetup;

/// <summary>--quiet: the same install and uninstall, with no window. Everything goes to the log.</summary>
internal static class QuietRunner
{
	private sealed class LogUi : ISetupUi
	{
		private readonly Stopwatch _detailClock = Stopwatch.StartNew();

		public void Step(string key, StepState state, string? note = null) => SetupLog.Write($"[step] {key}: {state}{(note == null ? "" : " (" + note + ")")}");

		public void Status(string text) => SetupLog.Write("[status] " + text);

		public void Progress(double fraction)
		{
		}

		public void Detail(string text)
		{
			if (text.Length > 0 && _detailClock.ElapsedMilliseconds > 2000)
			{
				_detailClock.Restart();
				SetupLog.Write("[progress] " + text);
			}
		}

		public Task<bool> AskRetry(string what, string error)
		{
			SetupLog.Write($"[skip] {what}: {error}");
			return Task.FromResult(false);
		}
	}

	public static async Task<int> Install(Options options)
	{
		using Payload? payload = Payload.Find(options.Payload);
		if (payload == null)
		{
			SetupLog.Write("No payload found (neither appended to the exe nor " + Payload.SidecarName + ")");
			return 1;
		}
		ComponentSet components = new ComponentSet(payload.Items, !WebView2.IsInstalled);
		components.Select(options.Components);
		Registration.Existing? existing = Registration.FindExisting();
		InstallPlan plan = new InstallPlan
		{
			InstallDir = options.Dir ?? existing?.InstallDir ?? Paths.DefaultInstallDir,
			DesktopShortcut = options.DesktopShortcut,
			Autostart = options.Autostart,
			InstallWebView2 = components.WebView2Missing && components.WebView2On
		};
		plan.Downloads.AddRange(components.DownloadIds());
		string? problem = Paths.CheckWritable(plan.InstallDir);
		if (problem != null)
		{
			SetupLog.Write("Install folder rejected: " + problem);
			return 1;
		}
		InstallEngine engine = new InstallEngine(payload, plan, new LogUi(), components.LabelOf);
		InstallResult result = await engine.Run(CancellationToken.None);
		if (!result.AppInstalled)
		{
			return 1;
		}
		if (options.Launch)
		{
			Launch(plan.InstallDir);
		}
		return result.Skipped.Count > 0 ? 2 : 0;
	}

	public static int Uninstall(Options options)
	{
		string? dir = options.Dir ?? SelfInstallDir() ?? Registration.FindExisting()?.InstallDir;
		if (dir == null)
		{
			SetupLog.Write("Moku is not installed");
			return 1;
		}
		UninstallPlan plan = new UninstallPlan { InstallDir = dir, DeleteData = options.DeleteData, DeleteDownloads = options.DeleteDownloads };
		return UninstallEngine.Run(plan, new LogUi()) == null ? 0 : 1;
	}

	public static async Task<int> CheckWebView2Download()
	{
		SetupLog.Write("WebView2 installed: " + (WebView2.InstalledVersion() ?? "no"));
		SpeedMeter speed = new SpeedMeter();
		string path = await WebView2.DownloadBootstrapper((done, total) => speed.Add(done), SetupLog.Write, CancellationToken.None);
		SetupLog.Write($"Downloaded {new FileInfo(path).Length} bytes, {speed.BytesPerSecond:0} B/s at the end; signature checked; deleting without running it");
		File.Delete(path);
		return 0;
	}

	/// <summary>The folder of MokuUninstall.exe when it runs from an install folder.</summary>
	public static string? SelfInstallDir()
	{
		string? self = Environment.ProcessPath;
		string? dir = self == null ? null : Path.GetDirectoryName(self);
		return dir != null && (File.Exists(Path.Combine(dir, Paths.RecordFile)) || Brand.AllAppExes.Any(exe => File.Exists(Path.Combine(dir, exe)))) ? dir : null;
	}

	public static void Launch(string installDir)
	{
		try
		{
			Process.Start(new ProcessStartInfo(Path.Combine(installDir, Paths.AppExe)) { UseShellExecute = true, WorkingDirectory = installDir })?.Dispose();
		}
		catch (Exception ex)
		{
			SetupLog.Write("Launch failed: " + ex.Message);
		}
	}
}
