using System;

namespace Moku.Core.Deck;

public sealed record DeckDevice(string Id, string Name, string TokenHash, DateTimeOffset AddedAt, DateTimeOffset? LastSeen = null);
