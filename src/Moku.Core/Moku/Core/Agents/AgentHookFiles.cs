using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Moku.Core.Agents;

public static class AgentHookFiles
{
	public static readonly IReadOnlyList<(string Event, string? Matcher)> ClaudeEvents = new _003C_003Ez__ReadOnlyArray<(string, string)>(new(string, string)[12]
	{
		("UserPromptSubmit", null),
		("PreToolUse", "*"),
		("PostToolUse", "*"),
		("PostToolUseFailure", "*"),
		("PermissionRequest", "*"),
		("PermissionDenied", "*"),
		("Notification", null),
		("Elicitation", null),
		("ElicitationResult", null),
		("Stop", null),
		("StopFailure", null),
		("SessionEnd", null)
	});

	public static readonly IReadOnlyList<(string Event, string? Matcher)> CodexEvents = new _003C_003Ez__ReadOnlyArray<(string, string)>(new(string, string)[7]
	{
		("UserPromptSubmit", null),
		("PreToolUse", "*"),
		("PostToolUse", "*"),
		("PermissionRequest", "*"),
		("Stop", null),
		("Interrupt", null),
		("SessionEnd", null)
	});

	public static readonly IReadOnlyList<string> HermesEvents = new _003C_003Ez__ReadOnlyArray<string>(new string[7] { "on_session_start", "pre_llm_call", "pre_tool_call", "on_human_input_request", "on_human_input_resolved", "on_session_end", "agent_loop_stopped" });

	private static readonly JsonDocumentOptions Lenient = new JsonDocumentOptions
	{
		CommentHandling = JsonCommentHandling.Skip,
		AllowTrailingCommas = true
	};

	public const string AntigravityHookName = "moku";

	private const string Begin = "# Moku: begin (AI agents on the island; Disconnect in Moku removes this)";

	private const string End = "# Moku: end";

	public static string Url(int port, AgentKind agent)
	{
		return $"http://127.0.0.1:{port}/agent?source={Source(agent)}";
	}

	public static string Source(AgentKind agent)
	{
		return agent switch
		{
			AgentKind.Claude => "claude", 
			AgentKind.Codex => "codex", 
			AgentKind.Antigravity => "antigravity", 
			AgentKind.Custom => "custom", 
			_ => "hermes", 
		};
	}

	private static string Write(JsonObject root, string original)
	{
		string text = (original.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n");
		JsonSerializerOptions options = new JsonSerializerOptions
		{
			WriteIndented = true,
			NewLine = text,
			Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
		};
		string text2 = root.ToJsonString(options);
		if (original.Length != 0 && !original.EndsWith('\n'))
		{
			return text2;
		}
		return text2 + text;
	}

	public static bool HasComments(string json)
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return false;
		}
		try
		{
			Utf8JsonReader utf8JsonReader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json), new JsonReaderOptions
			{
				CommentHandling = JsonCommentHandling.Allow,
				AllowTrailingCommas = true
			});
			while (utf8JsonReader.Read())
			{
				if (utf8JsonReader.TokenType == JsonTokenType.Comment)
				{
					return true;
				}
			}
			return false;
		}
		catch (JsonException)
		{
			return false;
		}
	}

	public static string? AddClaude(string json, int port)
	{
		if (HasComments(json))
		{
			return null;
		}
		JsonObject jsonObject = ParseObject(json);
		string text = Url(port, AgentKind.Claude);
		RemoveOurs(jsonObject, IsOurClaudeHook);
		JsonObject jsonObject2 = (JsonObject)(jsonObject["hooks"] = (jsonObject["hooks"] as JsonObject) ?? new JsonObject((JsonNodeOptions?)null));
		foreach (var (propertyName, text2) in ClaudeEvents)
		{
			JsonArray jsonArray = (JsonArray)(jsonObject2[propertyName] = (jsonObject2[propertyName] as JsonArray) ?? new JsonArray((JsonNodeOptions?)null));
			JsonObject jsonObject3 = new JsonObject((JsonNodeOptions?)null);
			if (text2 != null)
			{
				jsonObject3["matcher"] = text2;
			}
			JsonNode reference = new JsonObject((JsonNodeOptions?)null)
			{
				["type"] = "http",
				["url"] = text,
				["timeout"] = 3
			};
			jsonObject3["hooks"] = new JsonArray(new ReadOnlySpan<JsonNode>(in reference));
			jsonArray.Add(jsonObject3);
		}
		return Write(jsonObject, json);
	}

	public static string? AddCodex(string json, int port)
	{
		if (HasComments(json))
		{
			return null;
		}
		JsonObject jsonObject = ParseObject(json);
		RemoveOurs(jsonObject, IsOurCodexHook);
		JsonObject jsonObject2 = (JsonObject)(jsonObject["hooks"] = (jsonObject["hooks"] as JsonObject) ?? new JsonObject((JsonNodeOptions?)null));
		foreach (var (propertyName, text) in CodexEvents)
		{
			JsonArray jsonArray = (JsonArray)(jsonObject2[propertyName] = (jsonObject2[propertyName] as JsonArray) ?? new JsonArray((JsonNodeOptions?)null));
			JsonObject jsonObject3 = new JsonObject((JsonNodeOptions?)null);
			if (text != null)
			{
				jsonObject3["matcher"] = text;
			}
			JsonNode reference = new JsonObject((JsonNodeOptions?)null)
			{
				["type"] = "command",
				["command"] = CodexCommand(port),
				["timeout"] = 3
			};
			jsonObject3["hooks"] = new JsonArray(new ReadOnlySpan<JsonNode>(in reference));
			jsonArray.Add(jsonObject3);
		}
		return Write(jsonObject, json);
	}

	public static string CodexCommand(int port)
	{
		return "curl.exe -s -m 2 --data-binary \"@-\" \"" + Url(port, AgentKind.Codex) + "\"";
	}

	public static string? AddAntigravity(string json, int port)
	{
		if (HasComments(json))
		{
			return null;
		}
		JsonObject jsonObject = ParseObject(json);
		JsonObject jsonObject2 = new JsonObject((JsonNodeOptions?)null);
		JsonNode reference = Handler();
		jsonObject2["PreInvocation"] = new JsonArray(new ReadOnlySpan<JsonNode>(in reference));
		JsonObject obj = new JsonObject((JsonNodeOptions?)null) { ["matcher"] = "*" };
		JsonNode reference2 = Handler();
		obj["hooks"] = new JsonArray(new ReadOnlySpan<JsonNode>(in reference2));
		JsonNode reference3 = obj;
		jsonObject2["PostToolUse"] = new JsonArray(new ReadOnlySpan<JsonNode>(in reference3));
		JsonNode reference4 = Handler();
		jsonObject2["Stop"] = new JsonArray(new ReadOnlySpan<JsonNode>(in reference4));
		jsonObject["moku"] = jsonObject2;
		return Write(jsonObject, json);
		JsonObject Handler()
		{
			return new JsonObject((JsonNodeOptions?)null)
			{
				["type"] = "command",
				["command"] = AntigravityCommand(port),
				["timeout"] = 3
			};
		}
	}

	public static string AntigravityCommand(int port)
	{
		return "curl.exe -s -m 2 --data-binary \"@-\" \"" + Url(port, AgentKind.Antigravity) + "\"";
	}

	public static string? RemoveAntigravity(string json)
	{
		if (!HasAntigravity(json))
		{
			return json;
		}
		if (HasComments(json))
		{
			return null;
		}
		JsonObject jsonObject = ParseObject(json);
		jsonObject.Remove("moku");
		return Write(jsonObject, json);
	}

	public static bool HasAntigravity(string json)
	{
		try
		{
			return ParseObject(json)["moku"] is JsonObject jsonObject && jsonObject.ToJsonString().Contains("source=antigravity", StringComparison.Ordinal);
		}
		catch (JsonException)
		{
			return false;
		}
	}

	public static string? RemoveClaude(string json)
	{
		return Remove(json, IsOurClaudeHook);
	}

	public static string? RemoveCodex(string json)
	{
		return Remove(json, IsOurCodexHook);
	}

	public static bool HasClaude(string json)
	{
		return Has(json, IsOurClaudeHook);
	}

	public static bool HasCodex(string json)
	{
		return Has(json, IsOurCodexHook);
	}

	private static bool IsOurClaudeHook(JsonObject hook)
	{
		if (hook["url"] is JsonValue jsonValue && jsonValue.TryGetValue<string>(out string value))
		{
			return IsOurUrl(value, AgentKind.Claude);
		}
		return false;
	}

	private static bool IsOurCodexHook(JsonObject hook)
	{
		if (hook["command"] is JsonValue jsonValue && jsonValue.TryGetValue<string>(out string value))
		{
			return IsOurUrl(value, AgentKind.Codex);
		}
		return false;
	}

	private static bool IsOurUrl(string text, AgentKind agent)
	{
		if (text.Contains("http://127.0.0.1:", StringComparison.Ordinal))
		{
			return text.Contains("/agent?source=" + Source(agent), StringComparison.Ordinal);
		}
		return false;
	}

	private static string? Remove(string json, Func<JsonObject, bool> ours)
	{
		if (!Has(json, ours))
		{
			return json;
		}
		if (HasComments(json))
		{
			return null;
		}
		JsonObject root = ParseObject(json);
		RemoveOurs(root, ours);
		return Write(root, json);
	}

	private static bool Has(string json, Func<JsonObject, bool> ours)
	{
		try
		{
			return ParseObject(json)["hooks"] is JsonObject source && source.Any<KeyValuePair<string, JsonNode>>((KeyValuePair<string, JsonNode> e) => e.Value is JsonArray source2 && source2.Any((JsonNode g) => g is JsonObject jsonObject && jsonObject["hooks"] is JsonArray source3 && source3.Any((JsonNode h) => h is JsonObject arg && ours(arg))));
		}
		catch (JsonException)
		{
			return false;
		}
	}

	private static void RemoveOurs(JsonObject root, Func<JsonObject, bool> ours)
	{
		if (!(root["hooks"] is JsonObject jsonObject))
		{
			return;
		}
		foreach (string item in jsonObject.Select<KeyValuePair<string, JsonNode>, string>((KeyValuePair<string, JsonNode> e) => e.Key).ToList())
		{
			if (!(jsonObject[item] is JsonArray jsonArray))
			{
				continue;
			}
			for (int num = jsonArray.Count - 1; num >= 0; num--)
			{
				if (jsonArray[num] is JsonObject jsonObject2 && jsonObject2["hooks"] is JsonArray jsonArray2)
				{
					for (int num2 = jsonArray2.Count - 1; num2 >= 0; num2--)
					{
						if (jsonArray2[num2] is JsonObject arg && ours(arg))
						{
							jsonArray2.RemoveAt(num2);
						}
					}
					if (jsonArray2.Count == 0)
					{
						jsonArray.RemoveAt(num);
					}
				}
			}
			if (jsonArray.Count == 0)
			{
				jsonObject.Remove(item);
			}
		}
		if (jsonObject.Count == 0)
		{
			root.Remove("hooks");
		}
	}

	private static JsonObject ParseObject(string json)
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return new JsonObject((JsonNodeOptions?)null);
		}
		JsonDocumentOptions lenient = Lenient;
		return (JsonNode.Parse(json, null, lenient) as JsonObject) ?? throw new JsonException("The file is not a JSON object.");
	}

	public static string? AddHermes(string yaml, int port)
	{
		List<string> list = Lines(RemoveHermes(yaml));
		int num = list.FindIndex((string l) => l.TrimEnd() == "hooks:");
		if (list.Exists((string l) => l.StartsWith("hooks:", StringComparison.Ordinal) && l.TrimEnd() != "hooks:"))
		{
			return null;
		}
		if (num < 0)
		{
			List<string> list2 = new List<string> { "# Moku: begin (AI agents on the island; Disconnect in Moku removes this)", "hooks:", "  outbound:" };
			list2.AddRange(HermesItem(port, "    "));
			list2.Add("# Moku: end");
			if (list.Count > 0)
			{
				if (list[list.Count - 1].Length > 0)
				{
					list.Add("");
				}
			}
			list.AddRange(list2);
			return Join(list, NewlineOf(yaml));
		}
		string text = "  ";
		for (int i = num + 1; i < list.Count; i++)
		{
			if (list[i].Trim().Length != 0 && !list[i].TrimStart().StartsWith('#'))
			{
				if (char.IsWhiteSpace(list[i][0]))
				{
					text = list[i].Substring(0, list[i].Length - list[i].TrimStart().Length);
				}
				break;
			}
		}
		int num2 = -1;
		for (int j = num + 1; j < list.Count && (list[j].Length <= 0 || char.IsWhiteSpace(list[j][0]) || list[j].StartsWith('#')); j++)
		{
			if (list[j] == text + "outbound:")
			{
				num2 = j;
				break;
			}
			if (list[j].StartsWith(text + "outbound:", StringComparison.Ordinal))
			{
				return null;
			}
		}
		string indent = text + "  ";
		if (num2 >= 0)
		{
			for (int k = num2 + 1; k < list.Count; k++)
			{
				string text2 = list[k].TrimStart();
				if (text2.Length != 0 && !text2.StartsWith('#'))
				{
					if (text2.StartsWith("- ", StringComparison.Ordinal))
					{
						indent = list[k].Substring(0, list[k].Length - text2.Length);
					}
					break;
				}
			}
		}
		List<string> list3 = new List<string> { text + "# Moku: begin (AI agents on the island; Disconnect in Moku removes this)" };
		if (num2 < 0)
		{
			list3.Add(text + "outbound:");
		}
		list3.AddRange(HermesItem(port, indent));
		list3.Add(text + "# Moku: end");
		list.InsertRange(((num2 < 0) ? num : num2) + 1, list3);
		return Join(list, NewlineOf(yaml));
	}

	public static string RemoveHermes(string yaml)
	{
		List<string> list = Lines(yaml);
		int num = list.FindIndex((string l) => l.Trim() == "# Moku: begin (AI agents on the island; Disconnect in Moku removes this)");
		int num2 = ((num >= 0) ? list.FindIndex(num, (string l) => l.Trim() == "# Moku: end") : (-1));
		if (num < 0 || num2 < 0)
		{
			return yaml;
		}
		list.RemoveRange(num, num2 - num + 1);
		if (num > 0 && num - 1 < list.Count && list[num - 1].Length == 0 && (num >= list.Count || list[num].Length == 0))
		{
			list.RemoveAt(num - 1);
		}
		return Join(list, NewlineOf(yaml));
	}

	public static bool HasHermes(string yaml)
	{
		return Lines(yaml).Exists((string l) => l.Trim() == "# Moku: begin (AI agents on the island; Disconnect in Moku removes this)");
	}

	private static IEnumerable<string> HermesItem(int port, string indent)
	{
		return new _003C_003Ez__ReadOnlyArray<string>(new string[4]
		{
			indent + "- name: moku",
			indent + "  url: " + Url(port, AgentKind.Hermes),
			indent + "  events: [" + string.Join(", ", HermesEvents) + "]",
			indent + "  timeout: 2"
		});
	}

	private static List<string> Lines(string text)
	{
		if (text.Length != 0)
		{
			return text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n')
				.ToList();
		}
		return new List<string>();
	}

	private static string Join(List<string> lines, string newline)
	{
		if (lines.Count != 0)
		{
			return string.Join(newline, lines) + newline;
		}
		return "";
	}

	private static string NewlineOf(string text)
	{
		if (!text.Contains("\r\n", StringComparison.Ordinal))
		{
			return "\n";
		}
		return "\r\n";
	}
}
