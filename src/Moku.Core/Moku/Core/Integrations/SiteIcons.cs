using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Moku.Core.Integrations;

public static partial class SiteIcons
{
	public sealed record Candidate(Uri Url, int Size, int Score);

	private const int AppleTouchDefault = 180;

	[GeneratedRegex("<link\\b[^>]*>", RegexOptions.IgnoreCase)]
	private static partial Regex LinkTag();

	[GeneratedRegex("([a-zA-Z-]+)\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([^\\s>]+))")]
	private static partial Regex Attribute();

	public static IReadOnlyList<Candidate> FromHtml(string html, Uri page)
	{
		List<Candidate> list = new List<Candidate>();
		foreach (Match item in LinkTag().Matches(html))
		{
			Dictionary<string, string> dictionary = Attributes(item.Value);
			string text = dictionary.GetValueOrDefault("rel", "").ToLowerInvariant();
			string valueOrDefault = dictionary.GetValueOrDefault("href", "");
			if (valueOrDefault.Length == 0 || IsSvg(valueOrDefault, dictionary.GetValueOrDefault("type", "")))
			{
				continue;
			}
			Uri result;
			bool flag = !Uri.TryCreate(page, WebUtility.HtmlDecode(valueOrDefault.Trim()), out result);
			if (!flag)
			{
				string scheme = result.Scheme;
				bool flag2 = ((scheme == "http" || scheme == "https") ? true : false);
				flag = !flag2;
			}
			if (!flag)
			{
				int num = Largest(dictionary.GetValueOrDefault("sizes", ""));
				string[] array = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
				if (array.Any((string w) => w.StartsWith("apple-touch-icon", StringComparison.Ordinal)))
				{
					list.Add(new Candidate(result, (num > 0) ? num : 180, 2000 + ((num > 0) ? num : 180)));
				}
				else if (((ReadOnlySpan<string>)array).Contains("icon"))
				{
					list.Add(new Candidate(result, num, 1000 + ((num > 0) ? num : 16)));
				}
			}
		}
		List<Candidate> list2 = new List<Candidate>();
		list2.AddRange(list.OrderByDescending((Candidate c) => c.Score));
		return new _003C_003Ez__ReadOnlyList<Candidate>(list2);
	}

	public static Uri? ManifestUrl(string html, Uri page)
	{
		foreach (Match item in LinkTag().Matches(html))
		{
			Dictionary<string, string> dictionary = Attributes(item.Value);
			if (((ReadOnlySpan<string>)dictionary.GetValueOrDefault("rel", "").Split(' ')).Contains("manifest", (IEqualityComparer<string>?)StringComparer.OrdinalIgnoreCase))
			{
				Uri result;
				bool flag = Uri.TryCreate(page, WebUtility.HtmlDecode(dictionary.GetValueOrDefault("href", "").Trim()), out result);
				if (flag)
				{
					string scheme = result.Scheme;
					bool flag2 = ((scheme == "http" || scheme == "https") ? true : false);
					flag = flag2;
				}
				if (flag)
				{
					return result;
				}
			}
		}
		return null;
	}

	public static IReadOnlyList<Candidate> FromManifest(string json, Uri manifest)
	{
		List<Candidate> list = new List<Candidate>();
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			if (!jsonDocument.RootElement.TryGetProperty("icons", out var value) || value.ValueKind != JsonValueKind.Array)
			{
				return list;
			}
			foreach (JsonElement item in value.EnumerateArray())
			{
				if (item.ValueKind != JsonValueKind.Object)
				{
					continue;
				}
				string text = Text(item, "src");
				if (text.Length != 0 && !IsSvg(text, Text(item, "type")))
				{
					Uri result;
					bool flag = !Uri.TryCreate(manifest, text, out result);
					if (!flag)
					{
						string scheme = result.Scheme;
						bool flag2 = ((scheme == "http" || scheme == "https") ? true : false);
						flag = !flag2;
					}
					if (!flag)
					{
						int num = Largest(Text(item, "sizes"));
						bool flag3 = Text(item, "purpose").Contains("maskable", StringComparison.OrdinalIgnoreCase);
						list.Add(new Candidate(result, num, 1500 + Math.Min(num, 512) - (flag3 ? 1 : 0)));
					}
				}
			}
		}
		catch (JsonException)
		{
		}
		List<Candidate> list2 = new List<Candidate>();
		list2.AddRange(list.OrderByDescending((Candidate c) => c.Score));
		return new _003C_003Ez__ReadOnlyList<Candidate>(list2);
	}

	public static IReadOnlyList<Candidate> Defaults(Uri page)
	{
		return new _003C_003Ez__ReadOnlyArray<Candidate>(new Candidate[2]
		{
			new Candidate(new Uri(page, "/apple-touch-icon.png"), 180, 500),
			new Candidate(new Uri(page, "/favicon.ico"), 0, 100)
		});
	}

	public static int Largest(string sizes)
	{
		int num = 0;
		string[] array = sizes.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		foreach (string text in array)
		{
			int num2 = text.IndexOfAny(new char[2] { 'x', 'X' });
			if (num2 > 0 && int.TryParse(text.Substring(0, num2), out var result) && int.TryParse(text.Substring(num2 + 1), out var result2))
			{
				num = Math.Max(num, Math.Min(result, result2));
			}
		}
		return num;
	}

	private static bool IsSvg(string href, string type)
	{
		if (!type.Contains("svg", StringComparison.OrdinalIgnoreCase) && !href.Split('?', '#')[0].EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
		{
			return href.StartsWith("data:", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private static Dictionary<string, string> Attributes(string tag)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (Match item in Attribute().Matches(tag))
		{
			dictionary.TryAdd(item.Groups[1].Value, item.Groups[2].Success ? item.Groups[2].Value : (item.Groups[3].Success ? item.Groups[3].Value : item.Groups[4].Value));
		}
		return dictionary;
	}

	private static string Text(JsonElement e, string name)
	{
		if (!e.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return "";
		}
		return value.GetString() ?? "";
	}
}
