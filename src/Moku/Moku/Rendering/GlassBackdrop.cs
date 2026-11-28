using SkiaSharp;

namespace Moku.Rendering;

public sealed record GlassBackdrop(SKImage Image, SKPointI Origin, float Luminance, float Scale = 1f);
