using System.Collections.Generic;

namespace Moku.Core.Agents;

public sealed class AgentTranscriptReader
{
	private readonly AgentTranscript.Turn _turn = new AgentTranscript.Turn();

	public AgentSummary Summary => _turn.ToSummary();

	public void Feed(IEnumerable<string> lines)
	{
		foreach (string line in lines)
		{
			AgentTranscript.ReadLine(line, _turn);
		}
	}
}
