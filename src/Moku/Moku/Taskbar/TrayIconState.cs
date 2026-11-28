using SkiaSharp;

namespace Moku.Taskbar;

public sealed record TrayIconState(string Id, string Title, SKImage? Icon, bool Shown)
{
	// What the user's choice to show or hide the icon is remembered by: its program's file name, the way Windows'
	// own tray settings name it. Empty when the icon has no program to name it by.
	public string Key { get; init; } = "";
}
