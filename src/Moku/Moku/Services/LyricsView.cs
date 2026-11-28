namespace Moku.Services;

internal sealed record LyricsView(MediaSnapshot Media, LyricsService.Result Lyrics, bool Enabled, bool MusicSource = true);
