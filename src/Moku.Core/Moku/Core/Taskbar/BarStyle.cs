using System;

namespace Moku.Core.Taskbar;

// How the bottom bar lays itself out; stored in the settings as its key.
public enum BarStyle
{
	Grouped,
	Dock,
	Minimal,
	MacOS
}

public static class BarStyles
{
	public const string GroupedKey = "grouped";

	public const string DockKey = "dock";

	public const string MinimalKey = "minimal";

	public const string MacOSKey = "macos";

	public static BarStyle Parse(string? key)
	{
		if (string.Equals(key, MacOSKey, StringComparison.OrdinalIgnoreCase))
		{
			return BarStyle.MacOS;
		}
		if (string.Equals(key, DockKey, StringComparison.OrdinalIgnoreCase))
		{
			return BarStyle.Dock;
		}
		if (string.Equals(key, MinimalKey, StringComparison.OrdinalIgnoreCase))
		{
			return BarStyle.Minimal;
		}
		return BarStyle.Grouped;
	}

	// The style's name in Settings and onboarding, as an English key for Loc.T. The names say which Dock floats: "dock"
	// sits on the screen's edge, "macos" floats just above it. The stored keys stay as they are.
	public static string EnglishName(BarStyle style)
	{
		return style switch
		{
			BarStyle.Dock => "Dock at the edge",
			BarStyle.MacOS => "Floating Dock",
			BarStyle.Minimal => "Minimal",
			_ => "Grouped",
		};
	}

	public static string KeyOf(BarStyle style)
	{
		return style switch
		{
			BarStyle.Dock => DockKey,
			BarStyle.Minimal => MinimalKey,
			BarStyle.MacOS => MacOSKey,
			_ => GroupedKey,
		};
	}
}
