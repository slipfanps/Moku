using System;

namespace Moku.Core.Integrations;

public sealed record ChatMessage(ChatPlatform Platform, string Id, string Author, string Text, uint Color, DateTimeOffset At, string Amount = "", string Login = "");
