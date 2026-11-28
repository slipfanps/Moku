using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace MokuSetup.Core;

/// <summary>
/// Speech models and voices are downloaded by the installed app itself (Moku.exe --install-models, see
/// Program.InstallModels in the app), so the URLs, archive layout and folders stay exactly the app's own: the
/// installer only starts it, reads its progress lines and retries. Each item runs in its own process, so a
/// retry skips what already finished (the app skips models that are on disk).
/// </summary>
internal static class ModelDownloads
{
	public sealed record Progress(string Id, long Done, long Total, string Title);

	/// <summary>Asks the installed app what is still missing (MOKU_* overrides apply). Null when it cannot say.</summary>
	public static IReadOnlyList<DownloadItem>? List(string installDir, Action<string> log)
	{
		try
		{
			StringBuilder output = new StringBuilder();
			using Process process = Start(installDir, new[] { "--list" });
			process.OutputDataReceived += (_, e) =>
			{
				if (e.Data != null)
				{
					lock (output)
					{
						output.AppendLine(e.Data);
					}
				}
			};
			process.BeginOutputReadLine();
			process.BeginErrorReadLine();
			process.StandardInput.Close();
			if (!process.WaitForExit(60_000))
			{
				process.Kill();
				log("--install-models --list did not answer in 60 s");
				return null;
			}
			process.WaitForExit();
			lock (output)
			{
				IReadOnlyList<DownloadItem> items = DownloadItem.ParseList(output.ToString());
				return process.ExitCode == 0 && items.Count > 0 ? items : null;
			}
		}
		catch (Exception ex)
		{
			log("--install-models --list failed: " + ex.Message);
			return null;
		}
	}

	/// <summary>
	/// Downloads one item through the app. Throws <see cref="OperationCanceledException"/> on cancel (the app is
	/// asked to stop, then ended) and <see cref="IOException"/> with the app's message on failure.
	/// </summary>
	public static async Task Run(string installDir, string id, Action<Progress> progress, Action<string> log, CancellationToken cancel)
	{
		string? failure = null;
		bool ok = false;
		using Process process = Start(installDir, new[] { id });
		process.OutputDataReceived += (_, e) =>
		{
			if (e.Data == null)
			{
				return;
			}
			string[] f = e.Data.Split('\t');
			switch (f[0])
			{
				case "progress" when f.Length >= 5 && long.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long done) && long.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long total):
					progress(new Progress(f[1], done, total, f[4]));
					break;
				case "ok":
					ok = true;
					log("App: " + e.Data);
					break;
				case "fail":
				case "cancelled":
					failure = f.Length >= 3 ? f[2] : e.Data;
					log("App: " + e.Data);
					break;
				default:
					log("App: " + e.Data);
					break;
			}
		};
		process.ErrorDataReceived += (_, e) =>
		{
			if (!string.IsNullOrWhiteSpace(e.Data))
			{
				log("App stderr: " + e.Data);
			}
		};
		process.BeginOutputReadLine();
		process.BeginErrorReadLine();
		try
		{
			await process.WaitForExitAsync(cancel).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			log("Cancelling " + id);
			try
			{
				// The app stops at a safe point (it never leaves a half-unpacked model behind on "cancel").
				await process.StandardInput.WriteLineAsync("cancel").ConfigureAwait(false);
				await process.StandardInput.FlushAsync().ConfigureAwait(false);
			}
			catch (Exception)
			{
			}
			using CancellationTokenSource grace = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			try
			{
				await process.WaitForExitAsync(grace.Token).ConfigureAwait(false);
			}
			catch (OperationCanceledException)
			{
				log("The app did not stop in 15 s; ending it");
				try
				{
					process.Kill(entireProcessTree: true);
				}
				catch (Exception)
				{
				}
			}
			throw;
		}
		process.WaitForExit();
		if (!ok || process.ExitCode != 0)
		{
			throw new IOException(failure ?? (Paths.AppExe + " exit code " + process.ExitCode));
		}
	}

	private static Process Start(string installDir, IEnumerable<string> args)
	{
		ProcessStartInfo info = new ProcessStartInfo(Path.Combine(installDir, Paths.AppExe))
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardInput = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			StandardOutputEncoding = new UTF8Encoding(false),
			StandardErrorEncoding = new UTF8Encoding(false),
			WorkingDirectory = installDir
		};
		info.ArgumentList.Add("--install-models");
		foreach (string arg in args)
		{
			info.ArgumentList.Add(arg);
		}
		return Process.Start(info) ?? throw new IOException(Paths.AppExe + " did not start");
	}
}
