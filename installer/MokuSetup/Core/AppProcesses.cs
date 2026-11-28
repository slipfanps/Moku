using System.Diagnostics;
using System.Text;

namespace MokuSetup.Core;

/// <summary>
/// Closes Moku before its files are replaced or removed. Only processes whose image lies in the given install
/// folder are touched (the app exe under its current or an older name, and its helpers such as --taskbar-guard):
/// a copy running from anywhere else (a dev build, another folder) is left alone, and so is this installer.
/// </summary>
internal static class AppProcesses
{
	public static List<Process> Running(string installDir)
	{
		List<Process> found = new List<Process>();
		int self = Environment.ProcessId;
		foreach (Process process in Process.GetProcesses())
		{
			string? path = process.Id == self || process.Id <= 4 ? null : Native.ProcessPath(process.Id);
			if (path != null && Paths.IsInside(path, installDir))
			{
				found.Add(process);
			}
			else
			{
				process.Dispose();
			}
		}
		return found;
	}

	public static bool IsRunning(string installDir)
	{
		List<Process> running = Running(installDir);
		running.ForEach(p => p.Dispose());
		return running.Count > 0;
	}

	/// <summary>
	/// Asks the app to close (WM_CLOSE to its overlay windows), waits for it and for its helpers such as the
	/// --taskbar-guard child (which restores the taskbar once the app is gone), and ends whatever is left.
	/// True when nothing from the folder runs any more.
	/// </summary>
	public static bool Close(string installDir, Action<string>? log, CancellationToken cancel)
	{
		List<Process> running = Running(installDir);
		if (running.Count == 0)
		{
			return true;
		}
		try
		{
			log?.Invoke("Closing " + running.Count + " running process(es) from " + installDir + ": " + string.Join(", ", running.Select(p => p.Id)));
			HashSet<int> ids = running.Select(p => p.Id).ToHashSet();
			int posted = 0;
			Native.EnumWindows(delegate(nint hwnd, nint _)
			{
				Native.GetWindowThreadProcessId(hwnd, out uint pid);
				if (ids.Contains((int)pid))
				{
					StringBuilder name = new StringBuilder(64);
					Native.GetClassNameW(hwnd, name, name.Capacity);
					// The app's overlay windows: WM_CLOSE on the main one ends the app cleanly (taskbar restored).
					if (Brand.AllOverlayClasses.Contains(name.ToString()) && Native.PostMessageW(hwnd, Native.WM_CLOSE, 0, 0))
					{
						posted++;
					}
				}
				return true;
			}, 0);
			log?.Invoke("Asked " + posted + " Moku window(s) to close");
			// The app gets 8 s to close; its helpers (the taskbar guard) a few more to notice and tidy up.
			WaitAll(running, posted > 0 ? 8000 : 0, cancel);
			WaitAll(running, 4000, cancel);
			foreach (Process process in running.Where(p => !HasExited(p)))
			{
				log?.Invoke("Ending process " + process.Id);
				try
				{
					// Not the whole tree: apps Moku opened for the user are its children too.
					process.Kill(entireProcessTree: false);
				}
				catch (Exception ex)
				{
					log?.Invoke("Could not end process " + process.Id + ": " + ex.Message);
				}
			}
			WaitAll(running, 5000, cancel);
			return running.All(HasExited) && !IsRunning(installDir);
		}
		finally
		{
			running.ForEach(p => p.Dispose());
		}
	}

	private static void WaitAll(List<Process> processes, int milliseconds, CancellationToken cancel)
	{
		Stopwatch clock = Stopwatch.StartNew();
		while (clock.ElapsedMilliseconds < milliseconds && !processes.All(HasExited))
		{
			cancel.ThrowIfCancellationRequested();
			Thread.Sleep(100);
		}
	}

	private static bool HasExited(Process process)
	{
		try
		{
			return process.HasExited;
		}
		catch (Exception)
		{
			return true;
		}
	}
}
