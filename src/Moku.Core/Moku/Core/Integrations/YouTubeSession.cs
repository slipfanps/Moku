using System.Collections.Generic;

namespace Moku.Core.Integrations;

public sealed record YouTubeSession(string Continuation, string ClientVersion, string ApiKey, IReadOnlyList<ChatMessage> Messages);
