using System.Diagnostics;

namespace MokuSetup.Core;

internal sealed class UninstallPlan
{
	public string InstallDir { get; set; } = "";

	/// <summary>%APPDATA%\Moku: settings, logs, the web player profile.</summary>
	public bool DeleteData { get; set; }

	/// <summary>%LOCALAPPDATA%\Moku\Assistant: downloaded speech models and voices.</summary>
	public bool DeleteDownloads { get; set; }
}

/// <summary>
/// Removes what the installer put in place and nothing else: the files listed in moku-install.json, the two
/// shortcuts and the startup entry when they point into the install folder, and the Apps entry. The user's data
/// goes only when asked. The uninstaller cannot delete its own exe while it runs, so a hidden cmd.exe removes it
/// (and the then-empty folder) a moment after it exits.
/// </summary>
internal static class UninstallEngine
{
	public static IReadOnlyList<InstallStep> Steps(UninstallPlan plan)
	{
		List<InstallStep> steps = new List<InstallStep>
		{
			new InstallStep("close", Loc.T("Закрытие Моку", "Closing Moku")),
			new InstallStep("files", Loc.T("Удаление файлов", "Removing files")),
			new InstallStep("register", Loc.T("Ярлыки и регистрация", "Shortcuts and registration"))
		};
		if (plan.DeleteData || plan.DeleteDownloads)
		{
			steps.Add(new InstallStep("data", Loc.T("Удаление данных", "Removing data")));
		}
		return steps;
	}

	public static string? Run(UninstallPlan plan, ISetupUi ui)
	{
		string dir = Paths.Normalize(plan.InstallDir);
		SetupLog.Write($"Uninstall from {dir}; delete data {plan.DeleteData}, delete downloads {plan.DeleteDownloads}");
		try
		{
			ui.Step("close", StepState.Active);
			ui.Status(Loc.T("Закрываем Моку…", "Closing Moku…"));
			ui.Progress(-1);
			if (!AppProcesses.Close(dir, SetupLog.Write, CancellationToken.None))
			{
				ui.Step("close", StepState.Failed);
				return Loc.T("Не удалось закрыть Моку. Закройте её и попробуйте снова.", "Moku could not be closed. Close it and try again.");
			}
			ui.Step("close", StepState.Done);

			ui.Step("register", StepState.Active);
			ui.Status(Loc.T("Удаление ярлыков и регистрации…", "Removing shortcuts and registration…"));
			Shortcuts.DeleteIfOurs(Shortcuts.StartMenuPath, dir);
			Shortcuts.DeleteIfOurs(Shortcuts.DesktopPath, dir);
			Registration.SetStartup(dir, enabled: false);
			ui.Step("register", StepState.Done);

			ui.Step("files", StepState.Active);
			ui.Status(Loc.T("Удаление файлов…", "Removing files…"));
			string self = Environment.ProcessPath ?? "";
			InstallRecord? record = InstallRecord.Read(dir);
			List<string> files = record?.Files ?? new List<string>();
			if (record == null && Paths.SameFile(dir, Paths.DefaultInstallDir))
			{
				// No record (it was deleted by hand): the default folder is ours, so take what is there.
				files = Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(dir, f)).ToList() : files;
			}
			files.Add(Paths.UninstallerExe);
			files.Add(Paths.RecordFile);
			for (int i = 0; i < files.Count; i++)
			{
				string path = Path.Combine(dir, files[i]);
				if (!Paths.SameFile(path, self))
				{
					InstallEngine.TryDelete(path);
				}
				if (i % 20 == 0)
				{
					ui.Progress((double)i / files.Count);
				}
			}
			InstallEngine.DeleteEmptyDirs(dir, files);
			InstallEngine.DeleteTree(Path.Combine(dir, ".moku-staging"));
			InstallEngine.DeleteTree(Path.Combine(dir, ".moku-backup"));
			Registration.DeleteUninstallEntry(dir);
			ui.Step("files", StepState.Done);

			if (plan.DeleteData || plan.DeleteDownloads)
			{
				ui.Step("data", StepState.Active);
				ui.Status(Loc.T("Удаление данных…", "Removing data…"));
				if (plan.DeleteData)
				{
					InstallEngine.DeleteTree(Paths.DataDir);
				}
				if (plan.DeleteDownloads)
				{
					InstallEngine.DeleteTree(Paths.ModelsDir);
					InstallEngine.DeleteTree(Paths.VoicesDir);
					TryDeleteEmpty(Path.Combine(Paths.LocalAppDir, "Assistant"));
					TryDeleteEmpty(Paths.LocalAppDir);
				}
				ui.Step("data", StepState.Done);
			}

			if (Paths.IsInside(self, dir))
			{
				// Done when the process exits (App.OnExit): the Done page may stay open for a while.
				_pendingSelfDelete = (self, dir);
			}
			else
			{
				TryDeleteEmpty(dir);
			}
			ui.Progress(1);
			SetupLog.Write("Uninstall finished");
			return null;
		}
		catch (Exception ex)
		{
			SetupLog.Write("Uninstall failed: " + ex);
			return ex.Message;
		}
	}

	private static void TryDeleteEmpty(string dir)
	{
		try
		{
			if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
			{
				Directory.Delete(dir);
			}
		}
		catch (Exception)
		{
		}
	}

	private static (string Self, string Dir)? _pendingSelfDelete;

	/// <summary>Called as the process exits: removes the uninstaller's own exe and the then-empty folder.</summary>
	public static void FinishSelfDelete()
	{
		if (_pendingSelfDelete is (string self, string dir))
		{
			_pendingSelfDelete = null;
			try
			{
				ScheduleSelfDelete(self, dir);
			}
			catch (Exception ex)
			{
				SetupLog.Write("Could not schedule the removal of " + self + ": " + ex.Message);
			}
		}
	}

	/// <summary>Deletes the running uninstaller and then its folder (only if empty) once this process has ended.</summary>
	private static void ScheduleSelfDelete(string self, string dir)
	{
		string script = $"for /l %i in (1,1,60) do @(ping -n 2 127.0.0.1 >nul & del /f /q \"{self}\" >nul 2>&1 & if not exist \"{self}\" (rmdir \"{dir}\" >nul 2>&1 & exit))";
		// cmd.exe strips the outer quotes of "/c "…"" and keeps the inner ones, so no further escaping.
		ProcessStartInfo info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /c \"" + script + "\"")
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			WorkingDirectory = Path.GetTempPath()
		};
		Process.Start(info)?.Dispose();
		SetupLog.Write("Scheduled removal of " + self);
	}
}
