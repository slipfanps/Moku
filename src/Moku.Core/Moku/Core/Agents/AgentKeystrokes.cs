using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Agents;

public static class AgentKeystrokes
{
	public const int MaxReply = 4000;

	public static string? NewConversationCommand(AgentKind agent)
	{
		return agent switch
		{
			AgentKind.Claude => "/clear", 
			AgentKind.Codex => "/new", 
			_ => null, 
		};
	}

	public static bool CanStop(AgentKind agent)
	{
		if ((uint)agent <= 1u)
		{
			return true;
		}
		return false;
	}

	public static IReadOnlyList<KeyStep> Reply(string text)
	{
		string source = string.Join(" ", from l in text.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
			select l.Trim() into l
			where l.Length > 0
			select l);
		source = new string(new ReadOnlySpan<char>(source.Where((char c) => !char.IsControl(c)).ToArray()));
		if (source.Length > 4000)
		{
			source = source.Substring(0, 4000);
		}
		if (source.Length == 0)
		{
			return Array.Empty<KeyStep>();
		}
		return new _003C_003Ez__ReadOnlyArray<KeyStep>(new KeyStep[3]
		{
			KeyStep.Type(source),
			KeyStep.Pause(PauseBeforeEnter(source.Length)),
			KeyStep.Enter
		});
	}

	public static IReadOnlyList<KeyStep> Stop(AgentKind agent)
	{
		if (!CanStop(agent))
		{
			return Array.Empty<KeyStep>();
		}
		return new _003C_003Ez__ReadOnlySingleElementList<KeyStep>(KeyStep.Escape);
	}

	public static IReadOnlyList<KeyStep> NewConversation(AgentKind agent, bool working)
	{
		string text = NewConversationCommand(agent);
		if (text == null)
		{
			return Array.Empty<KeyStep>();
		}
		List<KeyStep> list = new List<KeyStep>();
		if (working && CanStop(agent))
		{
			list.AddRange(new _003C_003Ez__ReadOnlyArray<KeyStep>(new KeyStep[2]
			{
				KeyStep.Escape,
				KeyStep.Pause(600)
			}));
		}
		list.AddRange(new _003C_003Ez__ReadOnlyArray<KeyStep>(new KeyStep[3]
		{
			KeyStep.Type(text),
			KeyStep.Pause(PauseBeforeEnter(text.Length)),
			KeyStep.Enter
		}));
		return list;
	}

	internal static int PauseBeforeEnter(int length)
	{
		return Math.Min(3000, 900 + length * 5);
	}
}
