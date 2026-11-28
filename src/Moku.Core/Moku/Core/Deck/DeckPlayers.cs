using System;
using System.Collections.Generic;

namespace Moku.Core.Deck;

public static class DeckPlayers
{
	private const ushort Alt = 18;

	private const ushort Enter = 13;

	private const ushort Shift = 16;

	private const ushort Win = 91;

	private const ushort F = 70;

	private const ushort F11 = 122;

	private static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "zen" };

	private static readonly HashSet<string> LetterFPlayers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "vlc", "mpv", "mpvnet", "kodi", "plex", "netflix", "stremio" };

	private static readonly HashSet<string> Sessionless = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "AppleTV" };

	private const string StoreAppHost = "ApplicationFrameHost";

	public static bool SessionIsInFront(string process, string sessionApp)
	{
		if (process.Length > 0)
		{
			return sessionApp.Contains(process, StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	public static bool TransportThroughSession(string process, bool hasSession)
	{
		if (hasSession)
		{
			return !Sessionless.Contains(process);
		}
		return false;
	}

	public static bool PlayThroughSession(string process, bool hasSession, string sessionApp)
	{
		if (hasSession)
		{
			if (!SessionIsInFront(process, sessionApp))
			{
				return !IsPlayerOrBrowser(process);
			}
			return true;
		}
		return false;
	}

	private static bool IsPlayerOrBrowser(string process)
	{
		if (!Browsers.Contains(process) && !LetterFPlayers.Contains(process) && !Sessionless.Contains(process))
		{
			return process == "ApplicationFrameHost";
		}
		return true;
	}

	public static IReadOnlyList<ushort[]> FullScreenKeys(string process)
	{
		if (Sessionless.Contains(process))
		{
			return Array.Empty<ushort[]>();
		}
		if (Browsers.Contains(process))
		{
			return new _003C_003Ez__ReadOnlyArray<ushort[]>(new ushort[2][]
			{
				new ushort[1] { 70 },
				new ushort[1] { 122 }
			});
		}
		if (LetterFPlayers.Contains(process))
		{
			return new _003C_003Ez__ReadOnlyArray<ushort[]>(new ushort[2][]
			{
				new ushort[1] { 70 },
				new ushort[1] { 122 }
			});
		}
		if (process == "ApplicationFrameHost")
		{
			return new _003C_003Ez__ReadOnlyArray<ushort[]>(new ushort[2][]
			{
				new ushort[3] { 91, 16, 13 },
				new ushort[1] { 122 }
			});
		}
		return new _003C_003Ez__ReadOnlyArray<ushort[]>(new ushort[2][]
		{
			new ushort[1] { 122 },
			new ushort[2] { 18, 13 }
		});
	}
}
