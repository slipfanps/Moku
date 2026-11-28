using SkiaSharp;

namespace Moku.Services;

internal readonly record struct PlacedRun(ChatRun Run, float X, int Line, SKColor Color);
