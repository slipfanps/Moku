namespace Moku.Core.Deck;

public sealed record DeckResponse(int Status, string ContentType, byte[] Body, string Cache);
