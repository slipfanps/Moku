namespace Moku.Core.Deck;

public readonly record struct DeckPoll(DeckPollState State, string? Token = null);
