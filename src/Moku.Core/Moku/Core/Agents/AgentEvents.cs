using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Moku.Core.Agents;

public static class AgentEvents
{
	private const int MaxDetail = 60;

	private const int MaxField = 260;

	public static AgentSignal? Parse(AgentKind agent, string json, int? pid)
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return null;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			if (jsonDocument.RootElement.ValueKind != JsonValueKind.Object)
			{
				return null;
			}
			return agent switch
			{
				AgentKind.Claude => Claude(jsonDocument.RootElement, pid), 
				AgentKind.Codex => Codex(jsonDocument.RootElement, pid), 
				AgentKind.Antigravity => Antigravity(jsonDocument.RootElement, pid), 
				AgentKind.Hermes => Hermes(jsonDocument.RootElement, pid), 
				_ => null, 
			};
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static AgentSignal? Claude(JsonElement e, int? pid)
	{
		string session = Str(e, "session_id");
		bool flag = Str(e, "agent_id").Length > 0;
		switch (Str(e, "hook_event_name"))
		{
		case "SessionStart":
			return Signal(AgentSignalKind.Start);
		case "SessionEnd":
			return Signal(AgentSignalKind.End);
		case "UserPromptSubmit":
			return Signal(AgentSignalKind.Prompt, "Thinking");
		case "PreToolUse":
			return Signal(AgentSignalKind.Tool, ToolDetail(Str(e, "tool_name"), Obj(e, "tool_input")));
		case "PermissionDenied":
		case "PostToolUse":
		case "ElicitationResult":
			return Signal(AgentSignalKind.Tool);
		case "PostToolUseFailure":
			return Bool(e, "is_interrupt") ? Signal(AgentSignalKind.Idle) : Signal(AgentSignalKind.Tool);
		case "PermissionRequest":
			return flag ? null : Signal(AgentSignalKind.Waiting, PermissionDetail(Str(e, "tool_name")));
		case "Elicitation":
			return Signal(AgentSignalKind.Waiting, "Has a question for you");
		case "Notification":
			return ClaudeNotification(e, Signal);
		case "Stop":
			return (Arr(e, "background_tasks") > 0) ? Signal(AgentSignalKind.Tool, "Background tasks") : Signal(AgentSignalKind.Done);
		case "StopFailure":
			return Signal(AgentSignalKind.Error, ClaudeError(Str(e, "error")));
		default:
			return null;
		}
		AgentSignal Signal(AgentSignalKind kind, string detail = "")
		{
			return new AgentSignal(AgentKind.Claude, session, Str(e, "cwd"), kind, Clip(detail), pid, Str(e, "transcript_path"));
		}
	}

	private static AgentSignal? ClaudeNotification(JsonElement e, Func<AgentSignalKind, string, AgentSignal> signal)
	{
		switch (Str(e, "notification_type"))
		{
		case "permission_prompt":
			return signal(AgentSignalKind.Waiting, PermissionFromMessage(Str(e, "message")));
		case "agent_needs_input":
		case "quota_auto_resume_stale":
		case "elicitation_dialog":
		case "elicitation_url_dialog":
		{
			string text = Str(e, "message");
			return signal(AgentSignalKind.Waiting, (text != null && text.Length > 0) ? text : "Needs your input");
		}
		case "quota_auto_resume_fired":
		case "elicitation_complete":
		case "elicitation_response":
			return signal(AgentSignalKind.Tool, "");
		case "quota_auto_resume_disabled":
			return signal(AgentSignalKind.Error, "Out of quota");
		default:
			return null;
		}
	}

	private static string PermissionFromMessage(string message)
	{
		int num = message.IndexOf("permission to use ", StringComparison.OrdinalIgnoreCase);
		if (num >= 0)
		{
			return PermissionDetail(message.Substring(num + "permission to use ".Length).Trim().TrimEnd('.'));
		}
		if (message.Length <= 0)
		{
			return "Wants your permission";
		}
		return message;
	}

	private static string ClaudeError(string error)
	{
		switch (error)
		{
		default:
			if (error.Length != 0)
			{
				break;
			}
			return "Stopped with an error";
		case "rate_limit":
			return "Hit a rate limit";
		case "overloaded":
			return "The service is overloaded";
		case "authentication_failed":
			return "Signed out";
		case "billing_error":
			return "Billing problem";
		case null:
			break;
		}
		return "Error: " + error.Replace('_', ' ');
	}

	private static AgentSignal? Codex(JsonElement e, int? pid)
	{
		string text = Str(e, "session_id");
		string session = ((text != null && text.Length > 0) ? text : Str(e, "thread-id"));
		if (session.Length == 0)
		{
			session = "codex";
		}
		if (Str(e, "type") == "agent-turn-complete")
		{
			return Signal(AgentSignalKind.Done);
		}
		return Str(e, "hook_event_name") switch
		{
			"SessionStart" => Signal(AgentSignalKind.Start), 
			"SessionEnd" => Signal(AgentSignalKind.End), 
			"UserPromptSubmit" => Signal(AgentSignalKind.Prompt, "Thinking"), 
			"PreToolUse" => Signal(AgentSignalKind.Tool, ToolDetail(Str(e, "tool_name"), Obj(e, "tool_input"))), 
			"PostToolUse" => Signal(AgentSignalKind.Tool), 
			"PermissionRequest" => Signal(AgentSignalKind.Waiting, PermissionDetail(Str(e, "tool_name"))), 
			"Stop" => Signal(AgentSignalKind.Done), 
			"Interrupt" => Signal(AgentSignalKind.Idle), 
			_ => null, 
		};
		AgentSignal Signal(AgentSignalKind kind, string detail = "")
		{
			return new AgentSignal(AgentKind.Codex, session, Str(e, "cwd"), kind, Clip(detail), pid, Str(e, "transcript_path"));
		}
	}

	private static AgentSignal? Hermes(JsonElement e, int? pid)
	{
		JsonElement e2 = Obj(e, "extra");
		string text = Str(e, "session_id");
		string session = ((text != null && text.Length > 0) ? text : Str(e2, "session_key"));
		if (session.Length == 0)
		{
			session = "hermes";
		}
		switch (Str(e, "hook_event_name"))
		{
		case "on_session_start":
			return Signal(AgentSignalKind.Start);
		case "pre_llm_call":
		case "on_human_input_resolved":
			return Signal(AgentSignalKind.Prompt, "Thinking");
		case "pre_tool_call":
			return Signal(AgentSignalKind.Tool, ToolDetail(Str(e, "tool_name"), Obj(e, "tool_input")));
		case "on_human_input_request":
		{
			string text2 = Str(e2, "kind");
			string detail2 = ((text2 == "approval") ? "Wants your approval" : ((!(text2 == "sudo")) ? "Has a question for you" : "Wants your password"));
			return Signal(AgentSignalKind.Waiting, detail2);
		}
		case "on_session_end":
			return Bool(e2, "completed") ? Signal(AgentSignalKind.Done) : (Bool(e2, "interrupted") ? Signal(AgentSignalKind.Idle) : Signal(AgentSignalKind.Error, "The turn did not finish"));
		case "agent_loop_stopped":
			return Signal(AgentSignalKind.Idle);
		default:
			return null;
		}
		AgentSignal Signal(AgentSignalKind kind, string detail = "")
		{
			return new AgentSignal(AgentKind.Hermes, session, Str(e, "cwd"), kind, Clip(detail), pid);
		}
	}

	private static AgentSignal? Antigravity(JsonElement e, int? pid)
	{
		int? pid2 = pid;
		JsonElement e2 = e;
		string session = Str(e2, "conversationId");
		if (session.Length == 0)
		{
			return null;
		}
		JsonElement value2;
		object obj;
		if (e2.TryGetProperty("workspacePaths", out var value) && value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0)
		{
			value2 = value[0];
			if (value2.ValueKind == JsonValueKind.String)
			{
				value2 = value[0];
				obj = value2.GetString() ?? "";
				goto IL_0094;
			}
		}
		obj = "";
		goto IL_0094;
		IL_0094:
		string folder = (string)obj;
		JsonElement e3 = Obj(e2, "toolCall");
		if (e3.ValueKind == JsonValueKind.Object)
		{
			return Signal(AgentSignalKind.Tool, AntigravityTool(Str(e3, "name"), Obj(e3, "args")));
		}
		if (e2.TryGetProperty("executionNum", out value2) || e2.TryGetProperty("terminationReason", out value2))
		{
			string text = Str(e2, "error");
			if (text != null && text.Length > 0)
			{
				return Signal(AgentSignalKind.Error, "Error: " + text);
			}
			if (!e2.TryGetProperty("fullyIdle", out var value3) || value3.ValueKind != JsonValueKind.False)
			{
				return Signal(AgentSignalKind.Done);
			}
			return Signal(AgentSignalKind.Tool, "Background tasks");
		}
		if (e2.TryGetProperty("invocationNum", out value2))
		{
			return Signal(AgentSignalKind.Tool, "Thinking");
		}
		return null;
		AgentSignal Signal(AgentSignalKind kind, string detail = "")
		{
			return new AgentSignal(AgentKind.Antigravity, session, folder, kind, Clip(detail), pid2, Str(e2, "transcriptPath"));
		}
	}

	private static string AntigravityTool(string tool, JsonElement args)
	{
		string text = Str(args, "AbsolutePath");
		string text2 = FileName((text != null && text.Length > 0) ? text : Str(args, "TargetFile"));
		switch (tool)
		{
		case "run_command":
		case "send_command_input":
			return "Running a command";
		case "view_file":
		case "view_file_outline":
		case "view_code_item":
			return (text2.Length > 0) ? ("Reading " + text2) : "Reading files";
		case "write_to_file":
		case "replace_file_content":
		case "multi_replace_file_content":
			return (text2.Length > 0) ? ("Editing " + text2) : "Editing files";
		case "grep_search":
		case "find_by_name":
		case "list_dir":
		case "codebase_search":
			return "Searching the code";
		case "browser_subagent":
		case "read_url_content":
		case "search_web":
			return "Looking on the web";
		default:
			return ToolDetail(tool, args);
		}
	}

	public static AgentSignal? ParseCustom(string name, string json, IReadOnlyDictionary<string, string> query, int? pid)
	{
		JsonElement body = default(JsonElement);
		JsonDocument jsonDocument = null;
		try
		{
			if (!string.IsNullOrWhiteSpace(json))
			{
				jsonDocument = JsonDocument.Parse(json);
				if (jsonDocument.RootElement.ValueKind == JsonValueKind.Object)
				{
					body = jsonDocument.RootElement;
				}
			}
			if (Str(body, "hook_event_name").Length > 0)
			{
				AgentSignal agentSignal = Claude(body, pid);
				return ((object)agentSignal != null) ? agentSignal with
				{
					Agent = AgentKind.Custom,
					SessionId = name + "/" + Session(agentSignal.SessionId),
					Folder = Folder(agentSignal.Folder),
					Transcript = TranscriptPath(agentSignal.Transcript),
					Label = name
				} : null;
			}
			AgentSignalKind? agentSignalKind = Field("event").ToLowerInvariant() switch
			{
				"start" => AgentSignalKind.Start, 
				"thinking" => AgentSignalKind.Prompt, 
				"working" => AgentSignalKind.Tool, 
				"waiting" => AgentSignalKind.Waiting, 
				"done" => AgentSignalKind.Done, 
				"error" => AgentSignalKind.Error, 
				"idle" => AgentSignalKind.Idle, 
				"end" => AgentSignalKind.End, 
				_ => null, 
			};
			if (!agentSignalKind.HasValue)
			{
				return null;
			}
			string text = Field("detail");
			if (text.Length == 0 && agentSignalKind == AgentSignalKind.Prompt)
			{
				text = "Thinking";
			}
			return new AgentSignal(AgentKind.Custom, name + "/" + Session(Field("session")), Folder(Field("cwd")), agentSignalKind.Value, Clip(text), pid, "", name);
		}
		catch (JsonException)
		{
			return null;
		}
		finally
		{
			jsonDocument?.Dispose();
		}
		string Field(string key)
		{
			string text2 = Str(body, key);
			if (text2 == null || text2.Length <= 0)
			{
				if (!query.TryGetValue(key, out string value))
				{
					return "";
				}
				return value;
			}
			return text2;
		}
	}

	private static string Session(string session)
	{
		string text = new string(new ReadOnlySpan<char>(session.Where((char c) => !Unsafe(c)).ToArray())).Trim();
		if (text.Length != 0)
		{
			return text.Substring(0, Math.Min(text.Length, 260));
		}
		return "main";
	}

	private static string Folder(string folder)
	{
		if (folder.Length <= 260 && !folder.Any(Unsafe))
		{
			return folder.Trim();
		}
		return "";
	}

	private static string TranscriptPath(string path)
	{
		int length = path.Length;
		if (length <= 0 || length > 260 || path.Any(Unsafe) || !Path.IsPathFullyQualified(path) || !path.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase))
		{
			return "";
		}
		return path;
	}

	internal static string ToolDetail(string tool, JsonElement input)
	{
		string text = Str(input, "file_path");
		string text2 = FileName((text != null && text.Length > 0) ? text : Str(input, "path"));
		switch (tool)
		{
		case "Edit":
		case "MultiEdit":
		case "patch":
		case "Write":
		case "NotebookEdit":
		case "apply_patch":
		case "write_file":
			return (text2.Length > 0) ? ("Editing " + text2) : "Editing files";
		case "Read":
		case "read_file":
			return (text2.Length > 0) ? ("Reading " + text2) : "Reading files";
		case "Bash":
		case "shell":
		case "exec_command":
		case "local_shell":
		case "PowerShell":
		case "terminal":
			return "Running a command";
		case "Grep":
		case "Glob":
		case "search_files":
		case "LS":
			return "Searching the code";
		case "WebSearch":
		case "web_extract":
		case "web_search":
		case "WebFetch":
			return "Looking on the web";
		case "Task":
		case "Agent":
		case "delegate_task":
			return "Handing work to a subagent";
		case "todo":
		case "TodoWrite":
			return "Planning";
		case "":
			return "Working";
		default:
			if (tool.StartsWith("mcp__", StringComparison.Ordinal))
			{
				string[] array = tool.Split("__");
				if (array != null && array.Length >= 2)
				{
					string text3 = array[1];
					return "Using " + text3;
				}
			}
			return "Using " + tool;
		}
	}

	private static string PermissionDetail(string tool)
	{
		if (tool.Length <= 0)
		{
			return "Wants your permission";
		}
		return "Allow " + tool + "?";
	}

	private static string FileName(string path)
	{
		if (path.Length == 0)
		{
			return "";
		}
		string text = path.TrimEnd('\\', '/');
		int num = text.LastIndexOfAny(new char[2] { '\\', '/' });
		if (num < 0)
		{
			return text;
		}
		return text.Substring(num + 1);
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

	private static int Arr(JsonElement e, string name)
	{
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
		{
			return 0;
		}
		return value.GetArrayLength();
	}

	private static string Clip(string text)
	{
		string text2 = new string(new ReadOnlySpan<char>((from c in text.ReplaceLineEndings(" ")
			where !Unsafe(c)
			select c).ToArray())).Trim();
		if (text2.Length > 60)
		{
			return text2.Substring(0, 59) + "…";
		}
		return text2;
	}

	private static bool Unsafe(char c)
	{
		if (!char.IsControl(c))
		{
			return char.GetUnicodeCategory(c) == UnicodeCategory.Format;
		}
		return true;
	}
}
