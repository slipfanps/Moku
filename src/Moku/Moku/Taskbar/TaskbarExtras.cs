using System.Runtime.CompilerServices;
using SkiaSharp;

namespace Moku.Taskbar;

public sealed record TaskbarExtras(bool HasMusic, bool Playing, SKImage? Artwork, string? Timer)
{
	public static readonly TaskbarExtras None = new TaskbarExtras(HasMusic: false, Playing: false, null, null);

	[CompilerGenerated]
	private TaskbarExtras(TaskbarExtras original)
	{
		HasMusic = original.HasMusic;
		Playing = original.Playing;
		Artwork = original.Artwork;
		Timer = original.Timer;
	}
}
