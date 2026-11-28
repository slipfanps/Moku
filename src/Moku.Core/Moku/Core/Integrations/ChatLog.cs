using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Moku.Core.Integrations;

public sealed record ChatLog(IReadOnlyList<ChatMessage> Messages)
{
	public static readonly ChatLog Empty = new ChatLog(Array.Empty<ChatMessage>());

	public ChatLog Add(ChatMessage message, int capacity)
	{
		if (message.Id.Length > 0 && Messages.Any((ChatMessage m) => m.Platform == message.Platform && m.Id == message.Id))
		{
			return this;
		}
		int count = Math.Max(0, Messages.Count + 1 - capacity);
		List<ChatMessage> list = new List<ChatMessage>();
		list.AddRange(Messages.Skip(count));
		list.Add(message);
		return new ChatLog(new _003C_003Ez__ReadOnlyList<ChatMessage>(list));
	}

	public ChatLog Remove(Func<ChatMessage, bool> taken)
	{
		if (!Messages.Any(taken))
		{
			return this;
		}
		List<ChatMessage> list = new List<ChatMessage>();
		list.AddRange(Messages.Where((ChatMessage m) => !taken(m)));
		return new ChatLog(new _003C_003Ez__ReadOnlyList<ChatMessage>(list));
	}

	[CompilerGenerated]
	private ChatLog(ChatLog original)
	{
		Messages = original.Messages;
	}
}
