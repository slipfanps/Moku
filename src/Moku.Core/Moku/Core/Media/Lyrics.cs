using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Moku.Core.Media;

public static partial class Lyrics
{
	private static readonly string[] Dashes = new string[3] { " - ", " – ", " — " };

	private const int MaxTitleLength = 300;

	public const int MinSungLines = 4;

	public static readonly TimeSpan MaxLengthDifference = TimeSpan.FromSeconds(3L);

	public static readonly TimeSpan LengthJitter = TimeSpan.FromSeconds(1.5);

	public static readonly TimeSpan LongOutro = TimeSpan.FromSeconds(20L);

	public static readonly TimeSpan EndSlack = TimeSpan.FromSeconds(3L);

	private static readonly string[] Credits = new string[5] { " ft. ", " ft ", " feat. ", " feat ", " featuring " };

	private static readonly string[] ArtistJoins = new string[11]
	{
		", ", " & ", "; ", " / ", " feat. ", " feat ", " ft. ", " ft ", " featuring ", " x ",
		" with "
	};

	[GeneratedRegex("\\G\\[(\\d{1,3}):(\\d{1,2})(?:[.:](\\d{1,3}))?\\]", RegexOptions.CultureInvariant)]
	private static partial Regex Stamp();

	[GeneratedRegex("^\\[offset:\\s*([+-]?\\d+)\\s*\\]$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex OffsetTag();

	[GeneratedRegex("\\s*[\\(\\[][^\\(\\)\\[\\]]*[\\)\\]]", RegexOptions.CultureInvariant, 100)]
	private static partial Regex Bracketed();

	[GeneratedRegex("\\b(official|video|audio|lyrics?|visuali[sz]er|music|mv|hd|4k|hq|feat|ft|featuring|remaster(ed)?|explicit|clean|deluxe|bonus|edit(ion)?|version|mono|stereo|live|remix|mix|acoustic|demo|extended|soundtrack|ost)\\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 100)]
	private static partial Regex DecorationWord();

	[GeneratedRegex("^\\s*[\\(\\[]\\s*(with|from|prod\\.?)\\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 100)]
	private static partial Regex CreditGroup();

	[GeneratedRegex("^(?:.*\\bremaster(?:ed)?\\b.*|.*\\b(?:version|edit|edition|mix|remix)|live(?:\\s+(?:at|from|in|on)\\s.*|\\s+\\d{4})?|(?:taken\\s+)?from\\s+(?:the\\s+)?(?:[\"“'].*|.*\\b(?:motion\\s+picture|film|movie|soundtrack|series|musical|album)\\b.*)|bonus\\s+track|\\d{4}\\s+(?:mono|stereo|mix))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 100)]
	private static partial Regex VersionNote();

	[GeneratedRegex("^(?:mono|stereo|acoustic|demo|explicit|clean)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex BareVersionWord();

	[GeneratedRegex("^\\(\\d{1,4}\\)\\s+", RegexOptions.CultureInvariant)]
	private static partial Regex UnreadCount();

	[GeneratedRegex("\\s+[-–—]\\s+YouTube(\\s+Music)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex SiteSuffix();

	[GeneratedRegex("<\\d{1,3}:\\d{1,2}(?:[.:]\\d{1,3})?>", RegexOptions.CultureInvariant)]
	private static partial Regex WordStamp();

	public static LyricSheet? ParseLrc(string? lrc)
	{
		if (string.IsNullOrWhiteSpace(lrc))
		{
			return null;
		}
		TimeSpan offset = TimeSpan.Zero;
		List<LyricLine> list = new List<LyricLine>();
		string[] array = lrc.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			Match match = OffsetTag().Match(text);
			if (match.Success)
			{
				if (long.TryParse(match.Groups[1].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var result))
				{
					offset = TimeSpan.FromMilliseconds(Math.Clamp(result, -60000L, 60000L));
				}
				continue;
			}
			List<TimeSpan> list2 = new List<TimeSpan>();
			int num = 0;
			Match match2;
			while ((match2 = Stamp().Match(text, num)).Success)
			{
				list2.Add(ToTime(match2));
				num = match2.Index + match2.Length;
			}
			if (list2.Count == 0)
			{
				continue;
			}
			string text2 = text.Substring(num);
			if (text2.Contains('<'))
			{
				text2 = WordStamp().Replace(text2, "").Replace("  ", " ");
			}
			text2 = text2.Trim();
			foreach (TimeSpan item in list2)
			{
				list.Add(new LyricLine(item, text2));
			}
		}
		if (list.Count == 0)
		{
			return null;
		}
		return new LyricSheet((from l in list
			select l with
			{
				At = ((l.At - offset < TimeSpan.Zero) ? TimeSpan.Zero : (l.At - offset))
			} into l
			orderby l.At
			select l).ToArray(), Synced: true);
	}

	private static TimeSpan ToTime(Match m)
	{
		int minutes = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
		int seconds = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
		string text = (m.Groups[3].Success ? m.Groups[3].Value : "");
		int milliseconds = ((text.Length != 0) ? int.Parse(text.PadRight(3, '0'), CultureInfo.InvariantCulture) : 0);
		return new TimeSpan(0, 0, minutes, seconds, milliseconds);
	}

	public static LyricSheet? ParseLrclib(string? json)
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return null;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			JsonElement rootElement = jsonDocument.RootElement;
			if (rootElement.ValueKind != JsonValueKind.Object)
			{
				return null;
			}
			if (rootElement.TryGetProperty("instrumental", out var value) && value.ValueKind == JsonValueKind.True)
			{
				return null;
			}
			if (rootElement.TryGetProperty("syncedLyrics", out var value2) && value2.ValueKind == JsonValueKind.String)
			{
				LyricSheet lyricSheet = ParseLrc(value2.GetString());
				if ((object)lyricSheet != null)
				{
					return lyricSheet;
				}
			}
			if (rootElement.TryGetProperty("plainLyrics", out var value3) && value3.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value3.GetString()))
			{
				return new LyricSheet((from l in value3.GetString().Split('\n')
					select new LyricLine(TimeSpan.Zero, l.Trim())).ToArray(), Synced: false);
			}
			return null;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public static TimeSpan SteadyLength(TimeSpan held, TimeSpan reported)
	{
		if (!(held > TimeSpan.Zero) || !(reported > TimeSpan.Zero) || !((held - reported).Duration() < LengthJitter))
		{
			return reported;
		}
		return held;
	}

	public static bool IsUsable(LyricSheet? sheet)
	{
		if ((object)sheet != null && sheet.Synced)
		{
			return sheet.Lines.Count((LyricLine l) => l.Text.Length > 0) >= 4;
		}
		return false;
	}

	public static TimeSpan TailGap(LyricSheet sheet, TimeSpan duration)
	{
		if (duration <= TimeSpan.Zero)
		{
			return TimeSpan.Zero;
		}
		LyricLine lyricLine = sheet.Lines.LastOrDefault((LyricLine l) => l.Text.Length > 0);
		if ((object)lyricLine != null)
		{
			return duration - lyricLine.At;
		}
		return duration;
	}

	public static bool EndsEarly(LyricSheet sheet, TimeSpan duration)
	{
		return TailGap(sheet, duration) > LongOutro;
	}

	public static bool IsUsable(LyricSheet? sheet, TimeSpan duration)
	{
		if (!IsUsable(sheet))
		{
			return false;
		}
		if (duration <= TimeSpan.Zero)
		{
			return true;
		}
		LyricLine lyricLine = sheet.Lines.LastOrDefault((LyricLine l) => l.Text.Length > 0);
		if ((object)lyricLine != null)
		{
			return lyricLine.At <= duration + EndSlack;
		}
		return true;
	}

	public static LyricSheet? ParseLrclibSearch(string? json, TimeSpan duration, string title = "")
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return null;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			if (jsonDocument.RootElement.ValueKind != JsonValueKind.Array)
			{
				return null;
			}
			LyricSheet result = null;
			double num = double.MaxValue;
			double num2 = double.MaxValue;
			foreach (JsonElement item in jsonDocument.RootElement.EnumerateArray())
			{
				if (item.ValueKind != JsonValueKind.Object || (title.Length > 0 && (!item.TryGetProperty("trackName", out var value) || value.ValueKind != JsonValueKind.String || !SameSong(value.GetString(), title))))
				{
					continue;
				}
				LyricSheet lyricSheet = ParseLrclib(item.GetRawText());
				if ((object)lyricSheet == null || !IsUsable(lyricSheet, duration))
				{
					continue;
				}
				if (duration <= TimeSpan.Zero)
				{
					return lyricSheet;
				}
				if (!item.TryGetProperty("duration", out var value2) || value2.ValueKind != JsonValueKind.Number)
				{
					continue;
				}
				double num3 = Math.Abs(value2.GetDouble() - duration.TotalSeconds);
				if (!(num3 > MaxLengthDifference.TotalSeconds))
				{
					double totalSeconds = TailGap(lyricSheet, duration).TotalSeconds;
					if (!(totalSeconds > num2 + 0.5) && (!(Math.Abs(totalSeconds - num2) <= 0.5) || !(num3 >= num)))
					{
						result = lyricSheet;
						num = num3;
						num2 = totalSeconds;
					}
				}
			}
			return result;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public static string CleanTitle(string title)
	{
		return StripVersions(Undecorate(title));
	}

	private static string Undecorate(string title)
	{
		if (title.Length > 300)
		{
			title = title.Substring(0, 300);
		}
		title = title.Trim();
		int num = title.IndexOf(" | ", StringComparison.Ordinal);
		if (num > 0)
		{
			title = title.Substring(0, num);
		}
		string text = SiteSuffix().Replace(title, "");
		if (num > 0 || text.Length != title.Length)
		{
			title = UnreadCount().Replace(text, "");
		}
		try
		{
			title = Bracketed().Replace(title, (Match m) => (!DecorationWord().IsMatch(m.Value) && !CreditGroup().IsMatch(m.Value)) ? m.Value : "");
		}
		catch (RegexMatchTimeoutException)
		{
		}
		string[] credits = Credits;
		foreach (string value in credits)
		{
			int num2 = title.IndexOf(value, StringComparison.OrdinalIgnoreCase);
			if (num2 > 0)
			{
				(int, int)? tuple = FindDash(title.Substring(num2), last: false);
				string text2;
				if (tuple.HasValue)
				{
					(int, int) valueOrDefault = tuple.GetValueOrDefault();
					text2 = title.Substring(0, num2) + title.Substring(num2 + valueOrDefault.Item1);
				}
				else
				{
					text2 = title.Substring(0, num2);
				}
				title = text2;
			}
		}
		return title.Trim();
	}

	private static string StripVersions(string title)
	{
		while (true)
		{
			(int, int)? tuple = FindDash(title, last: true);
			if (!tuple.HasValue)
			{
				break;
			}
			(int, int) valueOrDefault = tuple.GetValueOrDefault();
			string text = title.Substring(valueOrDefault.Item1 + valueOrDefault.Item2).Trim();
			if (!IsVersionNote(text) && !BareVersionWord().IsMatch(text))
			{
				break;
			}
			title = title.Substring(0, valueOrDefault.Item1).TrimEnd();
		}
		return title;
	}

	private static (int At, int Length)? FindDash(string text, bool last)
	{
		(int, int)? result = null;
		string[] dashes = Dashes;
		foreach (string text2 in dashes)
		{
			int num = (last ? text.LastIndexOf(text2, StringComparison.Ordinal) : text.IndexOf(text2, StringComparison.Ordinal));
			if (num > 0 && (!result.HasValue || (last ? (num > result.Value.Item1) : (num < result.Value.Item1))))
			{
				result = (num, text2.Length);
			}
		}
		return result;
	}

	public static bool SameSong(string a, string b)
	{
		string text = Letters(CleanTitle(a));
		string text2 = Letters(CleanTitle(b));
		if (text.Length > 0)
		{
			return text == text2;
		}
		return false;
	}

	private static string Letters(string text)
	{
		StringBuilder stringBuilder = new StringBuilder(text.Length);
		foreach (char c in text)
		{
			if (char.IsLetterOrDigit(c))
			{
				stringBuilder.Append(char.ToLowerInvariant(c));
			}
		}
		return stringBuilder.ToString();
	}

	public static bool IsVersionNote(string text)
	{
		text = text.Trim();
		int length = text.Length;
		if ((length > 80 || length == 0) ? true : false)
		{
			return false;
		}
		try
		{
			return VersionNote().IsMatch(text);
		}
		catch (RegexMatchTimeoutException)
		{
			return false;
		}
	}

	public static string PrimaryArtist(string artist)
	{
		string text = CleanArtist(artist.Trim());
		int num = text.Length;
		string[] artistJoins = ArtistJoins;
		foreach (string text2 in artistJoins)
		{
			int num2 = text.IndexOf(text2, (text2 == " x ") ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
			if (num2 > 0 && num2 < num)
			{
				num = num2;
			}
		}
		return text.Substring(0, num).Trim();
	}

	public static bool LooksLikeChannel(string artist)
	{
		if (!artist.EndsWith("VEVO", StringComparison.OrdinalIgnoreCase))
		{
			return artist.EndsWith(" - Topic", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private static string CleanArtist(string artist)
	{
		if (!artist.EndsWith(" - Topic", StringComparison.OrdinalIgnoreCase))
		{
			return artist;
		}
		int length = " - Topic".Length;
		return artist.Substring(0, artist.Length - length).Trim();
	}

	public static (string Artist, string Title) SplitArtist(string artist, string title)
	{
		string text = Undecorate(title);
		(int, int)? tuple = FindDash(text, last: false);
		if (tuple.HasValue)
		{
			(int, int) valueOrDefault = tuple.GetValueOrDefault();
			if (valueOrDefault.Item1 + valueOrDefault.Item2 < text.Length)
			{
				string text2 = text.Substring(valueOrDefault.Item1 + valueOrDefault.Item2);
				tuple = FindDash(text2, last: false);
				if (!IsVersionNote((!tuple.HasValue) ? text2 : text2.Substring(0, tuple.GetValueOrDefault().Item1)))
				{
					return (Artist: text.Substring(0, valueOrDefault.Item1).Trim(), Title: CleanTitle(text2));
				}
			}
		}
		return (Artist: CleanArtist(artist), Title: StripVersions(text));
	}

	public static IReadOnlyList<LyricsQuery> Queries(string artist, string title, string album)
	{
		artist = artist.Trim();
		title = title.Trim();
		album = album.Trim();
		string text = CleanTitle(title);
		string text2 = PrimaryArtist(artist);
		(string Artist, string Title) tuple = SplitArtist(artist, title);
		string item = tuple.Artist;
		string item2 = tuple.Title;
		List<LyricsQuery> list = new List<LyricsQuery>();
		if (LooksLikeChannel(artist))
		{
			list.Add(new LyricsQuery(LyricsQueryKind.Get, item, item2, "", "artist from the title"));
			list.Add(new LyricsQuery(LyricsQueryKind.Search, item, item2, "", "artist from the title", (item.Length == 0) ? item2 : ""));
		}
		list.Add(new LyricsQuery(LyricsQueryKind.Get, artist, title, album, "as reported"));
		list.Add(new LyricsQuery(LyricsQueryKind.Get, artist, text, album, "tidied title"));
		list.Add(new LyricsQuery(LyricsQueryKind.Search, artist, text, "", "search", (artist.Length == 0) ? text : ""));
		list.Add(new LyricsQuery(LyricsQueryKind.Search, text2, text, "", "lead artist", (text2.Length == 0) ? text : ""));
		list.Add(new LyricsQuery(LyricsQueryKind.Get, item, item2, "", "artist from the title"));
		list.Add(new LyricsQuery(LyricsQueryKind.Search, item, item2, "", "artist from the title", (item.Length == 0) ? item2 : ""));
		list.Add(new LyricsQuery(LyricsQueryKind.Anywhere, "", (text2 + " " + text).Trim(), "", "keywords", text));
		return list.Where((LyricsQuery q) => q.IsAskable).DistinctBy((LyricsQuery q) => q.Identity).ToArray();
	}
}
