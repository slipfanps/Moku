namespace Moku.Core.Agents;

public enum AgentSignalKind
{
	Start,
	Prompt,
	Tool,
	Waiting,
	Done,
	Error,
	End,
	Idle
}
