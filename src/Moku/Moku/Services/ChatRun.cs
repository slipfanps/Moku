using SkiaSharp;

namespace Moku.Services;

internal sealed record ChatRun(SKFont Font, ushort[] Glyphs, SKPoint[] Points, float Width);
