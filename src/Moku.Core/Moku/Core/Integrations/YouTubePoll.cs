using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Moku.Core.Integrations;

public sealed record YouTubePoll(IReadOnlyList<ChatMessage> Messages, string? Continuation, int TimeoutMs, IReadOnlyList<string> Deleted)
{
	public static readonly YouTubePoll Ended = new YouTubePoll(Array.Empty<ChatMessage>(), null, 0, Array.Empty<string>());

	[CompilerGenerated]
	private YouTubePoll(YouTubePoll original)
	{
		Messages = original.Messages;
		Continuation = original.Continuation;
		TimeoutMs = original.TimeoutMs;
		Deleted = original.Deleted;
	}
}
