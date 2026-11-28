using Moku.Core.Integrations;

namespace Moku.Services;

internal readonly record struct ChatView(ChatLog Log, ChatSource Twitch, ChatSource YouTube);
