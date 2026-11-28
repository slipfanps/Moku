using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Moku.Core.Agents;

public static class AgentTranscript
{
	internal sealed class Turn
	{
		public string Title = "";

		public string Prompt = "";

		public string FirstPrompt = "";

		public string Reply = "";

		public bool Started;

		public readonly List<string> Edited = new List<string>();

		public readonly List<AgentStep> Steps = new List<AgentStep>();

		public int Commands;

		public int Reads;

		public int Searches;

		public int Web;

		public int Other;

		public int TodoDone;

		public int TodoTotal;

		public void Start(string prompt)
		{
			Started = true;
			if (FirstPrompt.Length == 0)
			{
				FirstPrompt = Clip(prompt, 80);
			}
			Prompt = Clip(prompt, 400);
			Reply = "";
			Edited.Clear();
			Steps.Clear();
			Commands = (Reads = (Searches = (Web = (Other = 0))));
		}

		public void Tool(string name, string file, string target = "")
		{
			Steps.Add(new AgentStep(StepKind(name), Clip((target.Length > 0) ? target : ((file.Length > 0) ? FileName(file) : ""), 60)));
			if (Steps.Count > 12)
			{
				Steps.RemoveAt(0);
			}
			switch (Kind(name))
			{
			case ToolKind.Edit:
			{
				string text = ((file.Length > 0) ? FileName(file) : "");
				if (text.Length > 0 && !Edited.Contains(text))
				{
					Edited.Add(text);
				}
				else if (text.Length == 0)
				{
					Other++;
				}
				break;
			}
			case ToolKind.Command:
				Commands++;
				break;
			case ToolKind.Read:
				Reads++;
				break;
			case ToolKind.Search:
				Searches++;
				break;
			case ToolKind.Web:
				Web++;
				break;
			default:
				Other++;
				break;
			}
		}

		public AgentSummary ToSummary()
		{
			return new AgentSummary(Title, Prompt, Reply, new AgentActivity(new _003C_003Ez__ReadOnlyArray<string>(Edited.ToArray()), Commands, Reads, Searches, Web, Other), FirstPrompt, new _003C_003Ez__ReadOnlyArray<AgentStep>(Steps.ToArray()), TodoDone, TodoTotal);
		}
	}

	private enum ToolKind
	{
		Edit,
		Command,
		Read,
		Search,
		Web,
		Other
	}

	private const int MaxPrompt = 400;

	private const int MaxReply = 1200;

	private const int MaxSteps = 12;

	private const int MaxTarget = 60;

	public static AgentSummary Summarize(IEnumerable<string> lines)
	{
		AgentTranscriptReader agentTranscriptReader = new AgentTranscriptReader();
		agentTranscriptReader.Feed(lines);
		return agentTranscriptReader.Summary;
	}

	public static bool StartsTurn(string line)
	{
		if (string.IsNullOrWhiteSpace(line))
		{
			return false;
		}
		if (!line.Contains("\"user\"", StringComparison.Ordinal) && !line.Contains("\"user_message\"", StringComparison.Ordinal) && !line.Contains("\"UserMessage\"", StringComparison.Ordinal))
		{
			return false;
		}
		Turn turn = new Turn();
		ReadLine(line, turn);
		return turn.Started;
	}

	public static bool StartsTurn(ReadOnlySpan<byte> utf8Line)
	{
		if (utf8Line.IsEmpty)
		{
			return false;
		}
		if (utf8Line.IndexOf("\"user\""u8) < 0 && utf8Line.IndexOf("\"user_message\""u8) < 0 && utf8Line.IndexOf("\"UserMessage\""u8) < 0)
		{
			return false;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(utf8Line.ToArray());
			if (jsonDocument.RootElement.ValueKind != JsonValueKind.Object)
			{
				return false;
			}
			Turn turn = new Turn();
			Read(jsonDocument.RootElement, turn);
			return turn.Started;
		}
		catch (JsonException)
		{
			return false;
		}
	}

	internal static void ReadLine(string line, Turn turn)
	{
		if (string.IsNullOrWhiteSpace(line))
		{
			return;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(line);
			if (jsonDocument.RootElement.ValueKind == JsonValueKind.Object)
			{
				Read(jsonDocument.RootElement, turn);
			}
		}
		catch (JsonException)
		{
		}
	}

	private static void Read(JsonElement e, Turn turn)
	{
		string text = Str(e, "type");
		if (text == null)
		{
			return;
		}
		switch (text.Length)
		{
		case 9:
			switch (text[0])
			{
			case 'a':
				if (text == "assistant" && !Bool(e, "isSidechain"))
				{
					ClaudeAssistant(Obj(e, "message"), turn);
				}
				break;
			case 'e':
				if (text == "event_msg")
				{
					CodexEvent(Obj(e, "payload"), turn);
				}
				break;
			}
			break;
		case 12:
			if (text == "custom-title")
			{
				Set(ref turn.Title, Str(e, "customTitle"));
			}
			break;
		case 10:
			if (text == "agent-name" && turn.Title.Length == 0)
			{
				Set(ref turn.Title, Str(e, "agentName"));
			}
			break;
		case 7:
			if (text == "summary" && turn.Title.Length == 0)
			{
				Set(ref turn.Title, Str(e, "summary"));
			}
			break;
		case 4:
			if (text == "user" && !Bool(e, "isSidechain") && !Bool(e, "isMeta"))
			{
				string text2 = UserText(Obj(e, "message"));
				if (text2 != null)
				{
					turn.Start(text2);
				}
			}
			break;
		case 13:
			if (text == "response_item")
			{
				CodexItem(Obj(e, "payload"), turn);
			}
			break;
		case 5:
		case 6:
		case 8:
		case 11:
			break;
		}
	}

	private static string? UserText(JsonElement message)
	{
		if (message.ValueKind != JsonValueKind.Object || !message.TryGetProperty("content", out var value))
		{
			return null;
		}
		string text;
		if (value.ValueKind == JsonValueKind.String)
		{
			text = value.GetString() ?? "";
		}
		else
		{
			if (value.ValueKind != JsonValueKind.Array)
			{
				return null;
			}
			List<string> list = new List<string>();
			foreach (JsonElement item in value.EnumerateArray())
			{
				string text2 = Str(item, "type");
				if (text2 == "tool_result")
				{
					return null;
				}
				if (text2 == "text")
				{
					list.Add(Str(item, "text"));
				}
			}
			text = string.Join(" ", list);
		}
		return Typed(text);
	}

	private static string? Typed(string text)
	{
		string text2 = text.Trim();
		if (text2.Length == 0 || text2.StartsWith('<') || text2.StartsWith("[Request interrupted", StringComparison.Ordinal))
		{
			return null;
		}
		return text2;
	}

	private static void ClaudeAssistant(JsonElement message, Turn turn)
	{
		if (message.ValueKind != JsonValueKind.Object || !message.TryGetProperty("content", out var value) || value.ValueKind != JsonValueKind.Array)
		{
			return;
		}
		foreach (JsonElement item in value.EnumerateArray())
		{
			string text = Str(item, "type");
			if (!(text == "text"))
			{
				if (text == "tool_use")
				{
					JsonElement jsonElement = Obj(item, "input");
					string text2 = Str(item, "name");
					if (text2 == "TodoWrite")
					{
						ReadTodos(jsonElement, turn);
					}
					string text3 = Str(jsonElement, "file_path");
					turn.Tool(text2, (text3 != null && text3.Length > 0) ? text3 : Str(jsonElement, "path"), Target(text2, jsonElement));
				}
			}
			else
			{
				string text4 = Str(item, "text").Trim();
				if (text4 != null && text4.Length > 0)
				{
					turn.Reply = Clip(text4, 1200);
				}
			}
		}
	}

	private static void CodexItem(JsonElement payload, Turn turn)
	{
		switch (Str(payload, "type"))
		{
		case "message":
			if (Str(payload, "role") == "assistant")
			{
				string text2 = Texts(payload, "content");
				if (text2 != null && text2.Length > 0)
				{
					turn.Reply = Clip(text2, 1200);
				}
			}
			break;
		case "function_call":
		case "custom_tool_call":
		case "local_shell_call":
		{
			string text = Str(payload, "name");
			turn.Tool((text != null && text.Length > 0) ? text : "shell", "");
			break;
		}
		}
	}

	private static void CodexEvent(JsonElement payload, Turn turn)
	{
		switch (Str(payload, "type"))
		{
		case "user_message":
		{
			string text3 = Typed(Str(payload, "message"));
			if (text3 != null)
			{
				turn.Start(text3);
			}
			break;
		}
		case "agent_message":
		{
			string text4 = Str(payload, "message").Trim();
			if (text4 != null && text4.Length > 0)
			{
				turn.Reply = Clip(text4, 1200);
			}
			break;
		}
		case "item_completed":
		{
			JsonElement jsonElement = Obj(payload, "item");
			switch (Str(jsonElement, "type"))
			{
			default:
				return;
			case "UserMessage":
			{
				string text = Typed(Texts(jsonElement, "content"));
				if (text != null)
				{
					turn.Start(text);
				}
				return;
			}
			case "AgentMessage":
			{
				string text2 = Texts(jsonElement, "content");
				if (text2 != null && text2.Length > 0)
				{
					turn.Reply = Clip(text2, 1200);
				}
				return;
			}
			case "CommandExecution":
				turn.Tool("shell", "");
				return;
			case "FileChange":
				turn.Tool("apply_patch", FirstChangedFile(jsonElement));
				return;
			case "Extension":
				if (Str(jsonElement, "kind").StartsWith("web", StringComparison.Ordinal))
				{
					turn.Tool("web_search", "");
					return;
				}
				break;
			case "McpToolCall":
				break;
			}
			turn.Tool("other", "");
			break;
		}
		}
	}

	private static string Target(string tool, JsonElement input)
	{
		switch (StepKind(tool))
		{
		case AgentToolKind.Command:
		{
			string text3 = Str(input, "description");
			if (text3 == null || text3.Length <= 0)
			{
				return Str(input, "command");
			}
			return text3;
		}
		case AgentToolKind.Searching:
			return Str(input, "pattern");
		case AgentToolKind.Web:
		{
			if (!Uri.TryCreate(Str(input, "url"), UriKind.Absolute, out Uri result))
			{
				return Str(input, "query");
			}
			return result.Host;
		}
		case AgentToolKind.Subagent:
			return Str(input, "description");
		case AgentToolKind.Other:
			if (tool.StartsWith("mcp__", StringComparison.Ordinal))
			{
				string[] array = tool.Split("__");
				if (array != null && array.Length >= 3)
				{
					string text = array[1];
					string text2 = array[2];
					return text + ": " + text2;
				}
			}
			return tool;
		default:
			return "";
		}
	}

	private static void ReadTodos(JsonElement input, Turn turn)
	{
		if (input.ValueKind != JsonValueKind.Object || !input.TryGetProperty("todos", out var value) || value.ValueKind != JsonValueKind.Array)
		{
			return;
		}
		int num = 0;
		int num2 = 0;
		foreach (JsonElement item in value.EnumerateArray())
		{
			num2++;
			if (Str(item, "status") == "completed")
			{
				num++;
			}
		}
		turn.TodoDone = num;
		turn.TodoTotal = num2;
	}

	private static AgentToolKind StepKind(string tool)
	{
		switch (tool)
		{
		case "Task":
		case "Agent":
		case "delegate_task":
			return AgentToolKind.Subagent;
		case "TodoWrite":
		case "todo":
		case "update_plan":
			return AgentToolKind.Planning;
		default:
			return Kind(tool) switch
			{
				ToolKind.Edit => AgentToolKind.Editing, 
				ToolKind.Command => AgentToolKind.Command, 
				ToolKind.Read => AgentToolKind.Reading, 
				ToolKind.Search => AgentToolKind.Searching, 
				ToolKind.Web => AgentToolKind.Web, 
				_ => AgentToolKind.Other, 
			};
		}
	}

	private static string FirstChangedFile(JsonElement item)
	{
		if (item.TryGetProperty("changes", out var value))
		{
			if (value.ValueKind == JsonValueKind.Object)
			{
				using JsonElement.ObjectEnumerator objectEnumerator = value.EnumerateObject().GetEnumerator();
				if (objectEnumerator.MoveNext())
				{
					return objectEnumerator.Current.Name;
				}
			}
			if (value.ValueKind == JsonValueKind.Array)
			{
				foreach (JsonElement item2 in value.EnumerateArray())
				{
					string text = Str(item2, "path");
					if (text != null && text.Length > 0)
					{
						return text;
					}
				}
			}
		}
		return "";
	}

	private static string Texts(JsonElement e, string name)
	{
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
		{
			return "";
		}
		List<string> list = new List<string>();
		foreach (JsonElement item in value.EnumerateArray())
		{
			string text = Str(item, "text");
			if (text != null && text.Length > 0)
			{
				list.Add(text);
			}
		}
		return string.Join(" ", list).Trim();
	}

	private static ToolKind Kind(string tool)
	{
		switch (tool)
		{
		case "Edit":
		case "MultiEdit":
		case "Write":
		case "patch":
		case "NotebookEdit":
		case "apply_patch":
		case "write_file":
			return ToolKind.Edit;
		case "Bash":
		case "exec":
		case "shell":
		case "exec_command":
		case "local_shell":
		case "PowerShell":
		case "terminal":
			return ToolKind.Command;
		case "Read":
		case "read_file":
			return ToolKind.Read;
		case "Grep":
		case "Glob":
		case "search_files":
		case "LS":
			return ToolKind.Search;
		case "WebSearch":
		case "web_extract":
		case "web_search":
		case "WebFetch":
			return ToolKind.Web;
		default:
			return ToolKind.Other;
		}
	}

	private static void Set(ref string field, string value)
	{
		if (value.Trim().Length > 0)
		{
			field = Clip(value, 80);
		}
	}

	private static string FileName(string path)
	{
		ReadOnlySpan<char> span = path.AsSpan().TrimEnd("\\/");
		int num = span.LastIndexOfAny('\\', '/');
		if (num < 0)
		{
			return span.Length == path.Length ? path : span.ToString();
		}
		return span.Slice(num + 1).ToString();
	}

	private static string Clip(string text, int max)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		System.Text.StringBuilder sb = new System.Text.StringBuilder(Math.Min(text.Length, max + 16));
		ReadOnlySpan<char> remaining = text.AsSpan();
		while (!remaining.IsEmpty)
		{
			int nl = remaining.IndexOfAny('\r', '\n');
			ReadOnlySpan<char> line;
			if (nl < 0)
			{
				line = remaining;
				remaining = default;
			}
			else
			{
				line = remaining.Slice(0, nl);
				remaining = remaining.Slice(nl + 1);
			}
			line = line.Trim().TrimStart("#>-* ");
			if (line.IsEmpty)
			{
				continue;
			}
			if (sb.Length > 0)
			{
				sb.Append(' ');
			}
			for (int i = 0; i < line.Length; i++)
			{
				char c = line[i];
				if (c == '`')
				{
					continue;
				}
				if (c == '*' && i + 1 < line.Length && line[i + 1] == '*')
				{
					i++;
					continue;
				}
				sb.Append(c);
			}
			if (sb.Length > max + 32)
			{
				break;
			}
		}
		if (sb.Length > max)
		{
			int len = max - 1;
			while (len > 0 && char.IsWhiteSpace(sb[len - 1]))
			{
				len--;
			}
			sb.Length = len;
			sb.Append('…');
		}
		return sb.ToString();
	}

	private static string Str(JsonElement e, string name)
	{
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return "";
		}
		return value.GetString() ?? "";
	}

	private static bool Bool(JsonElement e, string name)
	{
		if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var value))
		{
			return value.ValueKind == JsonValueKind.True;
		}
		return false;
	}

	private static JsonElement Obj(JsonElement e, string name)
	{
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Object)
		{
			return default(JsonElement);
		}
		return value;
	}
}
