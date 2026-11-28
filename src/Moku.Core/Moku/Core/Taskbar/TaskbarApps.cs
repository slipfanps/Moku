using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Moku.Core.Taskbar;

public static class TaskbarApps
{
	private const string AppsFolder = "shell:AppsFolder\\";

	public static string KeyFor(string? appId, string? programPath)
	{
		return Normalise(string.IsNullOrWhiteSpace(appId) ? programPath : appId);
	}

	public static string? IconSource(string? packagedAppId, string? windowAppId, string? programPath)
	{
		if (!string.IsNullOrWhiteSpace(packagedAppId))
		{
			return "shell:AppsFolder\\" + packagedAppId;
		}
		if (IsFrameHost(programPath) && !string.IsNullOrWhiteSpace(windowAppId))
		{
			return "shell:AppsFolder\\" + windowAppId.Trim();
		}
		return programPath;
	}

	public static bool IsFrameHost(string? programPath)
	{
		return string.Equals(Path.GetFileName(programPath), "ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
	}

	public static IReadOnlyList<TaskbarApp> Arrange(IReadOnlyList<PinnedApp> pins, IReadOnlyList<TaskWindow> windows)
	{
		Dictionary<string, List<TaskWindow>> dictionary = new Dictionary<string, List<TaskWindow>>();
		List<string> list = new List<string>();
		foreach (TaskWindow window in windows)
		{
			string text = Normalise(window.AppKey);
			if (!dictionary.TryGetValue(text, out var value))
			{
				value = (dictionary[text] = new List<TaskWindow>());
				list.Add(text);
			}
			value.Add(window);
		}
		List<TaskbarApp> list3 = new List<TaskbarApp>();
		HashSet<string> hashSet = new HashSet<string>();
		foreach (PinnedApp pin in pins)
		{
			string text2 = Normalise(pin.AppKey);
			if (hashSet.Add(text2))
			{
				list3.Add(new TaskbarApp(text2, pin.Name, pin.LaunchPath, dictionary.GetValueOrDefault(text2) ?? new List<TaskWindow>(), IsPinned: true));
			}
		}
		foreach (string item in list)
		{
			if (!hashSet.Contains(item))
			{
				List<TaskWindow> list4 = dictionary[item];
				list3.Add(new TaskbarApp(item, list4[0].Title, null, list4, IsPinned: false));
			}
		}
		return list3;
	}

	public static TaskbarAppAction OnClick(TaskbarApp app)
	{
		IReadOnlyList<TaskWindow> windows = app.Windows;
		if (windows.Count == 0)
		{
			return new TaskbarAppAction(TaskbarAppActionKind.Launch, 0);
		}
		int num = IndexOfActive(windows);
		if (num >= 0)
		{
			if (windows.Count != 1)
			{
				return new TaskbarAppAction(TaskbarAppActionKind.Activate, windows[(num + 1) % windows.Count].Handle);
			}
			return new TaskbarAppAction(TaskbarAppActionKind.Minimize, windows[0].Handle);
		}
		TaskWindow taskWindow = windows.FirstOrDefault((TaskWindow w) => !w.IsMinimized) ?? windows[0];
		return new TaskbarAppAction(TaskbarAppActionKind.Activate, taskWindow.Handle);
	}

	private static int IndexOfActive(IReadOnlyList<TaskWindow> windows)
	{
		for (int i = 0; i < windows.Count; i++)
		{
			if (windows[i].IsActive && !windows[i].IsMinimized)
			{
				return i;
			}
		}
		return -1;
	}

	private static string Normalise(string? key)
	{
		return (key ?? "").Trim().ToLowerInvariant();
	}
}
