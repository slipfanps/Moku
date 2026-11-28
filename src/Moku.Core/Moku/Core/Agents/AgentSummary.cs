using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Moku.Core.Agents;

public sealed record AgentSummary(string Title, string Prompt, string Reply, AgentActivity Activity, string FirstPrompt = "", IReadOnlyList<AgentStep>? Steps = null, int TodoDone = 0, int TodoTotal = 0)
{
	public string Name
	{
		get
		{
			if (Title.Length <= 0)
			{
				return FirstPrompt;
			}
			return Title;
		}
	}

	public static readonly AgentSummary Empty = new AgentSummary("", "", "", AgentActivity.None);

	[CompilerGenerated]
	private AgentSummary(AgentSummary original)
	{
		Title = original.Title;
		Prompt = original.Prompt;
		Reply = original.Reply;
		Activity = original.Activity;
		FirstPrompt = original.FirstPrompt;
		Steps = original.Steps;
		TodoDone = original.TodoDone;
		TodoTotal = original.TodoTotal;
	}
}
