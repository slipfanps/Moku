using System.Runtime.CompilerServices;
using Moku.Core.Media;

namespace Moku.Services;

public sealed record MediaSnapshot(bool HasSession, bool IsPlaying, string Title, string Artist, string AppId, MediaTimeline Timeline, bool CanSeek, bool CanSkipNext, bool CanSkipPrevious, int ArtworkVersion, string Album = "")
{
	public static readonly MediaSnapshot Empty = new MediaSnapshot(HasSession: false, IsPlaying: false, "", "", "", MediaTimeline.Empty, CanSeek: false, CanSkipNext: false, CanSkipPrevious: false, 0);

	[CompilerGenerated]
	private MediaSnapshot(MediaSnapshot original)
	{
		HasSession = original.HasSession;
		IsPlaying = original.IsPlaying;
		Title = original.Title;
		Artist = original.Artist;
		AppId = original.AppId;
		Timeline = original.Timeline;
		CanSeek = original.CanSeek;
		CanSkipNext = original.CanSkipNext;
		CanSkipPrevious = original.CanSkipPrevious;
		ArtworkVersion = original.ArtworkVersion;
		Album = original.Album;
	}
}
