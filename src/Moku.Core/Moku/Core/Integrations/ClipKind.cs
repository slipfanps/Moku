using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Moku.Core.Integrations;

public readonly record struct ClipKind(ClipType Type, string Detail, uint Rgb = 0u)
{
	private static readonly Regex HexColour = new Regex("^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$", RegexOptions.CultureInvariant);

	private static readonly Regex RgbColour = new Regex("^rgba?\\(\\s*(\\d{1,3})\\s*,\\s*(\\d{1,3})\\s*,\\s*(\\d{1,3})\\s*(?:,\\s*[\\d.]+\\s*)?\\)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex WindowsPath = new Regex("^(?:[a-zA-Z]:\\\\|\\\\\\\\[^\\\\]+\\\\)[^\\r\\n<>\"|?*]*$", RegexOptions.CultureInvariant);

	private static readonly string[] Commands = new string[23]
	{
		"git", "npm", "npx", "pnpm", "yarn", "dotnet", "cd", "ls", "cargo", "pip",
		"python", "node", "docker", "kubectl", "winget", "choco", "curl", "ssh", "claude", "codex",
		"sudo", "powershell", "pwsh"
	};

	public static ClipKind Of(string text)
	{
		string text2 = text.Trim();
		if (text2.Length == 0)
		{
			return new ClipKind(ClipType.Text, "0");
		}
		if (!text2.Contains('\n') && !text2.Contains(' '))
		{
			if (Uri.TryCreate(text2.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? ("https://" + text2) : text2, UriKind.Absolute, out Uri result) && (result.Scheme == Uri.UriSchemeHttp || result.Scheme == Uri.UriSchemeHttps) && result.Host.Contains('.'))
			{
				return new ClipKind(ClipType.Link, result.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? result.Host.Substring(4) : result.Host);
			}
			if (HexColour.IsMatch(text2))
			{
				return new ClipKind(ClipType.Colour, text2.ToUpperInvariant(), HexRgb(text2.Substring(1)));
			}
		}
		Match rgb = RgbColour.Match(text2);
		if (rgb != null && rgb.Success)
		{
			int[] array = (from i in Enumerable.Range(1, 3)
				select Math.Clamp(int.Parse(rgb.Groups[i].Value, CultureInfo.InvariantCulture), 0, 255)).ToArray();
			return new ClipKind(ClipType.Colour, text2, (uint)((array[0] << 16) | (array[1] << 8) | array[2]));
		}
		if (!text2.Contains('\n') && WindowsPath.IsMatch(text2))
		{
			string fileName = Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(text2) ?? text2));
			return new ClipKind(ClipType.Path, (fileName.Length > 0) ? fileName : text2.Substring(0, Math.Min(3, text2.Length)));
		}
		if (LooksLikeCode(text2))
		{
			return new ClipKind(ClipType.Code, text2.Contains('\n') ? "code" : "command");
		}
		return new ClipKind(ClipType.Text, text2.Length.ToString(CultureInfo.InvariantCulture));
	}

	private static bool LooksLikeCode(string t)
	{
		string value = t.Split(new char[3] { ' ', '\n', '\t' }, 2)[0].ToLowerInvariant();
		if (((ReadOnlySpan<string>)Commands).Contains(value))
		{
			return true;
		}
		if (!t.Contains('\n'))
		{
			return false;
		}
		int num = t.Count(delegate(char c)
		{
			switch (c)
			{
			case '(':
			case ')':
			case ';':
			case '<':
			case '=':
			case '>':
			case '{':
			case '}':
				return true;
			default:
				return false;
			}
		});
		if (num >= 4)
		{
			return num * 25 >= t.Length;
		}
		return false;
	}

	private static uint HexRgb(string hex)
	{
		if (hex.Length == 3)
		{
			hex = string.Concat(hex.Select((char c) => $"{c}{c}"));
		}
		return uint.Parse(hex.Substring(0, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
	}
}
