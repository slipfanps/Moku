using System.Text.RegularExpressions;

namespace Moku.Core.Integrations;

public static partial class ChromeStore
{
	public static string? ExtensionId(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		Match match = IdPattern().Match(text.Trim());
		if (!match.Success)
		{
			return null;
		}
		return match.Value;
	}

	public static string DownloadUrl(string id, string browserVersion = "131.0.0.0")
	{
		return $"https://clients2.google.com/service/update2/crx?response=redirect&prodversion={browserVersion}&acceptformat=crx2,crx3&x=id%3D{id}%26uc";
	}

	[GeneratedRegex("(?<![a-z])[a-p]{32}(?![a-z])")]
	private static partial Regex IdPattern();
}
