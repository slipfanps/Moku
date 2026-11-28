using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Moku.Core.Agents;

namespace Moku.Services;

internal static class AgentHooks
{
	private static volatile bool _anyConnected;

	private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

	public static string ConfigFile(AgentKind agent)
	{
		return agent switch
		{
			AgentKind.Claude => Path.Combine(Folder("CLAUDE_CONFIG_DIR", Path.Combine(Home, ".claude")), "settings.json"), 
			AgentKind.Codex => Path.Combine(Folder("CODEX_HOME", Path.Combine(Home, ".codex")), "hooks.json"), 
			AgentKind.Antigravity => Path.Combine(Home, ".gemini", "config", "hooks.json"), 
			AgentKind.Custom => "", 
			_ => Path.Combine(Folder("HERMES_HOME", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "hermes")), "config.yaml"), 
		};
	}

	private static string Folder(string variable, string fallback)
	{
		string environmentVariable = Environment.GetEnvironmentVariable(variable);
		if (environmentVariable == null || environmentVariable.Length <= 0)
		{
			return fallback;
		}
		return Environment.ExpandEnvironmentVariables(environmentVariable);
	}

	public static bool Present(AgentKind agent)
	{
		return agent switch
		{
			AgentKind.Custom => false, 
			AgentKind.Antigravity => new string[3] { "config", "antigravity", "antigravity-cli" }.Any((string f) => Directory.Exists(Path.Combine(Home, ".gemini", f))), 
			_ => Directory.Exists(Path.GetDirectoryName(ConfigFile(agent))), 
		};
	}

	public static bool Connected(AgentKind agent)
	{
		try
		{
			string text = ConfigFile(agent);
			if (text.Length == 0 || !File.Exists(text))
			{
				return false;
			}
			string text2 = File.ReadAllText(text);
			return agent switch
			{
				AgentKind.Claude => AgentHookFiles.HasClaude(text2), 
				AgentKind.Codex => AgentHookFiles.HasCodex(text2), 
				AgentKind.Antigravity => AgentHookFiles.HasAntigravity(text2), 
				_ => AgentHookFiles.HasHermes(text2), 
			};
		}
		catch (Exception ex)
		{
			Log.Write($"Agent hooks ({agent}): {ex.Message}");
			return false;
		}
	}

	public static bool AnyConnected()
	{
		return _anyConnected;
	}

	public static void Refresh()
	{
		_anyConnected = Enum.GetValues<AgentKind>().Any(Connected);
	}

	public static (bool Ok, string Message) Connect(AgentKind agent, int port)
	{
		if (!Present(agent))
		{
			return (Ok: false, Message: NotFound(agent));
		}
		return Change(agent, (string text) => agent switch
		{
			AgentKind.Claude => AgentHookFiles.AddClaude(text, port), 
			AgentKind.Codex => AgentHookFiles.AddCodex(text, port), 
			AgentKind.Antigravity => AgentHookFiles.AddAntigravity(text, port), 
			_ => AgentHookFiles.AddHermes(text, port), 
		}, port);
	}

	public static (bool Ok, string Message) Disconnect(AgentKind agent)
	{
		string text2 = ConfigFile(agent);
		if (text2 == null || text2.Length <= 0 || !File.Exists(text2))
		{
			return (Ok: true, Message: "");
		}
		return Change(agent, (string text) => agent switch
		{
			AgentKind.Claude => AgentHookFiles.RemoveClaude(text), 
			AgentKind.Codex => AgentHookFiles.RemoveCodex(text), 
			AgentKind.Antigravity => AgentHookFiles.RemoveAntigravity(text), 
			_ => AgentHookFiles.RemoveHermes(text), 
		});
	}

	public static void FollowPort(int port)
	{
		AgentKind[] values = Enum.GetValues<AgentKind>();
		foreach (AgentKind agent in values)
		{
			if (Connected(agent))
			{
				Connect(agent, port);
			}
		}
	}

	private static (bool Ok, string Message) Change(AgentKind agent, Func<string, string?> edit, int port = 0)
	{
		string text = ConfigFile(agent);
		try
		{
			string text2 = (File.Exists(text) ? File.ReadAllText(text) : "");
			string text3 = edit(text2);
			if (text3 == null)
			{
				return (Ok: false, Message: "Its hooks section is written in a way Moku won't edit. Add an outbound webhook to " + AgentHookFiles.Url(port, agent) + " yourself.");
			}
			if (text3 == text2)
			{
				return (Ok: true, Message: "");
			}
			string text4 = text + ".moku-backup";
			if (File.Exists(text) && !File.Exists(text4))
			{
				File.Copy(text, text4);
			}
			string directoryName = Path.GetDirectoryName(text);
			if (directoryName != null && directoryName.Length > 0)
			{
				Directory.CreateDirectory(directoryName);
			}
			string text5 = text + ".moku-tmp";
			File.WriteAllText(text5, text3);
			File.Move(text5, text, overwrite: true);
			Refresh();
			Log.Write($"Agent hooks ({agent}): {text} updated");
			return (Ok: true, Message: "");
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is JsonException) ? 1 : 0) != 0)
		{
			Log.Write($"Agent hooks ({agent}): {ex.Message}");
			return (Ok: false, Message: (ex is JsonException) ? "Its settings file isn't valid JSON, so Moku left it alone." : ("Moku couldn't write its settings file: " + ex.Message));
		}
	}

	private static string NotFound(AgentKind agent)
	{
		return agent switch
		{
			AgentKind.Claude => "Claude Code isn't set up on this PC yet: run claude once, then connect.", 
			AgentKind.Codex => "Codex isn't set up on this PC yet: run codex once, then connect.", 
			AgentKind.Antigravity => "Antigravity isn't set up on this PC yet: open it once, then connect.", 
			_ => "Hermes isn't set up on this PC yet: run hermes once, then connect.", 
		};
	}
}
