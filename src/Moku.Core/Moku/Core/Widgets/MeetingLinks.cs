using System;
using System.Text.RegularExpressions;

namespace Moku.Core.Widgets;

public static partial class MeetingLinks
{
	private static readonly (string Host, string? Path, string Service)[] Services = new(string, string, string)[16]
	{
		("zoom.us", "/j/", "Zoom"),
		("zoom.us", "/my/", "Zoom"),
		("zoom.us", "/s/", "Zoom"),
		("zoomgov.com", "/j/", "Zoom"),
		("teams.microsoft.com", "/l/meetup-join", "Teams"),
		("teams.microsoft.com", "/meet/", "Teams"),
		("teams.live.com", "/meet/", "Teams"),
		("meet.google.com", null, "Google Meet"),
		("webex.com", null, "Webex"),
		("meet.goto.com", null, "GoTo"),
		("gotomeeting.com", "/join/", "GoTo"),
		("whereby.com", null, "Whereby"),
		("meet.jit.si", null, "Jitsi"),
		("chime.aws", null, "Chime"),
		("bluejeans.com", null, "BlueJeans"),
		("around.co", null, "Around")
	};

	[GeneratedRegex("https://[^\\s<>\"'\\\\)\\]]+", RegexOptions.IgnoreCase)]
	private static partial Regex Url();

	public static string Find(params string?[] texts)
	{
		foreach (string text in texts)
		{
			if (string.IsNullOrEmpty(text))
			{
				continue;
			}
			foreach (Match item in Url().Matches(text))
			{
				string text2 = item.Value.TrimEnd('.', ',', ';', '>');
				if (ServiceOf(text2) != null)
				{
					return text2;
				}
			}
		}
		return "";
	}

	public static string? ServiceOf(string url)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out Uri result) || result.Scheme != Uri.UriSchemeHttps)
		{
			return null;
		}
		(string, string, string)[] services = Services;
		for (int i = 0; i < services.Length; i++)
		{
			var (text, text2, result2) = services[i];
			if ((result.Host.Equals(text, StringComparison.OrdinalIgnoreCase) || result.Host.EndsWith("." + text, StringComparison.OrdinalIgnoreCase)) && ((text2 == null) ? (result.AbsolutePath.Length > 1) : result.AbsolutePath.StartsWith(text2, StringComparison.OrdinalIgnoreCase)))
			{
				return result2;
			}
		}
		return null;
	}
}
