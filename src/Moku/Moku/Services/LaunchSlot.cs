using System.Runtime.CompilerServices;
using SkiaSharp;

namespace Moku.Services;

public sealed record LaunchSlot(string Path, string Label, SKImage? Icon)
{
	public bool IsEmpty => Path.Length == 0;

	public static readonly LaunchSlot Empty = new LaunchSlot("", "", null);

	[CompilerGenerated]
	private LaunchSlot(LaunchSlot original)
	{
		Path = original.Path;
		Label = original.Label;
		Icon = original.Icon;
	}
}
