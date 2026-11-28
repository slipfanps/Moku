using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Moku.Core.Integrations;

public sealed record NotifyRequest(string Title, string Body, int Seconds)
{
	public const int MaxTitle = 60;

	public const int MaxBody = 160;

	public const int DefaultSeconds = 5;

	public const int MaxSeconds = 30;

	public static NotifyRequest? Parse(IReadOnlyDictionary<string, string> fields)
	{
		fields.TryGetValue("title", out string value);
		fields.TryGetValue("body", out string value2);
		fields.TryGetValue("seconds", out string value3);
		return Build(value, value2, value3);
	}

	public static NotifyRequest? ParseJson(string json)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			JsonElement root = jsonDocument.RootElement;
			if (root.ValueKind != JsonValueKind.Object)
			{
				return null;
			}
			return Build(Field("title"), Field("body"), Field("seconds"));
			string? Field(string name)
			{
				if (!root.TryGetProperty(name, out var value))
				{
					return null;
				}
				return value.ToString();
			}
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static NotifyRequest? Build(string? title, string? body, string? seconds)
	{
		string text = Clean(title, 60);
		string text2 = Clean(body, 160);
		if (text.Length == 0 && text2.Length == 0)
		{
			return null;
		}
		if (text.Length == 0)
		{
			text = text2;
			text2 = "";
		}
		int result;
		int seconds2 = (int.TryParse(seconds, out result) ? Math.Clamp(result, 1, 30) : 5);
		return new NotifyRequest(text, text2, seconds2);
	}

	private static string Clean(string? text, int max)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return "";
		}
		string text2 = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
		if (text2.Length > max)
		{
			return text2.Substring(0, max);
		}
		return text2;
	}

	[CompilerGenerated]
	private NotifyRequest(NotifyRequest original)
	{
		Title = original.Title;
		Body = original.Body;
		Seconds = original.Seconds;
	}
}
