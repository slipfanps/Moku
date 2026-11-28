using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Moku.Configuration;

namespace Moku.Services;

internal static class CrashTrail
{
	private static readonly Regex OwnProcess = new Regex("(Application|Faulting application name|P1):\\s*Moku\\.exe\\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static string Marker => Path.Combine(AppPaths.DataDirectory, "running.marker");

	public static void Start()
	{
		try
		{
			Directory.CreateDirectory(AppPaths.DataDirectory);
			if (File.Exists(Marker))
			{
				DateTime since = File.GetLastWriteTime(Marker);
				Task.Run(delegate
				{
					RecordLastCrash(since);
				});
			}
			File.WriteAllText(Marker, Environment.ProcessId.ToString());
		}
		catch (Exception ex)
		{
			Log.Write("Crash trail: " + ex.Message);
		}
	}

	public static bool EndedWithoutClosing(int pid)
	{
		try
		{
			return File.Exists(Marker) && File.ReadAllText(Marker).Trim() == pid.ToString(CultureInfo.InvariantCulture);
		}
		catch (Exception)
		{
			return false;
		}
	}

	public static void CleanExit()
	{
		try
		{
			File.Delete(Marker);
		}
		catch (Exception)
		{
		}
	}

	private static void RecordLastCrash(DateTime since)
	{
		try
		{
			List<string> list = WindowsCrashEvents(since);
			Log.Write((list.Count == 0) ? $"Last run (started {since:yyyy-MM-dd HH:mm}) ended without closing; Windows recorded no crash for it." : $"Last run (started {since:yyyy-MM-dd HH:mm}) crashed. Windows recorded:{Environment.NewLine}{string.Join(Environment.NewLine, list)}");
		}
		catch (Exception ex)
		{
			Log.Write("Crash trail: could not read the event log: " + ex.Message);
		}
	}

	private static List<string> WindowsCrashEvents(DateTime since)
	{
		long value = (long)Math.Clamp((DateTime.Now - since).TotalMilliseconds + 60000.0, 60000.0, 604800000.0);
		string text = $"*[System[(Provider[@Name='Application Error'] or Provider[@Name='.NET Runtime'] or Provider[@Name='Windows Error Reporting']) and TimeCreated[timediff(@SystemTime) <= {value}]]]";
		using Process process = Process.Start(new ProcessStartInfo("wevtutil.exe", "qe Application /q:\"" + text + "\" /f:text /c:20 /rd:true")
		{
			RedirectStandardOutput = true,
			UseShellExecute = false,
			CreateNoWindow = true
		});
		if (process == null)
		{
			return new List<string>();
		}
		string text2 = process.StandardOutput.ReadToEnd();
		process.WaitForExit(10000);
		List<string> list = new List<string>();
		string[] array = text2.Split("Event[", StringSplitOptions.RemoveEmptyEntries);
		foreach (string text3 in array)
		{
			if (OwnProcess.IsMatch(text3))
			{
				IEnumerable<string> values = (from l in text3.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
					where !l.StartsWith("Log Name", StringComparison.Ordinal) && !l.StartsWith("Task", StringComparison.Ordinal) && !l.StartsWith("Keyword", StringComparison.Ordinal) && !l.StartsWith("User", StringComparison.Ordinal) && !l.StartsWith("Computer", StringComparison.Ordinal) && !l.StartsWith("OpCode", StringComparison.Ordinal)
					select l).Take(18);
				list.Add("  " + string.Join(Environment.NewLine + "  ", values));
				if (list.Count >= 3)
				{
					break;
				}
			}
		}
		return list;
	}

	public static string? SaveReport()
	{
		try
		{
			string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"Moku-report-{DateTime.Now:yyyyMMdd-HHmm}.zip");
			if (File.Exists(text))
			{
				File.Delete(text);
			}
			using ZipArchive zipArchive = ZipFile.Open(text, ZipArchiveMode.Create);
			string[] array = new string[3]
			{
				AppPaths.LogFile,
				AppPaths.LogFile + ".old",
				Path.Combine(AppPaths.DataDirectory, "surface-safety.json")
			};
			foreach (string path in array)
			{
				if (!File.Exists(path))
				{
					continue;
				}
				using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
				using Stream destination = zipArchive.CreateEntry(Path.GetFileName(path)).Open();
				fileStream.CopyTo(destination);
			}
			return text;
		}
		catch (Exception ex)
		{
			Log.Write("Crash report not saved: " + ex.Message);
			return null;
		}
	}
}
