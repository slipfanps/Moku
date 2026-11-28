using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Moku.Core.Taskbar;
using SkiaSharp;

namespace Moku.Taskbar;

public sealed record ShellState(IReadOnlyList<TaskWindow> Windows, IReadOnlyList<TrayIconState> Tray, IReadOnlyDictionary<string, SKImage> AppIcons, IReadOnlyDictionary<string, RunningApp> Running, IReadOnlySet<string> IconsLoading, bool AllIconsLoading = false)
{
	public static readonly IReadOnlySet<string> NoneLoading = new HashSet<string>();

	public static readonly ShellState Empty = new ShellState(Array.Empty<TaskWindow>(), Array.Empty<TrayIconState>(), new Dictionary<string, SKImage>(), new Dictionary<string, RunningApp>(), NoneLoading, AllIconsLoading: true);

	public bool IconLoading(string appKey)
	{
		if (!AllIconsLoading)
		{
			return IconsLoading.Contains(appKey);
		}
		return true;
	}

	[CompilerGenerated]
	private ShellState(ShellState original)
	{
		Windows = original.Windows;
		Tray = original.Tray;
		AppIcons = original.AppIcons;
		Running = original.Running;
		IconsLoading = original.IconsLoading;
		AllIconsLoading = original.AllIconsLoading;
	}
}
