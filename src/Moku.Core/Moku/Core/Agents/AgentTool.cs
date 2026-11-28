using System;
using System.Collections.Generic;

namespace Moku.Core.Agents;

public static class AgentTool
{
	public static AgentToolKind Of(AgentState state, string detail)
	{
		if (state == AgentState.Waiting)
		{
			return AgentToolKind.Asking;
		}
		if (detail.Length == 0 || detail == "Working")
		{
			return AgentToolKind.Thinking;
		}
		if (detail.StartsWith("Editing", StringComparison.Ordinal))
		{
			return AgentToolKind.Editing;
		}
		if (detail.StartsWith("Reading", StringComparison.Ordinal))
		{
			return AgentToolKind.Reading;
		}
		if (detail.StartsWith("Running", StringComparison.Ordinal))
		{
			return AgentToolKind.Command;
		}
		if (detail.StartsWith("Searching", StringComparison.Ordinal))
		{
			return AgentToolKind.Searching;
		}
		if (detail.StartsWith("Looking on the web", StringComparison.Ordinal))
		{
			return AgentToolKind.Web;
		}
		if (detail.StartsWith("Handing work", StringComparison.Ordinal))
		{
			return AgentToolKind.Subagent;
		}
		if (detail.StartsWith("Planning", StringComparison.Ordinal))
		{
			return AgentToolKind.Planning;
		}
		return AgentToolKind.Other;
	}

	public static (int Working, int Waiting, int Done, int Errors) Tally(IEnumerable<AgentSession> sessions)
	{
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		using (IEnumerator<AgentSession> enumerator = sessions.GetEnumerator())
		{
			while (enumerator.MoveNext())
			{
				switch (enumerator.Current.State)
				{
				case AgentState.Working:
				case AgentState.Unknown:
					num++;
					break;
				case AgentState.Waiting:
					num2++;
					break;
				case AgentState.Done:
					num3++;
					break;
				case AgentState.Error:
					num4++;
					break;
				}
			}
		}
		return (Working: num, Waiting: num2, Done: num3, Errors: num4);
	}
}
