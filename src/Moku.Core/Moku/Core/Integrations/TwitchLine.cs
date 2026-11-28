namespace Moku.Core.Integrations;

public readonly record struct TwitchLine(TwitchLineKind Kind, ChatMessage? Message = null, string Text = "");
