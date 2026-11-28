using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moku.Core.Taskbar;
using Moku.Platform;

namespace Moku.Taskbar;

internal static class TaskbarPins
{
	private const string AppsFolder = "shell:AppsFolder\\";

	public static string WindowsPinFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft\\Internet Explorer\\Quick Launch\\User Pinned\\TaskBar");

	public static IReadOnlyList<TaskbarPin> FromWindows()
	{
		try
		{
			if (!Directory.Exists(WindowsPinFolder))
			{
				return Array.Empty<TaskbarPin>();
			}
			return (from path in Directory.GetFiles(WindowsPinFolder, "*.lnk").Order<string>(StringComparer.OrdinalIgnoreCase)
				select new TaskbarPin(path, Path.GetFileNameWithoutExtension(path))).ToArray();
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Taskbar: Windows' pins could not be read: " + ex.Message);
			return Array.Empty<TaskbarPin>();
		}
	}

	public static (IReadOnlyList<PinnedApp> Pins, IReadOnlyDictionary<string, string> Aliases) Resolve(IReadOnlyList<TaskbarPin> pins)
	{
		List<PinnedApp> list = new List<PinnedApp>(pins.Count);
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		foreach (TaskbarPin pin in pins)
		{
			var (text, programPath) = KeyOf(pin.Path);
			if (pin.Key.Length > 0)
			{
				text = TaskbarApps.KeyFor(pin.Key, null);
			}
			if (text.Length != 0)
			{
				list.Add(new PinnedApp(text, pin.Path, pin.Name));
				string text2 = TaskbarApps.KeyFor(null, programPath);
				if (text2.Length > 0 && text2 != text)
				{
					dictionary.TryAdd(text2, text);
				}
			}
		}
		return (Pins: list, Aliases: dictionary);
	}

	public static string KeyOf(TaskbarPin pin)
	{
		return Resolve(new global::_003C_003Ez__ReadOnlySingleElementList<TaskbarPin>(pin)).Pins.FirstOrDefault()?.AppKey ?? "";
	}

	private static (string Key, string Program) KeyOf(string path)
	{
		if (path.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
		{
			return (Key: TaskbarApps.KeyFor(path.Substring("shell:AppsFolder\\".Length), null), Program: "");
		}
		if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
		{
			return (Key: TaskbarApps.KeyFor(null, path), Program: path);
		}
		(string Target, string AppId) tuple = ShortcutInfo.Read(path);
		var (text, _) = tuple;
		return (Key: TaskbarApps.KeyFor(tuple.AppId, (text.Length > 0) ? text : path), Program: text);
	}
}
