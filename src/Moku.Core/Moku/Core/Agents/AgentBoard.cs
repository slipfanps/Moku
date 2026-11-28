using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Agents;

public sealed class AgentBoard
{
	public static readonly TimeSpan DoneFor = TimeSpan.FromSeconds(4L);

	public static readonly TimeSpan SilentAfter = TimeSpan.FromMinutes(10L);

	public static readonly TimeSpan ForgetAfter = TimeSpan.FromHours(3);

	public const int MaxSessions = 8;

	public static readonly AgentBoard Empty = new AgentBoard(Array.Empty<AgentSession>());

	public IReadOnlyList<AgentSession> Sessions { get; }

	public IReadOnlyList<AgentSession> ByUrgency
	{
		get
		{
			List<AgentSession> list = new List<AgentSession>();
			list.AddRange(from s in Sessions
				orderby s.Urgency, s.LastEvent descending
				select s);
			return new _003C_003Ez__ReadOnlyList<AgentSession>(list);
		}
	}

	public AgentSession? Lead => ByUrgency.FirstOrDefault((AgentSession s) => s.State != AgentState.Listening);

	public bool AnyWaiting => Sessions.Any((AgentSession s) => s.State == AgentState.Waiting);

	private AgentBoard(IReadOnlyList<AgentSession> sessions)
	{
		Sessions = sessions;
	}

	public IReadOnlyList<AgentSession> ByAttention(IReadOnlyCollection<string>? unseen)
	{
		List<AgentSession> list = new List<AgentSession>();
		list.AddRange(from s in Sessions
			orderby Attention(s, unseen), s.LastEvent descending
			select s);
		return new _003C_003Ez__ReadOnlyList<AgentSession>(list);
	}

	private static int Attention(AgentSession s, IReadOnlyCollection<string>? unseen)
	{
		switch (s.State)
		{
		case AgentState.Waiting:
			return 0;
		case AgentState.Error:
			return 1;
		case AgentState.Done:
			return 2;
		case AgentState.Listening:
			if (unseen != null && unseen.Contains(s.Key))
			{
				return 2;
			}
			break;
		case AgentState.Working:
			return 3;
		case AgentState.Unknown:
			return 4;
		}
		return 5;
	}

	public AgentBoard Apply(AgentSignal signal, DateTimeOffset now)
	{
		if (signal.SessionId.Length == 0)
		{
			return this;
		}
		AgentSession existing = Sessions.FirstOrDefault((AgentSession s) => s.Agent == signal.Agent && s.SessionId == signal.SessionId);
		IEnumerable<AgentSession> enumerable = Sessions.Where((AgentSession s) => (object)s != existing);
		if (signal.Kind == AgentSignalKind.End)
		{
			List<AgentSession> list = new List<AgentSession>();
			list.AddRange(enumerable);
			return new AgentBoard(new _003C_003Ez__ReadOnlyList<AgentSession>(list));
		}
		AgentState agentState;
		switch (signal.Kind)
		{
		case AgentSignalKind.Start:
		case AgentSignalKind.Idle:
			agentState = AgentState.Listening;
			break;
		case AgentSignalKind.Prompt:
		case AgentSignalKind.Tool:
			agentState = AgentState.Working;
			break;
		case AgentSignalKind.Waiting:
			agentState = AgentState.Waiting;
			break;
		case AgentSignalKind.Done:
			agentState = AgentState.Done;
			break;
		default:
			agentState = AgentState.Error;
			break;
		}
		AgentState agentState2 = agentState;
		DateTimeOffset since = (((object)existing != null && existing.State == agentState2) ? existing.Since : now);
		string detail = ((signal.Detail.Length > 0) ? signal.Detail : (((object)existing != null && existing.State == agentState2) ? existing.Detail : ""));
		string folder = ((signal.Folder.Length > 0) ? signal.Folder : (existing?.Folder ?? ""));
		string transcript = ((signal.Transcript.Length > 0) ? signal.Transcript : (existing?.Transcript ?? ""));
		AgentSession element = new AgentSession(signal.Agent, signal.SessionId, folder, agentState2, detail, since, now, signal.Pid ?? existing?.Pid, transcript, (signal.Label.Length > 0) ? signal.Label : (existing?.Label ?? ""));
		IEnumerable<AgentSession> collection = (from s in enumerable.Append(element)
			orderby s.LastEvent descending
			select s).Take(8);
		List<AgentSession> list2 = new List<AgentSession>();
		list2.AddRange(collection);
		return new AgentBoard(new _003C_003Ez__ReadOnlyList<AgentSession>(list2));
	}

	public AgentBoard Tick(DateTimeOffset now)
	{
		bool flag = false;
		List<AgentSession> list = new List<AgentSession>(Sessions.Count);
		foreach (AgentSession session in Sessions)
		{
			if (now - session.LastEvent > ForgetAfter)
			{
				flag = true;
				continue;
			}
			AgentSession agentSession = session;
			if ((object)agentSession == null)
			{
				goto IL_00cf;
			}
			AgentState state = agentSession.State;
			AgentSession agentSession2;
			if (state != AgentState.Working)
			{
				if (state != AgentState.Done || !(now - session.Since >= DoneFor))
				{
					goto IL_00cf;
				}
				agentSession2 = session with
				{
					State = AgentState.Listening,
					Since = now,
					Detail = ""
				};
			}
			else
			{
				if (!(now - session.LastEvent >= SilentAfter))
				{
					goto IL_00cf;
				}
				agentSession2 = session with
				{
					State = AgentState.Unknown,
					Since = now
				};
			}
			goto IL_00d2;
			IL_00cf:
			agentSession2 = session;
			goto IL_00d2;
			IL_00d2:
			AgentSession agentSession3 = agentSession2;
			flag = flag || (object)agentSession3 != session;
			list.Add(agentSession3);
		}
		if (!flag)
		{
			return this;
		}
		return new AgentBoard(list);
	}

	public AgentBoard ForgetIdle()
	{
		List<AgentSession> list = new List<AgentSession>();
		list.AddRange(Sessions.Where(delegate(AgentSession s)
		{
			AgentState state = s.State;
			return (uint)(state - 1) <= 1u;
		}));
		return new AgentBoard(new _003C_003Ez__ReadOnlyList<AgentSession>(list));
	}
}
