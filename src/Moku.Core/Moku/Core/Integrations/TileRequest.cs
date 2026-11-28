using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Moku.Core.Integrations;

public sealed record TileRequest(string Id, string Title, string Value, string Detail, float? Progress, TileState State, int TtlSeconds, bool Notify, bool Remove)
{
	public const int MaxId = 32;

	public const int MaxTitle = 24;

	public const int MaxValue = 18;

	public const int MaxDetail = 60;

	public const int DefaultTtlSeconds = 600;

	public const int MaxTtlSeconds = 86400;

	public static TileRequest? Parse(IReadOnlyDictionary<string, string> fields)
	{
		return Build(Field);
		string? Field(string name)
		{
			if (!fields.TryGetValue(name, out string value))
			{
				return null;
			}
			return value;
		}
	}

	public static TileRequest? ParseJson(string json)
	{
		try
		{
			JsonElement root;
			using (JsonDocument jsonDocument = JsonDocument.Parse(json))
			{
				root = jsonDocument.RootElement;
				if (root.ValueKind != JsonValueKind.Object)
				{
					return null;
				}
				return Build(Field);
			}
			string? Field(string name)
			{
				if (!root.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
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

	private static TileRequest? Build(Func<string, string?> field)
	{
		string text = CleanId(field("id"));
		if (text == null)
		{
			return null;
		}
		bool flag = IsTrue(field("remove"));
		string text2 = Clean(field("title"), 24);
		string text3 = Clean(field("value"), 18);
		string detail = Clean(field("detail"), 60);
		if (!flag && text2.Length == 0 && text3.Length == 0)
		{
			return null;
		}
		if (text2.Length == 0)
		{
			text2 = text;
		}
		float? progress = null;
		if (float.TryParse(field("progress"), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) && float.IsFinite(result))
		{
			progress = Math.Clamp((result > 1f) ? (result / 100f) : result, 0f, 1f);
		}
		TileState tileState;
		switch ((field("state") ?? "").Trim().ToLowerInvariant())
		{
		case "pass":
		case "good":
		case "green":
		case "passing":
		case "ok":
			tileState = TileState.Good;
			break;
		case "warn":
		case "amber":
		case "warning":
		case "yellow":
			tileState = TileState.Warn;
			break;
		case "fail":
		case "error":
		case "failing":
		case "bad":
		case "red":
			tileState = TileState.Bad;
			break;
		default:
			tileState = TileState.Neutral;
			break;
		}
		TileState state = tileState;
		int result2;
		int ttlSeconds = (int.TryParse(field("ttl"), out result2) ? Math.Clamp(result2, 1, 86400) : 600);
		return new TileRequest(text, text2, text3, detail, progress, state, ttlSeconds, IsTrue(field("notify")), flag);
	}

	private static string? CleanId(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
		{
			return null;
		}
		string text = raw.Trim().ToLowerInvariant();
		if (text.Length > 32)
		{
			text = text.Substring(0, 32);
		}
		string text2 = text;
		foreach (char c in text2)
		{
			bool flag = char.IsAsciiLetterOrDigit(c);
			if (!flag)
			{
				bool flag2 = ((c == '-' || c == '.' || c == '_') ? true : false);
				flag = flag2;
			}
			if (!flag)
			{
				return null;
			}
		}
		return text;
	}

	private static bool IsTrue(string? raw)
	{
		if (raw != null)
		{
			if (!(raw == "1") && !raw.Equals("true", StringComparison.OrdinalIgnoreCase))
			{
				return raw.Equals("yes", StringComparison.OrdinalIgnoreCase);
			}
			return true;
		}
		return false;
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
	private TileRequest(TileRequest original)
	{
		Id = original.Id;
		Title = original.Title;
		Value = original.Value;
		Detail = original.Detail;
		Progress = original.Progress;
		State = original.State;
		TtlSeconds = original.TtlSeconds;
		Notify = original.Notify;
		Remove = original.Remove;
	}
}
