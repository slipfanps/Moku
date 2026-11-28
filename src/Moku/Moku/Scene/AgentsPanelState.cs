using System;
using System.Collections.Generic;
using System.Linq;
using Moku.Core.Agents;

namespace Moku.Scene;

public readonly record struct AgentsPanelState(AgentBoard Board, DateTimeOffset Now, bool Connected, AgentSession? Open = null, AgentSummary? Summary = null, bool? CanType = null, IReadOnlyDictionary<string, string>? Names = null, string HostApp = "", IReadOnlyCollection<string>? Unseen = null, int Scroll = 0)
{
	public IReadOnlyList<AgentSession> Ordered => Board.ByAttention(Unseen);

	public IReadOnlyList<AgentSession> Sessions => Board.Sessions;

	public IReadOnlyList<AgentSession> ByUrgency => Board.ByUrgency;

	public AgentSession? Lead => Board.Lead;

	public static readonly AgentsPanelState Off = new AgentsPanelState(AgentBoard.Empty, DateTimeOffset.MinValue, Connected: false, null, null, null);

	public bool IsUnseen(AgentSession session)
	{
		return Unseen?.Contains(session.Key) ?? false;
	}

	public string NameOf(AgentSession session)
	{
		if (session.Transcript.Length > 0)
		{
			string text = Names?.GetValueOrDefault(session.Transcript);
			if (text != null)
			{
				return text;
			}
		}
		return "";
	}
}
