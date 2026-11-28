using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Media;

public static class LyricsSource
{
	private static readonly string[] Browsers = new string[11]
	{
		"chrome", "msedge", "firefox", "308046B0AF4A39CB", "brave", "opera", "vivaldi", "TheBrowserCompany", "zen.exe", "yandex",
		"msedgewebview2"
	};

	private static readonly string[] MusicSites = new string[14]
	{
		"music.youtube.com", "spotify.com", "soundcloud.com", "music.apple.com", "deezer.com", "tidal.com", "bandcamp.com", "pandora.com", "audiomack.com", "anghami.com",
		"jiosaavn.com", "gaana.com", "boomplay.com", "qobuz.com"
	};

	private static readonly string[] MusicTabMarks = new string[3] { "on SoundCloud", "| Bandcamp", "| Audiomack" };

	public static bool IsMusic(string appId, string album, string? pageHost, IReadOnlyList<string> browserTitles)
	{
		if (pageHost != null && pageHost.Length > 0)
		{
			return IsMusicSite(pageHost);
		}
		if (!IsBrowser(appId))
		{
			return true;
		}
		if (album.Trim().Length > 0)
		{
			return true;
		}
		return browserTitles.Any((string t) => MusicTabMarks.Any((string m) => t.Contains(m, StringComparison.OrdinalIgnoreCase)));
	}

	public static bool IsBrowser(string appId)
	{
		return Browsers.Any((string b) => appId.Contains(b, StringComparison.OrdinalIgnoreCase));
	}

	private static bool IsMusicSite(string host)
	{
		host = host.Trim().ToLowerInvariant();
		if (host.StartsWith("music.amazon.", StringComparison.Ordinal))
		{
			return true;
		}
		return MusicSites.Any((string site) => host == site || host.EndsWith("." + site, StringComparison.Ordinal));
	}
}
