namespace Moku.Core.Deck;

public sealed record DeckAction(string Id, string Label, string Group, string Icon, bool Confirm = false);
