using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Moku.Core.Integrations;

public static partial class YouTubeChat
{
	public const string PollUrl = "https://www.youtube.com/youtubei/v1/live_chat/get_live_chat?prettyPrint=false";

	public static string ChatPageUrl(string videoId)
	{
		return "https://www.youtube.com/live_chat?is_popout=1&v=" + videoId;
	}

	[GeneratedRegex("\\A[A-Za-z0-9_-]{11}\\z")]
	private static partial Regex VideoIdPattern();

	[GeneratedRegex("\\A@[\\p{L}\\p{N}._-]{1,100}\\z")]
	private static partial Regex HandlePattern();

	[GeneratedRegex("\\A[A-Za-z0-9_-]{1,100}\\z")]
	private static partial Regex PathNamePattern();

	[GeneratedRegex("<link rel=\"canonical\" href=\"https://www\\.youtube\\.com/watch\\?v=([A-Za-z0-9_-]{11})\"")]
	private static partial Regex CanonicalWatch();

	[GeneratedRegex("\"INNERTUBE_CONTEXT_CLIENT_VERSION\":\"([^\"]+)\"")]
	private static partial Regex ClientVersionPattern();

	[GeneratedRegex("\"INNERTUBE_API_KEY\":\"([^\"]+)\"")]
	private static partial Regex ApiKeyPattern();

	public static YouTubeTarget? Target(string input)
	{
		string text = input.Trim();
		if (text.Length == 0 || text.Contains(' '))
		{
			return null;
		}
		if (!text.Contains("youtube.com", StringComparison.OrdinalIgnoreCase) && !text.Contains("youtu.be", StringComparison.OrdinalIgnoreCase))
		{
			if (text.Contains('/') || (text.Contains('.') && !text.StartsWith('@')))
			{
				return null;
			}
			string text2 = (text.StartsWith('@') ? text : ("@" + text));
			if (!HandlePattern().IsMatch(text2))
			{
				return null;
			}
			return new YouTubeTarget(null, "https://www.youtube.com/" + text2 + "/live");
		}
		int startIndex = text.IndexOf("youtu", StringComparison.OrdinalIgnoreCase);
		string text3 = text.Substring(startIndex);
		int num = text3.IndexOf('/');
		if (num < 0)
		{
			return null;
		}
		string text4 = text3.Substring(0, num).ToLowerInvariant();
		string text5 = text3.Substring(num + 1);
		string text6 = (text5.Contains('?') ? text5.Substring(text5.IndexOf('?') + 1) : "");
		string[] array = text5.Split('?', '#')[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
		if (text4.StartsWith("youtu.be", StringComparison.Ordinal))
		{
			if (array.Length == 0 || !VideoIdPattern().IsMatch(array[0]))
			{
				return null;
			}
			return new YouTubeTarget(array[0], null);
		}
		if (array.Length != 0 && array[0] == "watch")
		{
			string[] array2 = text6.Split('&');
			foreach (string text7 in array2)
			{
				if (text7.StartsWith("v=", StringComparison.Ordinal) && VideoIdPattern().IsMatch(text7.Substring(2)))
				{
					return new YouTubeTarget(text7.Substring(2), null);
				}
			}
			return null;
		}
		if (array.Length > 1 && array[0] == "live" && VideoIdPattern().IsMatch(array[1]))
		{
			return new YouTubeTarget(array[1], null);
		}
		if (array.Length != 0 && array[0].StartsWith('@') && HandlePattern().IsMatch(array[0]))
		{
			return new YouTubeTarget(null, "https://www.youtube.com/" + array[0] + "/live");
		}
		bool flag = array.Length > 1;
		if (flag)
		{
			bool flag2;
			switch (array[0])
			{
			case "channel":
			case "c":
			case "user":
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			flag = flag2;
		}
		if (flag && PathNamePattern().IsMatch(array[1]))
		{
			return new YouTubeTarget(null, $"https://www.youtube.com/{array[0]}/{array[1]}/live");
		}
		return null;
	}

	public static string? LiveVideoId(string html)
	{
		Match match = CanonicalWatch().Match(html);
		if (!match.Success)
		{
			return null;
		}
		return match.Groups[1].Value;
	}

	public static YouTubeSession? ParseChatPage(string html, DateTimeOffset now)
	{
		string text = ExtractObject(html, "ytInitialData");
		if (text == null)
		{
			return null;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(text);
			if (!jsonDocument.RootElement.TryGetProperty("contents", out var value) || value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("liveChatRenderer", out var value2) || value2.ValueKind != JsonValueKind.Object)
			{
				return null;
			}
			string text2 = AllMessages(value2) ?? Continuation(value2).Continuation;
			if (text2 == null)
			{
				return null;
			}
			Match match = ClientVersionPattern().Match(html);
			Match match2 = ApiKeyPattern().Match(html);
			return new YouTubeSession(text2, match.Success ? match.Groups[1].Value : "2.20260930.01.00", match2.Success ? match2.Groups[1].Value : "", Messages(value2, now));
		}
		catch (Exception ex) when (((ex is JsonException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	public static string RequestBody(string clientVersion, string continuation)
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["context"] = new Dictionary<string, object> { ["client"] = new Dictionary<string, string>
			{
				["clientName"] = "WEB",
				["clientVersion"] = clientVersion,
				["hl"] = "en"
			} },
			["continuation"] = continuation
		});
	}

	public static YouTubePoll ParsePoll(string json, DateTimeOffset now)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			if (jsonDocument.RootElement.ValueKind != JsonValueKind.Object || !jsonDocument.RootElement.TryGetProperty("continuationContents", out var value) || value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("liveChatContinuation", out var value2) || value2.ValueKind != JsonValueKind.Object)
			{
				return YouTubePoll.Ended;
			}
			var (continuation, timeoutMs) = Continuation(value2);
			return new YouTubePoll(Messages(value2, now), continuation, timeoutMs, Deleted(value2));
		}
		catch (Exception ex) when (((ex is JsonException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			return YouTubePoll.Ended;
		}
	}

	private static List<string> Deleted(JsonElement chat)
	{
		List<string> list = new List<string>();
		if (!chat.TryGetProperty("actions", out var value) || value.ValueKind != JsonValueKind.Array)
		{
			return list;
		}
		foreach (JsonElement item in value.EnumerateArray())
		{
			if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("markChatItemAsDeletedAction", out var value2) && value2.ValueKind == JsonValueKind.Object && value2.TryGetProperty("targetItemId", out var value3) && value3.ValueKind == JsonValueKind.String)
			{
				list.Add(value3.GetString());
			}
		}
		return list;
	}

	private static string? AllMessages(JsonElement chat)
	{
		if (!chat.TryGetProperty("header", out var value) || !value.TryGetProperty("liveChatHeaderRenderer", out var value2) || !value2.TryGetProperty("viewSelector", out var value3) || !value3.TryGetProperty("sortFilterSubMenuRenderer", out var value4) || !value4.TryGetProperty("subMenuItems", out var value5) || value5.ValueKind != JsonValueKind.Array || value5.GetArrayLength() < 2)
		{
			return null;
		}
		if (!value5[value5.GetArrayLength() - 1].TryGetProperty("continuation", out var value6) || !value6.TryGetProperty("reloadContinuationData", out var value7) || !value7.TryGetProperty("continuation", out var value8))
		{
			return null;
		}
		return value8.GetString();
	}

	private static (string? Continuation, int TimeoutMs) Continuation(JsonElement chat)
	{
		if (!chat.TryGetProperty("continuations", out var value) || value.ValueKind != JsonValueKind.Array)
		{
			return (Continuation: null, TimeoutMs: 0);
		}
		foreach (JsonElement item2 in value.EnumerateArray())
		{
			string[] array = new string[3] { "invalidationContinuationData", "timedContinuationData", "reloadContinuationData" };
			foreach (string propertyName in array)
			{
				if (item2.TryGetProperty(propertyName, out var value2) && value2.TryGetProperty("continuation", out var value3))
				{
					JsonElement value4;
					int value5;
					int item = ((value2.TryGetProperty("timeoutMs", out value4) && value4.TryGetInt32(out value5)) ? value5 : 0);
					return (Continuation: value3.GetString(), TimeoutMs: item);
				}
			}
		}
		return (Continuation: null, TimeoutMs: 0);
	}

	private static List<ChatMessage> Messages(JsonElement chat, DateTimeOffset now)
	{
		List<ChatMessage> list = new List<ChatMessage>();
		if (!chat.TryGetProperty("actions", out var value) || value.ValueKind != JsonValueKind.Array)
		{
			return list;
		}
		foreach (JsonElement item in value.EnumerateArray())
		{
			try
			{
				if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("addChatItemAction", out var value2) && value2.TryGetProperty("item", out var value3))
				{
					JsonElement value5;
					JsonElement value6;
					if (value3.TryGetProperty("liveChatTextMessageRenderer", out var value4))
					{
						list.Add(Message(value4, now, ""));
					}
					else if (value3.TryGetProperty("liveChatPaidMessageRenderer", out value5))
					{
						list.Add(Message(value5, now, Simple(value5, "purchaseAmountText")));
					}
					else if (value3.TryGetProperty("liveChatMembershipItemRenderer", out value6))
					{
						list.Add(Message(value6, now, "", Runs(value6, "headerSubtext")));
					}
				}
			}
			catch (InvalidOperationException)
			{
			}
		}
		return list;
	}

	private static ChatMessage Message(JsonElement renderer, DateTimeOffset now, string amount, string fallbackText = "")
	{
		JsonElement value;
		string id = (renderer.TryGetProperty("id", out value) ? (value.GetString() ?? "") : "");
		string text = Runs(renderer, "message");
		JsonElement value2;
		long result;
		DateTimeOffset at = ((renderer.TryGetProperty("timestampUsec", out value2) && value2.ValueKind == JsonValueKind.String && long.TryParse(value2.GetString(), CultureInfo.InvariantCulture, out result)) ? ChatTime.FromUnixMilliseconds(result / 1000, now) : now);
		return new ChatMessage(ChatPlatform.YouTube, id, Simple(renderer, "authorName"), (text.Length > 0) ? text : fallbackText, 0u, at, amount);
	}

	private static string Simple(JsonElement parent, string name)
	{
		if (!parent.TryGetProperty(name, out var value) || !value.TryGetProperty("simpleText", out var value2))
		{
			return "";
		}
		return value2.GetString() ?? "";
	}

	private static string Runs(JsonElement parent, string name)
	{
		if (!parent.TryGetProperty(name, out var value))
		{
			return "";
		}
		if (value.TryGetProperty("simpleText", out var value2))
		{
			return value2.GetString() ?? "";
		}
		if (!value.TryGetProperty("runs", out var value3) || value3.ValueKind != JsonValueKind.Array)
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (JsonElement item in value3.EnumerateArray())
		{
			if (item.TryGetProperty("text", out var value4))
			{
				stringBuilder.Append(value4.GetString());
			}
			else
			{
				if (!item.TryGetProperty("emoji", out var value5))
				{
					continue;
				}
				JsonElement value6;
				string text = ((value5.TryGetProperty("shortcuts", out value6) && value6.ValueKind == JsonValueKind.Array && value6.GetArrayLength() > 0) ? (value6[0].GetString() ?? "") : "");
				JsonElement value7;
				string text2 = (value5.TryGetProperty("emojiId", out value7) ? (value7.GetString() ?? "") : "");
				int length = text2.Length;
				bool flag = length > 0 && length <= 16 && !text2.Contains('/');
				string text3 = (flag ? text2 : text);
				if (text3.Length == 0)
				{
					continue;
				}
				if (!flag && stringBuilder.Length > 0)
				{
					if (stringBuilder[stringBuilder.Length - 1] != ' ')
					{
						stringBuilder.Append(' ');
					}
				}
				stringBuilder.Append(text3);
			}
		}
		return stringBuilder.ToString().Trim();
	}

	private static string? ExtractObject(string html, string marker)
	{
		int num = html.IndexOf(marker, StringComparison.Ordinal);
		if (num < 0)
		{
			return null;
		}
		int num2 = html.IndexOf('{', num);
		if (num2 < 0)
		{
			return null;
		}
		int num3 = 0;
		bool flag = false;
		for (int i = num2; i < html.Length; i++)
		{
			char c = html[i];
			if (flag)
			{
				switch (c)
				{
				case '\\':
					i++;
					break;
				case '"':
					flag = false;
					break;
				}
				continue;
			}
			switch (c)
			{
			case '"':
				flag = true;
				break;
			case '{':
				num3++;
				break;
			case '}':
				if (--num3 == 0)
				{
					int num4 = num2;
					return html.Substring(num4, i + 1 - num4);
				}
				break;
			}
		}
		return null;
	}
}
