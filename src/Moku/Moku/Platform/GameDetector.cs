using System;
using System.Collections.Generic;
using System.Linq;
using Moku.Core.Rules;

namespace Moku.Platform;

internal static class GameDetector
{
	private static readonly string[] LibraryFolders = new string[15]
	{
		"\\steamapps\\common\\", "\\epic games\\", "\\xboxgames\\", "\\riot games\\", "\\battle.net\\", "\\gog games\\", "\\gog galaxy\\games\\", "\\ea games\\", "\\electronic arts\\", "\\ubisoft\\ubisoft game launcher\\games\\",
		"\\rockstar games\\", "\\amazon games\\library\\", "\\itch\\apps\\", "\\hoyoplay\\games\\", "\\genshin impact\\"
	};

	private static readonly HashSet<string> GameProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"crosvm", "googleplaygames", "hd-player", "bluestacks", "dnplayer", "ldplayer", "mumuplayer", "mumunxmain", "nox", "noxvmhandle",
		"memu", "gameloop", "androidemulator", "robloxplayerbeta", "minecraft.windows", "fortniteclient-win64-shipping", "valorant-win64-shipping", "leagueoflegends", "league of legends", "osu!",
		"overwatch", "cs2", "dota2", "gta5", "rocketleague", "r5apex", "eldenring"
	};

	private static readonly string[] NotGames = new string[19]
	{
		"\\steam\\steam.exe", "\\steamwebhelper", "\\epicgameslauncher", "\\battle.net\\battle.net", "\\battle.net\\agent", "\\riot games\\riot client\\", "\\riotclient", "\\eadesktop", "\\ea desktop\\", "\\ubisoftconnect",
		"\\upc.exe", "\\rockstar games\\launcher\\", "\\galaxyclient", "\\amazon games\\app\\", "\\hoyoplay\\launcher", "\\wallpaper_engine\\", "\\blender\\", "unrealeditor", "\\steamvr\\"
	};

	private static readonly Dictionary<(int Pid, string Name), bool> Cache = new Dictionary<(int, string), bool>();

	private static readonly object Gate = new object();

	public static bool IsGame(int pid, string processName, nint window = 0)
	{
		if (pid <= 0)
		{
			return false;
		}
		if (JavaGames.IsJavaProcess(processName))
		{
			if (window != 0)
			{
				return IsJavaGameWindow(window);
			}
			return false;
		}
		lock (Gate)
		{
			if (Cache.TryGetValue((pid, processName), out var value))
			{
				return value;
			}
			bool flag = Decide(pid, processName);
			if (Cache.Count > 256)
			{
				Cache.Clear();
			}
			Cache[(pid, processName)] = flag;
			return flag;
		}
	}

	private static bool Decide(int pid, string processName)
	{
		if (GameProcesses.Contains(processName))
		{
			return true;
		}
		string text = PathOf(pid).ToLowerInvariant();
		if (text.Length == 0)
		{
			return false;
		}
		if (NotGames.Any(text.Contains))
		{
			return false;
		}
		if (text.Contains("\\google\\play games\\"))
		{
			return true;
		}
		return LibraryFolders.Any(text.Contains);
	}

	private static bool IsJavaGameWindow(nint window)
	{
		char[] array = new char[128];
		int classNameW = Win32.GetClassNameW(window, array, array.Length);
		string windowClass = ((classNameW > 0) ? new string(array, 0, classNameW) : "");
		int windowTextW = Win32.GetWindowTextW(window, array, array.Length);
		string title = ((windowTextW > 0) ? new string(array, 0, windowTextW) : "");
		return JavaGames.IsGameWindow(windowClass, title);
	}

	private static string PathOf(int pid)
	{
		return QueryPath(pid);
	}

	internal static string QueryPath(int pid)
	{
		nint num = Win32.OpenProcess(4096u, inheritHandle: false, (uint)pid);
		if (num == 0)
		{
			return "";
		}
		try
		{
			char[] array = new char[1024];
			uint size = (uint)array.Length;
			return Win32.QueryFullProcessImageNameW(num, 0u, array, ref size) ? new string(array, 0, (int)size) : "";
		}
		finally
		{
			Win32.CloseHandle(num);
		}
	}
}
