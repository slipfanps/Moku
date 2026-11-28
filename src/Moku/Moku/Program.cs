using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Moku.Configuration;
using Moku.Platform;
using Moku.Services;
using Moku.Update;

namespace Moku;

internal static class Program
{
	private const string InstanceMutexName = "Local\\Moku.SingleInstance";

	private const int ShutdownGraceMs = 5000;

	[STAThread]
	private static int Main(string[] args)
	{
		Win32.SetProcessDpiAwarenessContext(Win32.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
		Updater.RunHooks();
		if (args.Length >= 1 && string.Equals(args[0], "--console-input", StringComparison.Ordinal))
		{
			return ConsoleInput.RunHelper(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--install-models", StringComparison.Ordinal))
		{
			return InstallModels(args);
		}
		if (args.Length >= 1 && string.Equals(args[0], "--nightlight-helper", StringComparison.Ordinal))
		{
			return NightLight.RunHelper(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--taskbar-guard", StringComparison.Ordinal))
		{
			return TaskbarControl.RunGuard(args);
		}
		if (args.Length >= 4 && string.Equals(args[0], "--tile", StringComparison.OrdinalIgnoreCase))
		{
			return (!NotifyClient.Tile(args[1], args[2], args[3], (args.Length > 4) ? args[4] : "", (args.Length > 5) ? args[5] : "")) ? 1 : 0;
		}
		if (args.Length == 2 && string.Equals(args[0], "--untile", StringComparison.OrdinalIgnoreCase))
		{
			return (!NotifyClient.Untile(args[1])) ? 1 : 0;
		}
		if (args.Length == 2 && string.Equals(args[0], "--web", StringComparison.OrdinalIgnoreCase))
		{
			return (!NotifyClient.Web(args[1])) ? 1 : 0;
		}
		if (args.Length == 2 && string.Equals(args[0], "--shelf", StringComparison.OrdinalIgnoreCase))
		{
			return (!NotifyClient.Shelf(args[1])) ? 1 : 0;
		}
		if (args.Length >= 2 && string.Equals(args[0], "--notify", StringComparison.OrdinalIgnoreCase))
		{
			return (!NotifyClient.Send(args[1], (args.Length >= 3) ? args[2] : "")) ? 1 : 0;
		}
		bool createdNew;
		using (new Mutex(initiallyOwned: true, "Local\\Moku.SingleInstance", out createdNew))
		{
			if (!createdNew)
			{
				Log.Write("Another Moku instance is already running; exiting.");
				return 0;
			}
			// First start under the new name: bring the old NotchPixel folders over before anything reads them. // keep-old-name
			AppPaths.MigrateFromOldName();
			ShortcutAppId.StripAll();
			CrashTrail.Start();
			CrashCapture.Install();
			CrashCapture.TestCrashIfAsked();
			App app = null;
			AppDomain.CurrentDomain.UnhandledException += delegate(object _, UnhandledExceptionEventArgs e)
			{
				Log.Write("Fatal (unhandled, " + (e.IsTerminating ? "terminating" : "continuing") + "): " + e.ExceptionObject);
				try
				{
					app?.ReleaseTray();
				}
				catch (Exception)
				{
				}
			};
			TaskScheduler.UnobservedTaskException += delegate(object? _, UnobservedTaskExceptionEventArgs e)
			{
				Log.Write("Unobserved task error: " + e.Exception.GetBaseException().Message);
				e.SetObserved();
			};
			try
			{
				Updater.CheckLater();
				app = new App();
				app.DemoHud = ((args.Length != 0 && args[0].StartsWith("--demo-", StringComparison.OrdinalIgnoreCase)) ? args[0].Substring(7) : null);
				app.OpenSettingsOnStart = ((ReadOnlySpan<string>)args).Contains("--settings", (IEqualityComparer<string>?)StringComparer.OrdinalIgnoreCase);
				int code = app.Run();
				SurfaceTrial.CleanExit();
				CrashTrail.CleanExit();
				Thread thread = new Thread((ThreadStart)delegate
				{
					Thread.Sleep(5000);
					Log.Write("Shutdown did not finish in time; exiting anyway.");
					Environment.Exit(code);
				});
				thread.IsBackground = true;
				thread.Name = "Moku shutdown watchdog";
				thread.Start();
				app.Dispose();
				NightLight.EndProcessIfLoaded(code);
				return code;
			}
			catch (Exception ex2)
			{
				Log.Write("Fatal: " + ex2);
				try
				{
					app?.ReleaseTray();
				}
				catch (Exception)
				{
				}
				Win32.MessageBoxW(0, ex2.Message, "Moku hit a problem", 16u);
				return 1;
			}
		}
	}

	/// <summary>
	/// For the Moku installer (installer/MokuSetup). <c>--install-models --list</c> prints, tab-separated, each item that
	/// can be downloaded: id, bytes still missing, 1 when ready, name, Russian name, licence. <c>--install-models speech:ru
	/// piper:irina ...</c> downloads those items with the app's own ModelStore and VoiceStore and prints
	/// "progress id done total title", then "ok id" or "fail id message". A "cancel" line on stdin stops it.
	/// </summary>
	private static int InstallModels(string[] args)
	{
		using System.IO.StreamWriter output = new System.IO.StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false)) { AutoFlush = true };
		void Say(params object[] parts)
		{
			lock (output)
			{
				output.WriteLine(string.Join('\t', parts).ReplaceLineEndings(" "));
			}
		}
		List<Services.Assistant.VoiceOption> voices = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Where(Services.Assistant.VoiceCatalog.Local, Services.Assistant.VoiceCatalog.NeedsFiles));
		if (args[1] == "--list")
		{
			foreach (string language in new string[2] { "ru", "en" })
			{
				IReadOnlyList<Services.Assistant.SpeechModel> models = Services.Assistant.ModelStore.Needed(language);
				Say("speech:" + language, Services.Assistant.ModelStore.MissingBytes(language), Services.Assistant.ModelStore.AllReady(language) ? 1 : 0, string.Join(", ", System.Linq.Enumerable.Select(models, (Services.Assistant.SpeechModel m) => m.Title)), "", string.Join(", ", System.Linq.Enumerable.Distinct(System.Linq.Enumerable.Select(models, (Services.Assistant.SpeechModel m) => m.License))));
			}
			foreach (Services.Assistant.VoiceOption voice in voices)
			{
				Say(voice.Key, Services.Assistant.VoiceStore.MissingBytes(voice), Services.Assistant.VoiceStore.IsReady(voice) ? 1 : 0, voice.Name, voice.NameRu, voice.License);
			}
			return 0;
		}
		using CancellationTokenSource cancel = new CancellationTokenSource();
		new Thread((ThreadStart)delegate
		{
			try
			{
				string? line;
				while ((line = Console.In.ReadLine()) != null)
				{
					if (line.Trim() == "cancel")
					{
						cancel.Cancel();
						break;
					}
				}
			}
			catch (Exception)
			{
			}
		})
		{
			IsBackground = true
		}.Start();
		int failed = 0;
		for (int i = 1; i < args.Length && !cancel.IsCancellationRequested; i++)
		{
			string id = args[i];
			try
			{
				Action<long, long, string> progress = delegate(long done, long total, string title)
				{
					Say("progress", id, done, total, title);
				};
				if (id.StartsWith("speech", StringComparison.Ordinal))
				{
					Services.Assistant.ModelStore.DownloadMissing((id == "speech:en") ? "en" : "ru", progress, cancel.Token).GetAwaiter().GetResult();
				}
				else
				{
					Services.Assistant.VoiceStore.Download(voices.Find((Services.Assistant.VoiceOption v) => v.Key == id) ?? throw new ArgumentException("Unknown item " + id), progress, cancel.Token).GetAwaiter().GetResult();
				}
				Say("ok", id);
			}
			catch (Exception ex)
			{
				failed++;
				Say(cancel.IsCancellationRequested ? "cancelled" : "fail", id, ex.GetBaseException().Message);
			}
		}
		if (failed != 0)
		{
			return cancel.IsCancellationRequested ? 3 : 2;
		}
		return 0;
	}
}
