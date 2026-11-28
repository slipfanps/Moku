using SkiaSharp;

namespace Moku.Services;

public sealed record WebTile(WebSite Site, SKImage? Icon, bool Pinned);
