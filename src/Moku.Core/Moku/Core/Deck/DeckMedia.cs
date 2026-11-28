namespace Moku.Core.Deck;

public sealed record DeckMedia(string Title, string Artist, bool Playing, double Position, double DurationSeconds, bool CanSeek, int ArtVersion);
