using System.Runtime.CompilerServices;
using SkiaSharp;

namespace Moku.Services;

internal sealed record ChatLook(SKColor Background, byte Opacity, SKColor Text, float TextSize, SKColor Accent, float CornerRadius)
{
	public bool SeeThrough => Opacity < 90;

	public static readonly ChatLook Default = new ChatLook(new SKColor(11, 11, 12), 235, new SKColor(245, 245, 247), 14f, new SKColor(10, 132, byte.MaxValue), 22f);

	[CompilerGenerated]
	private ChatLook(ChatLook original)
	{
		Background = original.Background;
		Opacity = original.Opacity;
		Text = original.Text;
		TextSize = original.TextSize;
		Accent = original.Accent;
		CornerRadius = original.CornerRadius;
	}
}
