using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Moku.Core.Integrations;

public static partial class VideoThumbnail
{
	public const int SmallSide = 400;

	private static readonly string[] Browsers = new string[5] { "Chrome", "MSEdge", "Brave", "Vivaldi", "Opera" };

	[GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
	private static partial Regex VideoIdShape();

	public static bool IsBrowser(string? appId)
	{
		if (appId != null && appId.Length > 0)
		{
			return Browsers.Any((string b) => appId.Contains(b, StringComparison.OrdinalIgnoreCase));
		}
		return false;
	}

	public static bool IsSmall(int width, int height)
	{
		return Math.Max(width, height) < 400;
	}

	public static bool TitleMatches(string? windowTitle, string? mediaTitle)
	{
		if (mediaTitle != null && mediaTitle.Length > 2 && windowTitle != null && windowTitle.Length > 0)
		{
			return windowTitle.Contains(mediaTitle.Trim(), StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	public static string? YouTubeId(string? address)
	{
		if (string.IsNullOrWhiteSpace(address))
		{
			return null;
		}
		string text = address.Trim();
		if (!text.Contains("://", StringComparison.Ordinal))
		{
			text = "https://" + text;
		}
		if (!Uri.TryCreate(text, UriKind.Absolute, out Uri result))
		{
			return null;
		}
		string text2 = result.Host.ToLowerInvariant();
		string text3 = null;
		if (text2 == "youtu.be")
		{
			text3 = result.AbsolutePath.Trim('/');
		}
		else if (text2 == "youtube.com" || text2.EndsWith(".youtube.com", StringComparison.Ordinal))
		{
			string absolutePath = result.AbsolutePath;
			if (absolutePath.Equals("/watch", StringComparison.OrdinalIgnoreCase))
			{
				text3 = Query(result.Query, "v");
			}
			else if (absolutePath.StartsWith("/shorts/", StringComparison.OrdinalIgnoreCase) || absolutePath.StartsWith("/live/", StringComparison.OrdinalIgnoreCase))
			{
				text3 = absolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1);
			}
		}
		if (text3 == null || !VideoIdShape().IsMatch(text3))
		{
			return null;
		}
		return text3;
	}

	public static IReadOnlyList<string> Addresses(string videoId)
	{
		return new _003C_003Ez__ReadOnlyArray<string>(new string[3]
		{
			"https://i.ytimg.com/vi/" + videoId + "/maxresdefault.jpg",
			"https://i.ytimg.com/vi/" + videoId + "/sddefault.jpg",
			"https://i.ytimg.com/vi/" + videoId + "/hqdefault.jpg"
		});
	}

	private static string? Query(string query, string name)
	{
		string[] array = query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
		foreach (string text in array)
		{
			int num = text.IndexOf('=', StringComparison.Ordinal);
			if (num > 0 && text.Substring(0, num) == name)
			{
				return Uri.UnescapeDataString(text.Substring(num + 1));
			}
		}
		return null;
	}
}
