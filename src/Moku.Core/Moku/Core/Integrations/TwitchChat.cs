using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Moku.Core.Integrations;

public static partial class TwitchChat
{
	public const string Endpoint = "wss://irc-ws.chat.twitch.tv:443";

	private static readonly string[] LinkPrefixes = new string[4] { "popout", "moderator", "embed", "u" };

	[GeneratedRegex("\\A[a-z0-9_]{1,25}\\z")]
	private static partial Regex NamePattern();

	public static string? Channel(string input)
	{
		string text = input.Trim().TrimStart('#');
		if (text.Contains("twitch.tv/", StringComparison.OrdinalIgnoreCase))
		{
			text = text.Substring(text.IndexOf("twitch.tv/", StringComparison.OrdinalIgnoreCase) + "twitch.tv/".Length);
			string[] array = text.Split('?', '#')[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
			int i;
			for (i = 0; i < array.Length - 1 && ((ReadOnlySpan<string>)LinkPrefixes).Contains(array[i], (IEqualityComparer<string>?)StringComparer.OrdinalIgnoreCase); i++)
			{
			}
			text = ((i < array.Length) ? array[i] : "");
		}
		else if (text.Contains('/') || text.Contains('.'))
		{
			return null;
		}
		text = text.ToLowerInvariant();
		if (!NamePattern().IsMatch(text))
		{
			return null;
		}
		return text;
	}

	public static IReadOnlyList<string> Handshake(string channel, int nickNumber)
	{
		return new _003C_003Ez__ReadOnlyArray<string>(new string[4]
		{
			"CAP REQ :twitch.tv/tags twitch.tv/commands",
			"PASS SCHMOOPIIE",
			$"NICK justinfan{nickNumber}",
			"JOIN #" + channel
		});
	}

	public static string Pong(string pingLine)
	{
		return "PONG" + pingLine.Substring(4);
	}

	public static TwitchLine Parse(string line, DateTimeOffset now)
	{
		if (line.StartsWith("PING", StringComparison.Ordinal))
		{
			return new TwitchLine(TwitchLineKind.Ping);
		}
		string text = line;
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
		if (text.StartsWith('@'))
		{
			int num = text.IndexOf(' ');
			if (num < 0)
			{
				return default(TwitchLine);
			}
			string[] array = text.Substring(1, num - 1).Split(';');
			foreach (string text2 in array)
			{
				int num2 = text2.IndexOf('=');
				if (num2 > 0)
				{
					dictionary[text2.Substring(0, num2)] = Unescape(text2.Substring(num2 + 1));
				}
			}
			text = text.Substring(num + 1);
		}
		string prefix = "";
		if (text.StartsWith(':'))
		{
			int num3 = text.IndexOf(' ');
			if (num3 < 0)
			{
				return default(TwitchLine);
			}
			prefix = text.Substring(1, num3 - 1);
			text = text.Substring(num3 + 1);
		}
		int num4 = text.IndexOf(" :", StringComparison.Ordinal);
		string obj = ((num4 >= 0) ? text.Substring(0, num4) : text);
		string text3 = ((num4 >= 0) ? text.Substring(num4 + 2) : "");
		switch (obj.Split(' ')[0])
		{
		case "PRIVMSG":
		{
			string text5 = text3;
			if (text5.StartsWith("\u0001ACTION ", StringComparison.Ordinal))
			{
				text5 = text5.Substring(8).TrimEnd('\u0001');
			}
			string valueOrDefault2 = dictionary.GetValueOrDefault("bits", "");
			return new TwitchLine(TwitchLineKind.Message, Message(dictionary, prefix, text5, now, (valueOrDefault2.Length > 0) ? (valueOrDefault2 + " bits") : ""));
		}
		case "USERNOTICE":
		{
			string valueOrDefault = dictionary.GetValueOrDefault("system-msg", "");
			string text4 = ((valueOrDefault.Length == 0) ? text3 : ((text3.Length == 0) ? valueOrDefault : (valueOrDefault + " · " + text3)));
			if (text4.Length != 0)
			{
				return new TwitchLine(TwitchLineKind.Message, Message(dictionary, prefix, text4, now, ""));
			}
			return default(TwitchLine);
		}
		case "CLEARMSG":
			return new TwitchLine(TwitchLineKind.Delete, null, dictionary.GetValueOrDefault("target-msg-id", ""));
		case "CLEARCHAT":
			if (text3.Length <= 0)
			{
				return new TwitchLine(TwitchLineKind.ClearAll);
			}
			return new TwitchLine(TwitchLineKind.ClearUser, null, text3.ToLowerInvariant());
		case "ROOMSTATE":
			return new TwitchLine(TwitchLineKind.Joined);
		case "RECONNECT":
			return new TwitchLine(TwitchLineKind.Reconnect);
		case "NOTICE":
			return new TwitchLine(TwitchLineKind.Notice, null, text3);
		default:
			return default(TwitchLine);
		}
	}

	private static ChatMessage Message(Dictionary<string, string> tags, string prefix, string text, DateTimeOffset now, string amount)
	{
		string text2 = tags.GetValueOrDefault("login", prefix.Split('!')[0]).ToLowerInvariant();
		string text3 = tags.GetValueOrDefault("display-name", "");
		if (text3.Length == 0)
		{
			text3 = text2;
		}
		string valueOrDefault = tags.GetValueOrDefault("color", "");
		uint result;
		uint color = ((valueOrDefault.Length == 7 && uint.TryParse(valueOrDefault.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out result)) ? result : 0u);
		string value;
		long result2;
		DateTimeOffset at = ((tags.TryGetValue("tmi-sent-ts", out value) && long.TryParse(value, CultureInfo.InvariantCulture, out result2)) ? ChatTime.FromUnixMilliseconds(result2, now) : now);
		return new ChatMessage(ChatPlatform.Twitch, tags.GetValueOrDefault("id", ""), text3, text, color, at, amount, text2);
	}

	private static string Unescape(string value)
	{
		if (!value.Contains('\\'))
		{
			return value;
		}
		StringBuilder stringBuilder = new StringBuilder(value.Length);
		for (int i = 0; i < value.Length; i++)
		{
			if (value[i] != '\\' || i + 1 >= value.Length)
			{
				stringBuilder.Append(value[i]);
				continue;
			}
			StringBuilder stringBuilder2 = stringBuilder;
			char c = value[++i];
			stringBuilder2.Append(c switch
			{
				's' => ' ', 
				':' => ';', 
				'r' => '\r', 
				'n' => '\n', 
				_ => c, 
			});
		}
		return stringBuilder.ToString();
	}
}
