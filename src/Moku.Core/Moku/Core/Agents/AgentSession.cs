using System;

namespace Moku.Core.Agents;

public sealed record AgentSession(AgentKind Agent, string SessionId, string Folder, AgentState State, string Detail, DateTimeOffset Since, DateTimeOffset LastEvent, int? Pid, string Transcript = "", string Label = "")
{
	public string Key => $"{Agent}:{SessionId}";

	public string Project
	{
		get
		{
			string text = Folder.TrimEnd('\\', '/');
			int num = text.LastIndexOfAny(new char[2] { '\\', '/' });
			if (num < 0)
			{
				return text;
			}
			return text.Substring(num + 1);
		}
	}

	public int Urgency => State switch
	{
		AgentState.Waiting => 0, 
		AgentState.Error => 1, 
		AgentState.Working => 2, 
		AgentState.Done => 3, 
		AgentState.Unknown => 4, 
		_ => 5, 
	};
}
