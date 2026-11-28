using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using Moku.Core.Rules;

namespace Moku.Core.Performance;

/// <summary>
/// Process names the automatic mode knows without measuring. Games themselves come from the game detector
/// (library folders, emulators, the user's per-app rules); this adds tools that keep the GPU or CPU pegged
/// on purpose, and game launchers, which count as a game only while they are fullscreen (Steam Big Picture,
/// Playnite's fullscreen mode) and are light otherwise.
/// </summary>
public static class HeavyApps
{
	private static readonly FrozenSet<string> Heavy = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"blender", "furmark", "furmark_gui", "3dmark", "3dmarkcpu", "superposition", "heaven", "valley", "occt",
		"prime95", "cinebench", "y-cruncher", "handbrake", "resolve", "adobe premiere pro", "afterfx",
		"unrealeditor", "unity", "houdini", "houdinifx", "maya", "3dsmax", "c4d", "topaz video ai", "kritarunner"
	}.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

	private static readonly FrozenSet<string> Launchers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"steam", "steamwebhelper", "epicgameslauncher", "battle.net", "riotclientservices", "riotclientux",
		"eadesktop", "ubisoftconnect", "upc", "galaxyclient", "rockstarlauncher", "playnite.fullscreenapp",
		"hoyoplay", "xboxpcapp", "gamebar"
	}.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

	public static bool IsHeavy(string? process)
	{
		string name = AppRules.NormalizeProcess(process);
		return name.Length > 0 && Heavy.Contains(name);
	}

	public static bool IsLauncher(string? process)
	{
		string name = AppRules.NormalizeProcess(process);
		return name.Length > 0 && Launchers.Contains(name);
	}

	/// <summary>True when <paramref name="process"/> is on the user's exception list (names with or without .exe or a path).</summary>
	public static bool IsListed(IReadOnlyCollection<string>? list, string? process)
	{
		if (list == null || list.Count == 0)
		{
			return false;
		}
		string name = AppRules.NormalizeProcess(process);
		if (name.Length == 0)
		{
			return false;
		}
		foreach (string entry in list)
		{
			if (AppRules.NormalizeProcess(entry) == name)
			{
				return true;
			}
		}
		return false;
	}
}
