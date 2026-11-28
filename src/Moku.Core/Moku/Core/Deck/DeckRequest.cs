namespace Moku.Core.Deck;

public sealed record DeckRequest(string Method, string Path, string Host, string ContentType, string Authorization, byte[] Body, string Address, string UserAgent);
