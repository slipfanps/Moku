namespace Moku.Core.Agents;

public sealed record AgentSignal(AgentKind Agent, string SessionId, string Folder, AgentSignalKind Kind, string Detail = "", int? Pid = null, string Transcript = "", string Label = "");
