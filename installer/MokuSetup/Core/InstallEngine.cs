using System.IO.Compression;
using System.Text.Json;

namespace MokuSetup.Core;

internal enum StepState
{
	Pending,
	Active,
	Done,
	Skipped,
	Failed
}

/// <summary>What the install and uninstall steps report. The window and the quiet mode each implement it.</summary>
internal interface ISetupUi
{
	void Step(string key, StepState state, string? note = null);

	void Status(string text);

	/// <summary>0..1, or a negative value for "busy, no figure".</summary>
	void Progress(double fraction);

	void Detail(string text);

	/// <summary>A download failed after its automatic retries: true to try again, false to skip it.</summary>
	Task<bool> AskRetry(string what, string error);
}

internal sealed record InstallStep(string Key, string Label);

/// <summary>What to install, from the Components and Location pages (or the command line).</summary>
internal sealed class InstallPlan
{
	public string InstallDir { get; set; } = Paths.DefaultInstallDir;

	public bool DesktopShortcut { get; set; } = true;

	public bool Autostart { get; set; } = true;

	public bool InstallWebView2 { get; set; }

	/// <summary>Item ids for Moku.exe --install-models, in order ("speech:ru", "piper:irina", ...).</summary>
	public List<string> Downloads { get; } = new List<string>();
}

/// <summary>Written to the install folder as moku-install.json.</summary>
internal sealed class InstallRecord
{
	public string Version { get; set; } = "";

	public string Installed { get; set; } = "";

	public List<string> Files { get; set; } = new List<string>();

	public static InstallRecord? Read(string installDir)
	{
		try
		{
			string path = Path.Combine(installDir, Paths.RecordFile);
			return File.Exists(path) ? JsonSerializer.Deserialize<InstallRecord>(File.ReadAllText(path)) : null;
		}
		catch (Exception)
		{
			return null;
		}
	}

	public void Write(string installDir)
	{
		File.WriteAllText(Path.Combine(installDir, Paths.RecordFile), JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
	}
}

internal sealed class InstallResult
{
	public bool AppInstalled { get; set; }

	public string? Error { get; set; }

	public List<string> Skipped { get; } = new List<string>();

	public bool Cancelled { get; set; }
}

/// <summary>
/// The install itself. Order: check the payload, unpack it next to the install folder, close Moku if it runs from
/// there, swap the files in (with a backup, so a failure puts the old version back), remove files the old version
/// had and this one does not, copy the uninstaller, then shortcuts, the Apps entry and the startup entry. Only then
/// the optional parts: WebView2 and the downloads, which the installed app performs itself.
/// </summary>
internal sealed class InstallEngine
{
	private readonly Payload _payload;

	private readonly InstallPlan _plan;

	private readonly ISetupUi _ui;

	private readonly Func<string, string> _labelOf;

	public InstallEngine(Payload payload, InstallPlan plan, ISetupUi ui, Func<string, string> labelOf)
	{
		_payload = payload;
		_plan = plan;
		_ui = ui;
		_labelOf = labelOf;
	}

	public IReadOnlyList<InstallStep> Steps()
	{
		List<InstallStep> steps = new List<InstallStep>
		{
			new InstallStep("verify", Loc.T("Проверка установочного пакета", "Checking the package")),
			new InstallStep("files", Loc.T("Копирование файлов", "Copying files")),
			new InstallStep("register", Loc.T("Ярлыки и регистрация", "Shortcuts and registration"))
		};
		if (_plan.InstallWebView2)
		{
			steps.Add(new InstallStep("webview2", "Microsoft WebView2"));
		}
		foreach (string id in _plan.Downloads)
		{
			steps.Add(new InstallStep(id, _labelOf(id)));
		}
		return steps;
	}

	private static void Log(string line) => SetupLog.Write(line);

	/// <param name="downloadCancel">Stops WebView2 and the downloads; the app files are never left half-copied.</param>
	public async Task<InstallResult> Run(CancellationToken downloadCancel)
	{
		InstallResult result = new InstallResult();
		string dir = Paths.Normalize(_plan.InstallDir);
		Log($"Install {_payload.Info.Version} to {dir}; desktop shortcut {_plan.DesktopShortcut}, autostart {_plan.Autostart}, WebView2 {_plan.InstallWebView2}, downloads [{string.Join(", ", _plan.Downloads)}]");
		try
		{
			await Task.Run(() => InstallApp(dir)).ConfigureAwait(false);
			result.AppInstalled = true;
		}
		catch (Exception ex)
		{
			Log("Install failed: " + ex);
			result.Error = ex.Message;
			return result;
		}
		if (_plan.InstallWebView2)
		{
			await InstallWebView2(result, downloadCancel).ConfigureAwait(false);
		}
		await RunDownloads(dir, result, downloadCancel).ConfigureAwait(false);
		_ui.Progress(1);
		Log($"Install finished; skipped [{string.Join(", ", result.Skipped)}], cancelled {result.Cancelled}");
		return result;
	}

	private void InstallApp(string dir)
	{
		// 1. The payload is what build.ps1 wrote.
		_ui.Step("verify", StepState.Active);
		_ui.Status(Loc.T("Проверка установочного пакета…", "Checking the package…"));
		if (!_payload.Verify(f => _ui.Progress(f), CancellationToken.None))
		{
			_ui.Step("verify", StepState.Failed);
			throw new InvalidDataException(Loc.T("Установочный пакет повреждён. Скачайте установщик ещё раз.", "The package is damaged. Download the installer again."));
		}
		_ui.Step("verify", StepState.Done);

		// 2. Unpack next to the install folder, so nothing changes until everything is there.
		_ui.Step("files", StepState.Active);
		_ui.Status(Loc.T("Распаковка файлов…", "Unpacking files…"));
		Directory.CreateDirectory(dir);
		string staging = Path.Combine(dir, ".moku-staging");
		string backup = Path.Combine(dir, ".moku-backup");
		DeleteTree(staging);
		DeleteTree(backup);
		List<string> files = Unpack(staging);

		// 3. Moku must not run from this folder while its files change.
		if (AppProcesses.IsRunning(dir))
		{
			_ui.Status(Loc.T("Закрываем запущенную Моку…", "Closing Moku…"));
			_ui.Progress(-1);
			if (!AppProcesses.Close(dir, Log, CancellationToken.None))
			{
				DeleteTree(staging);
				throw new IOException(Loc.T("Не удалось закрыть Моку. Закройте её и запустите установку снова.", "Moku could not be closed. Close it and run the installer again."));
			}
		}

		// 4. Swap the files in. A failure moves the old ones back.
		_ui.Status(Loc.T("Копирование файлов…", "Copying files…"));
		List<string> moved = new List<string>();
		try
		{
			for (int i = 0; i < files.Count; i++)
			{
				string rel = files[i];
				string target = Path.Combine(dir, rel);
				Directory.CreateDirectory(Path.GetDirectoryName(target)!);
				if (File.Exists(target))
				{
					string old = Path.Combine(backup, rel);
					Directory.CreateDirectory(Path.GetDirectoryName(old)!);
					Retry(() => File.Move(target, old), dir);
				}
				moved.Add(rel);
				Retry(() => File.Move(Path.Combine(staging, rel), target), dir);
				if (i % 20 == 0)
				{
					_ui.Progress(0.6 + 0.4 * i / files.Count);
				}
			}
		}
		catch (Exception ex)
		{
			Log("Copy failed, restoring the previous files: " + ex.Message);
			for (int i = moved.Count - 1; i >= 0; i--)
			{
				string target = Path.Combine(dir, moved[i]);
				string old = Path.Combine(backup, moved[i]);
				try
				{
					if (File.Exists(target) && !File.Exists(Path.Combine(staging, moved[i])))
					{
						File.Delete(target);
					}
					if (File.Exists(old))
					{
						File.Move(old, target, overwrite: true);
					}
				}
				catch (Exception restore)
				{
					Log("Restore of " + moved[i] + " failed: " + restore.Message);
				}
			}
			DeleteTree(staging);
			DeleteTree(backup);
			_ui.Step("files", StepState.Failed);
			throw;
		}

		// 5. Files the previous version had and this one does not.
		InstallRecord? previous = InstallRecord.Read(dir);
		HashSet<string> current = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
		if (previous != null)
		{
			foreach (string stale in previous.Files.Where(f => !current.Contains(f)))
			{
				TryDelete(Path.Combine(dir, stale));
			}
			DeleteEmptyDirs(dir, previous.Files);
		}
		DeleteTree(staging);
		DeleteTree(backup);

		// 6. The uninstaller: this installer without the app inside.
		CopyUninstaller(Path.Combine(dir, Paths.UninstallerExe));
		new InstallRecord { Version = _payload.Info.Version, Installed = DateTime.Now.ToString("O"), Files = files }.Write(dir);
		Log($"Installed {files.Count} files");
		_ui.Step("files", StepState.Done);

		// 7. Shortcuts, the Apps entry, the startup entry.
		_ui.Step("register", StepState.Active);
		_ui.Status(Loc.T("Ярлыки и регистрация…", "Shortcuts and registration…"));
		string exe = Path.Combine(dir, Paths.AppExe);
		Shortcuts.Create(Shortcuts.StartMenuPath, exe, Brand.DisplayName);
		if (_plan.DesktopShortcut)
		{
			Shortcuts.Create(Shortcuts.DesktopPath, exe, Brand.DisplayName);
		}
		else
		{
			Shortcuts.DeleteIfOurs(Shortcuts.DesktopPath, dir);
		}
		long size = Paths.SizeOf(dir);
		Registration.WriteUninstallEntry(dir, _payload.Info.Version, size);
		Registration.SetStartup(dir, _plan.Autostart);
		Native.SHChangeNotify(Native.SHCNE_ASSOCCHANGED, 0, 0, 0);
		Log($"Registered: start menu {Shortcuts.StartMenuPath}, desktop {_plan.DesktopShortcut}, autostart {_plan.Autostart}, {size} bytes");
		_ui.Step("register", StepState.Done);
		_ui.Progress(1);
	}

	/// <summary>Unpacks app/** into <paramref name="staging"/>; returns the relative paths.</summary>
	private List<string> Unpack(string staging)
	{
		List<string> files = new List<string>();
		using ZipArchive zip = _payload.OpenZip();
		List<ZipArchiveEntry> entries = zip.Entries.Where(e => e.FullName.StartsWith("app/", StringComparison.Ordinal) && e.Name.Length > 0).ToList();
		long total = Math.Max(1, entries.Sum(e => e.Length));
		long done = 0;
		string root = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
		foreach (ZipArchiveEntry entry in entries)
		{
			string rel = entry.FullName.Substring(4).Replace('/', Path.DirectorySeparatorChar);
			string target = Path.GetFullPath(Path.Combine(staging, rel));
			if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase) || rel.Equals(Paths.RecordFile, StringComparison.OrdinalIgnoreCase) || rel.Equals(Paths.UninstallerExe, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			Directory.CreateDirectory(Path.GetDirectoryName(target)!);
			entry.ExtractToFile(target, overwrite: true);
			files.Add(rel);
			done += entry.Length;
			_ui.Progress(0.6 * done / total);
		}
		if (!files.Contains(Paths.AppExe, StringComparer.OrdinalIgnoreCase))
		{
			throw new InvalidDataException("The package has no " + Paths.AppExe);
		}
		return files;
	}

	private void CopyUninstaller(string target)
	{
		string self = Environment.ProcessPath ?? throw new IOException("Unknown installer path");
		if (Paths.SameFile(self, target))
		{
			return;
		}
		long length = _payload.BareExeLength;
		string temp = target + ".new";
		using (FileStream source = new FileStream(self, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
		using (FileStream output = new FileStream(temp, FileMode.Create, FileAccess.Write))
		{
			if (length < 0)
			{
				source.CopyTo(output);
			}
			else
			{
				byte[] buffer = new byte[1 << 20];
				long left = length;
				while (left > 0)
				{
					int read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
					if (read <= 0)
					{
						throw new EndOfStreamException();
					}
					output.Write(buffer, 0, read);
					left -= read;
				}
			}
		}
		Retry(() => File.Move(temp, target, overwrite: true), Path.GetDirectoryName(target)!);
	}

	private async Task InstallWebView2(InstallResult result, CancellationToken cancel)
	{
		string label = "Microsoft WebView2";
		_ui.Step("webview2", StepState.Active);
		if (WebView2.IsInstalled)
		{
			_ui.Step("webview2", StepState.Done, Loc.T("уже установлен", "already installed"));
			return;
		}
		while (true)
		{
			try
			{
				_ui.Status(Loc.T("Загрузка WebView2 с сайта Microsoft…", "Downloading WebView2 from Microsoft…"));
				SpeedMeter speed = new SpeedMeter();
				string path = await WebView2.DownloadBootstrapper((done, total) =>
				{
					speed.Add(done);
					_ui.Progress(total > 0 ? (double)done / total : -1);
					_ui.Detail(total > 0 ? Loc.Of(done, total) + " · " + Loc.Speed(speed.BytesPerSecond) : Loc.Size(done));
				}, Log, cancel).ConfigureAwait(false);
				_ui.Status(Loc.T("Установка WebView2. Это может занять пару минут…", "Installing WebView2. This can take a couple of minutes…"));
				_ui.Detail("");
				_ui.Progress(-1);
				if (await WebView2.RunBootstrapper(path, Log, cancel).ConfigureAwait(false))
				{
					_ui.Step("webview2", StepState.Done);
					return;
				}
				throw new IOException(Loc.T("Установщик WebView2 завершился, но WebView2 не найден.", "The WebView2 installer finished, but WebView2 is not there."));
			}
			catch (OperationCanceledException)
			{
				result.Cancelled = true;
				result.Skipped.Add(label);
				_ui.Step("webview2", StepState.Skipped);
				return;
			}
			catch (Exception ex)
			{
				Log("WebView2 failed: " + ex.Message);
				if (!await _ui.AskRetry(label, ex.Message).ConfigureAwait(false))
				{
					result.Skipped.Add(label);
					_ui.Step("webview2", StepState.Skipped);
					return;
				}
			}
		}
	}

	private async Task RunDownloads(string dir, InstallResult result, CancellationToken cancel)
	{
		if (_plan.Downloads.Count == 0)
		{
			return;
		}
		_ui.Status(Loc.T("Подготовка загрузки…", "Preparing downloads…"));
		_ui.Progress(-1);
		// What is missing right now, as the installed app sees it (an upgrade may have it all already).
		IReadOnlyList<DownloadItem> now = await Task.Run(() => ModelDownloads.List(dir, Log)).ConfigureAwait(false) ?? _payload.Items;
		Dictionary<string, DownloadItem> byId = now.ToDictionary(i => i.Id, StringComparer.Ordinal);
		List<string> todo = new List<string>();
		foreach (string id in _plan.Downloads)
		{
			if (byId.TryGetValue(id, out DownloadItem? item) && item.Ready)
			{
				_ui.Step(id, StepState.Done, Loc.T("уже загружено", "already downloaded"));
			}
			else
			{
				todo.Add(id);
			}
		}
		long total = Math.Max(1, todo.Sum(id => byId.TryGetValue(id, out DownloadItem? i) ? Math.Max(i.Bytes, 1) : 1));
		long finished = 0;
		SpeedMeter speed = new SpeedMeter();
		for (int index = 0; index < todo.Count; index++)
		{
			string id = todo[index];
			string label = _labelOf(id);
			long itemBytes = byId.TryGetValue(id, out DownloadItem? known) ? Math.Max(known.Bytes, 1) : 1;
			if (cancel.IsCancellationRequested)
			{
				result.Skipped.Add(label);
				_ui.Step(id, StepState.Skipped);
				continue;
			}
			_ui.Step(id, StepState.Active);
			int attempt = 0;
			while (true)
			{
				attempt++;
				try
				{
					_ui.Status(Loc.T("Загрузка: ", "Downloading: ") + label);
					speed.Reset();
					long before = finished;
					await ModelDownloads.Run(dir, id, p =>
					{
						speed.Add(p.Done);
						double part = p.Total > 0 ? Math.Clamp((double)p.Done / p.Total, 0, 1) : 0;
						long overall = before + (long)(itemBytes * part);
						_ui.Progress((double)overall / total);
						string detail = Loc.Of(overall, total);
						if (speed.BytesPerSecond > 1000)
						{
							detail += " · " + Loc.Speed(speed.BytesPerSecond);
							detail += " · " + Loc.T("осталось ", "") + Loc.Remaining(TimeSpan.FromSeconds((total - overall) / speed.BytesPerSecond)) + Loc.T("", " left");
						}
						_ui.Detail(detail);
						if (p.Title.Length > 0)
						{
							_ui.Status(Loc.T("Загрузка: ", "Downloading: ") + label + " — " + p.Title);
						}
					}, Log, cancel).ConfigureAwait(false);
					finished = before + itemBytes;
					_ui.Step(id, StepState.Done);
					break;
				}
				catch (OperationCanceledException)
				{
					result.Cancelled = true;
					result.Skipped.Add(label);
					_ui.Step(id, StepState.Skipped);
					break;
				}
				catch (Exception ex)
				{
					Log($"{id} attempt {attempt} failed: {ex.Message}");
					if (attempt < 3)
					{
						_ui.Status(Loc.T($"Не получилось загрузить «{label}», пробуем ещё раз…", $"Could not download “{label}”, trying again…"));
						try
						{
							await Task.Delay(TimeSpan.FromSeconds(attempt * 3), cancel).ConfigureAwait(false);
						}
						catch (OperationCanceledException)
						{
							result.Cancelled = true;
							result.Skipped.Add(label);
							_ui.Step(id, StepState.Skipped);
							break;
						}
						continue;
					}
					_ui.Step(id, StepState.Failed);
					if (await _ui.AskRetry(label, ex.Message).ConfigureAwait(false))
					{
						attempt = 0;
						_ui.Step(id, StepState.Active);
						continue;
					}
					result.Skipped.Add(label);
					_ui.Step(id, StepState.Skipped);
					finished += itemBytes;
					break;
				}
			}
		}
		_ui.Detail("");
	}

	/// <summary>File operations on files Moku may still hold for a moment.</summary>
	private static void Retry(Action action, string installDir)
	{
		for (int attempt = 1; ; attempt++)
		{
			try
			{
				action();
				return;
			}
			catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && attempt < 12)
			{
				if (attempt == 6)
				{
					AppProcesses.Close(installDir, SetupLog.Write, CancellationToken.None);
				}
				Thread.Sleep(250 * attempt);
			}
		}
	}

	internal static void TryDelete(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				File.SetAttributes(path, FileAttributes.Normal);
				File.Delete(path);
			}
		}
		catch (Exception ex)
		{
			SetupLog.Write("Could not delete " + path + ": " + ex.Message);
		}
	}

	internal static void DeleteTree(string dir)
	{
		try
		{
			if (Directory.Exists(dir))
			{
				Directory.Delete(dir, recursive: true);
			}
		}
		catch (Exception ex)
		{
			SetupLog.Write("Could not delete " + dir + ": " + ex.Message);
		}
	}

	/// <summary>Removes the now-empty folders that held <paramref name="files"/>, deepest first, never <paramref name="root"/> itself.</summary>
	internal static void DeleteEmptyDirs(string root, IEnumerable<string> files)
	{
		IEnumerable<string> dirs = files.Select(f => Path.GetDirectoryName(f) ?? "").Where(d => d.Length > 0).SelectMany(Ancestors).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(d => d.Length);
		foreach (string rel in dirs)
		{
			string full = Path.Combine(root, rel);
			try
			{
				if (Directory.Exists(full) && !Directory.EnumerateFileSystemEntries(full).Any())
				{
					Directory.Delete(full);
				}
			}
			catch (Exception)
			{
			}
		}
	}

	private static IEnumerable<string> Ancestors(string rel)
	{
		for (string? d = rel; !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d))
		{
			yield return d;
		}
	}
}
