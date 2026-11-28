using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using SkiaSharp;
using Xunit;

namespace Moku.Tests;

/// <summary>
/// Regenerates Moku's brand art (the "capsule and pixel" mark, variant A) from one geometry:
/// app.ico, the embedded logo-128.png, the AppX tiles, the Deck's touch icon and the master SVGs.
/// It does nothing unless MOKU_GEN_BRAND=1, so ordinary test runs never rewrite tracked files:
///   $env:MOKU_GEN_BRAND='1'; dotnet test tests\Moku.Tests -c Release --filter FullyQualifiedName~BrandAssetsGenerator
/// Set MOKU_BRAND_PREVIEW_DIR to a folder to also get enlarged previews for judging the small sizes by eye.
/// </summary>
public class BrandAssetsGenerator
{
    // Master geometry, on a 120 x 120 grid.
    internal const float Grid = 120f;
    internal const double SquircleExponent = 5.0;
    internal static readonly SKRect CapsuleRect = SKRect.Create(18f, 49f, 52f, 22f); // fully round ends (radius 11)
    internal static readonly SKRect PixelRect = SKRect.Create(78f, 49f, 22f, 22f);
    internal const float PixelCornerRadius = 4.5f;

    internal static readonly SKColor BackgroundTop = new(0x3A, 0x3B, 0x3F);
    internal static readonly SKColor BackgroundBottom = new(0x15, 0x16, 0x18);
    internal const float SheenOpacity = 0.22f; // white at the top, gone by half height
    internal static readonly SKColor CapsuleColor = new(0xF5, 0xF5, 0xF7);
    internal static readonly SKColor PixelColor = new(0x0A, 0x84, 0xFF);

    /// <summary>
    /// Optical sizes: at these squircle sizes (px) the glyph is drawn larger than the master and on whole pixels,
    /// as capsule width, gap and height (the pixel is height x height). Between 32 and 64 px the glyph eases back
    /// to the master proportions; from 64 px up it is the master, snapped to whole pixels.
    /// </summary>
    internal static readonly Dictionary<int, (int Capsule, int Gap, int Height)> SmallGlyphs = new()
    {
        [16] = (8, 2, 4),
        [20] = (10, 1, 5),
        [24] = (12, 2, 6),
        [32] = (16, 2, 8),
    };

    /// <summary>ICO entries: size and the transparent inset around the squircle (matching the previous icon).</summary>
    internal static readonly (int Size, int Inset)[] IcoEntries =
    {
        (16, 0), (20, 0), (24, 0), (32, 0), (40, 0), (48, 0), (64, 5), (128, 11), (256, 22),
    };

    private const int OctantSegments = 6; // 48 Béziers in all, within 0.005 grid units of the true curve

    [Fact]
    public void GenerateBrandAssets()
    {
        if (Environment.GetEnvironmentVariable("MOKU_GEN_BRAND") != "1")
        {
            return;
        }

        double error = SquircleMaxError();
        Assert.True(error < 0.01, $"Squircle curve is {error:0.0000} grid units off the superellipse");

        string root = FindRepoRoot();
        string app = Path.Combine(root, "src", "Moku");
        string assets = Path.Combine(root, "assets");
        string brand = Path.Combine(assets, "brand");
        Directory.CreateDirectory(brand);

        string ico = Path.Combine(app, "app.ico");
        File.WriteAllBytes(ico, BuildIco());

        WritePng(Path.Combine(app, "Moku.Assets.logo-128.png"), RenderTile(128, 128, SKRectI.Create(11, 11, 106, 106)));
        WritePng(Path.Combine(assets, "Square44x44Logo.png"), RenderTile(44, 44, SKRectI.Create(3, 3, 38, 38)));
        WritePng(Path.Combine(assets, "StoreLogo.png"), RenderTile(50, 50, SKRectI.Create(3, 3, 44, 44)));
        WritePng(Path.Combine(assets, "Square150x150Logo.png"), RenderTile(150, 150, SKRectI.Create(21, 21, 108, 108)));
        WritePng(Path.Combine(assets, "Wide310x150Logo.png"), RenderTile(310, 150, SKRectI.Create(101, 21, 108, 108)));
        // The Deck's apple-touch-icon: opaque and full bleed, because iOS (and the Deck's own CSS) round the corners.
        WritePng(Path.Combine(root, "src", "Moku.Core", "Moku.Core.Deck.icon.png"), RenderTile(180, 180, SKRectI.Create(0, 0, 180, 180), fullBleed: true));

        File.WriteAllText(Path.Combine(brand, "moku-icon.svg"), IconSvg(), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(brand, "moku-mark.svg"), MarkSvg(), new UTF8Encoding(false));

        byte[] written = File.ReadAllBytes(ico);
        Assert.Equal(1, BitConverter.ToUInt16(written, 2));
        Assert.Equal(IcoEntries.Length, BitConverter.ToUInt16(written, 4));

        string? preview = Environment.GetEnvironmentVariable("MOKU_BRAND_PREVIEW_DIR");
        if (!string.IsNullOrWhiteSpace(preview))
        {
            WritePreviews(preview, root);
        }
    }

    // ---- Drawing ----------------------------------------------------------------------------------------------

    /// <summary>Draws the icon into <paramref name="box"/> on a transparent canvas (or fills the whole canvas when full bleed).</summary>
    internal static SKImage RenderTile(int width, int height, SKRectI box, bool fullBleed = false)
    {
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, fullBleed ? SKAlphaType.Opaque : SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        SKCanvas canvas = surface.Canvas;
        canvas.Clear(fullBleed ? BackgroundBottom : SKColors.Transparent);

        using SKPath shape = fullBleed ? RectPath(box) : SquirclePath(box.Left, box.Top, box.Width);

        using (var paint = new SKPaint { IsAntialias = true })
        using (var shader = SKShader.CreateLinearGradient(
            new SKPoint(0, box.Top), new SKPoint(0, box.Bottom),
            new[] { BackgroundTop, BackgroundBottom }, null, SKShaderTileMode.Clamp))
        {
            paint.Shader = shader;
            canvas.DrawPath(shape, paint);
        }

        using (var paint = new SKPaint { IsAntialias = true })
        using (var shader = SKShader.CreateLinearGradient(
            new SKPoint(0, box.Top), new SKPoint(0, box.Top + box.Height / 2f),
            new[] { SKColors.White.WithAlpha((byte)MathF.Round(255f * SheenOpacity)), SKColors.White.WithAlpha(0) },
            null, SKShaderTileMode.Clamp))
        {
            paint.Shader = shader;
            canvas.DrawPath(shape, paint);
        }

        var (capsule, pixel, pixelRadius) = LayoutGlyph(box.Left, box.Top, box.Width);
        using (var paint = new SKPaint { IsAntialias = true, Color = CapsuleColor })
        {
            canvas.DrawRoundRect(capsule, capsule.Height / 2f, capsule.Height / 2f, paint);
            paint.Color = PixelColor;
            canvas.DrawRoundRect(pixel, pixelRadius, pixelRadius, paint);
        }

        return surface.Snapshot();
    }

    /// <summary>Places the capsule and the pixel on whole pixels for a squircle of <paramref name="size"/> px at (left, top).</summary>
    internal static (SKRect Capsule, SKRect Pixel, float PixelRadius) LayoutGlyph(int left, int top, int size)
    {
        int capsule, gap, height;
        // The master glyph sits 1/120 left of centre (it spans 18..100); small sizes round an odd leftover pixel to the left too.
        float leftBias = 0.01f;
        if (SmallGlyphs.TryGetValue(size, out var small))
        {
            (capsule, gap, height) = small;
        }
        else
        {
            var optical = SmallGlyphs[32];
            float t = Math.Clamp((64f - size) / 32f, 0f, 1f); // 1 at 32 px and below, 0 at 64 px and up
            height = Snap(Lerp(PixelRect.Height / Grid, optical.Height / 32f, t) * size);
            gap = Math.Max(1, Snap(Lerp((PixelRect.Left - CapsuleRect.Right) / Grid, optical.Gap / 32f, t) * size));
            capsule = Snap(Lerp(CapsuleRect.Width / Grid, optical.Capsule / 32f, t) * size);
            leftBias += (1f - t) * ((Grid / 2f) - (CapsuleRect.Left + PixelRect.Right) / 2f) / Grid * size;
        }

        int total = capsule + gap + height;
        int x = left + Snap((size - total) / 2f - leftBias);
        int y = top + (size - height) / 2;
        var capsuleRect = SKRect.Create(x, y, capsule, height);
        var pixelRect = SKRect.Create(x + capsule + gap, y, height, height);
        return (capsuleRect, pixelRect, height * PixelCornerRadius / PixelRect.Height);
    }

    // ---- Squircle (superellipse |x|^5 + |y|^5 = 1) ----------------------------------------------------------

    /// <summary>One quadrant, in math axes (y up), from (0, 1) to (1, 0), as cubic Béziers [p0, c1, c2, p3].</summary>
    private static readonly double[][][] Quadrant = BuildQuadrant();

    private static double[][][] BuildQuadrant()
    {
        double n = SquircleExponent;
        double diagonal = Math.Pow(0.5, 1.0 / n); // where the curve crosses y = x
        double Y(double x) => Math.Pow(1.0 - Math.Pow(x, n), 1.0 / n);
        double Slope(double x) => -Math.Pow(x, n - 1.0) * Math.Pow(1.0 - Math.Pow(x, n), 1.0 / n - 1.0);

        // Octant from the top middle to the diagonal, parameterised by x (smooth there), denser toward the corner.
        var octant = new List<double[][]>();
        for (int i = 0; i < OctantSegments; i++)
        {
            double u0 = (double)i / OctantSegments, u1 = (double)(i + 1) / OctantSegments;
            double x0 = diagonal * (1.0 - (1.0 - u0) * (1.0 - u0));
            double x1 = diagonal * (1.0 - (1.0 - u1) * (1.0 - u1));
            double h = (x1 - x0) / 3.0;
            octant.Add(new[]
            {
                new[] { x0, Y(x0) },
                new[] { x0 + h, Y(x0) + h * Slope(x0) },
                new[] { x1 - h, Y(x1) - h * Slope(x1) },
                new[] { x1, Y(x1) },
            });
        }

        // The other octant is the mirror image across y = x, walked backwards.
        var quadrant = new List<double[][]>(octant);
        for (int i = octant.Count - 1; i >= 0; i--)
        {
            double[][] s = octant[i];
            quadrant.Add(new[] { Swap(s[3]), Swap(s[2]), Swap(s[1]), Swap(s[0]) });
        }

        return quadrant.ToArray();

        static double[] Swap(double[] p) => new[] { p[1], p[0] };
    }

    /// <summary>The whole closed outline, clockwise on screen from the top middle, in unit math coordinates.</summary>
    private static IEnumerable<double[][]> Outline()
    {
        foreach (double[][] s in Quadrant) yield return s; // top -> right
        for (int i = Quadrant.Length - 1; i >= 0; i--) yield return Reverse(Mirror(Quadrant[i], 1, -1)); // right -> bottom
        foreach (double[][] s in Quadrant) yield return Mirror(s, -1, -1); // bottom -> left
        for (int i = Quadrant.Length - 1; i >= 0; i--) yield return Reverse(Mirror(Quadrant[i], -1, 1)); // left -> top

        static double[][] Mirror(double[][] s, int sx, int sy) =>
            Array.ConvertAll(s, p => new[] { p[0] * sx, p[1] * sy });

        static double[][] Reverse(double[][] s) => new[] { s[3], s[2], s[1], s[0] };
    }

    private static (double X, double Y) Map(double[] p, double left, double top, double size) =>
        (left + size / 2.0 * (1.0 + p[0]), top + size / 2.0 * (1.0 - p[1]));

    internal static SKPath SquirclePath(float left, float top, float size)
    {
        using var path = new SKPathBuilder();
        bool first = true;
        foreach (double[][] s in Outline())
        {
            if (first)
            {
                var (sx, sy) = Map(s[0], left, top, size);
                path.MoveTo((float)sx, (float)sy);
                first = false;
            }

            var (x1, y1) = Map(s[1], left, top, size);
            var (x2, y2) = Map(s[2], left, top, size);
            var (x3, y3) = Map(s[3], left, top, size);
            path.CubicTo((float)x1, (float)y1, (float)x2, (float)y2, (float)x3, (float)y3);
        }

        path.Close();
        return path.Detach();
    }

    private static SKPath RectPath(SKRectI box)
    {
        using var path = new SKPathBuilder();
        path.AddRect(new SKRect(box.Left, box.Top, box.Right, box.Bottom), SKPathDirection.Clockwise);
        return path.Detach();
    }

    /// <summary>Largest distance (in 120-grid units) between the Bézier outline and the true superellipse.</summary>
    internal static double SquircleMaxError()
    {
        double worst = 0;
        foreach (double[][] s in Quadrant)
        {
            for (int i = 0; i <= 200; i++)
            {
                double t = i / 200.0, m = 1 - t;
                double x = m * m * m * s[0][0] + 3 * m * m * t * s[1][0] + 3 * m * t * t * s[2][0] + t * t * t * s[3][0];
                double y = m * m * m * s[0][1] + 3 * m * m * t * s[1][1] + 3 * m * t * t * s[2][1] + t * t * t * s[3][1];
                double r = Math.Pow(Math.Pow(Math.Abs(x), SquircleExponent) + Math.Pow(Math.Abs(y), SquircleExponent), 1.0 / SquircleExponent);
                worst = Math.Max(worst, Math.Abs(r - 1.0) * Grid / 2.0);
            }
        }

        return worst;
    }

    // ---- SVG masters --------------------------------------------------------------------------------------------

    internal static string SquirclePathData(double left, double top, double size)
    {
        var d = new StringBuilder();
        bool first = true;
        foreach (double[][] s in Outline())
        {
            if (first)
            {
                var (sx, sy) = Map(s[0], left, top, size);
                d.Append('M').Append(F(sx)).Append(',').Append(F(sy));
                first = false;
            }

            var (x1, y1) = Map(s[1], left, top, size);
            var (x2, y2) = Map(s[2], left, top, size);
            var (x3, y3) = Map(s[3], left, top, size);
            d.Append('C').Append(F(x1)).Append(',').Append(F(y1))
             .Append(' ').Append(F(x2)).Append(',').Append(F(y2))
             .Append(' ').Append(F(x3)).Append(',').Append(F(y3));
        }

        return d.Append('Z').ToString();
    }

    internal static string IconSvg()
    {
        string d = SquirclePathData(0, 0, Grid);
        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="120" height="120" viewBox="0 0 120 120">
              <title>Moku</title>
              <!-- Generated by tests/Moku.Tests/BrandAssetsGenerator.cs: superellipse n = 5 on a 120 x 120 grid, capsule and pixel. -->
              <defs>
                <linearGradient id="np-bg" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="0" y2="{F(Grid)}">
                  <stop offset="0" stop-color="{Hex(BackgroundTop)}"/>
                  <stop offset="1" stop-color="{Hex(BackgroundBottom)}"/>
                </linearGradient>
                <linearGradient id="np-sheen" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="0" y2="{F(Grid / 2f)}">
                  <stop offset="0" stop-color="#FFFFFF" stop-opacity="{F(SheenOpacity)}"/>
                  <stop offset="1" stop-color="#FFFFFF" stop-opacity="0"/>
                </linearGradient>
              </defs>
              <path fill="url(#np-bg)" d="{d}"/>
              <path fill="url(#np-sheen)" d="{d}"/>
              <rect x="{F(CapsuleRect.Left)}" y="{F(CapsuleRect.Top)}" width="{F(CapsuleRect.Width)}" height="{F(CapsuleRect.Height)}" rx="{F(CapsuleRect.Height / 2f)}" fill="{Hex(CapsuleColor)}"/>
              <rect x="{F(PixelRect.Left)}" y="{F(PixelRect.Top)}" width="{F(PixelRect.Width)}" height="{F(PixelRect.Height)}" rx="{F(PixelCornerRadius)}" fill="{Hex(PixelColor)}"/>
            </svg>

            """;
    }

    internal static string MarkSvg()
    {
        float w = PixelRect.Right - CapsuleRect.Left, h = CapsuleRect.Height;
        float px = PixelRect.Left - CapsuleRect.Left;
        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="{F(w)}" height="{F(h)}" viewBox="0 0 {F(w)} {F(h)}">
              <title>Moku</title>
              <!-- Generated by tests/Moku.Tests/BrandAssetsGenerator.cs. The capsule takes the text colour; on the 120 grid this mark sits at x={F(CapsuleRect.Left)}, y={F(CapsuleRect.Top)}. -->
              <rect x="0" y="0" width="{F(CapsuleRect.Width)}" height="{F(h)}" rx="{F(h / 2f)}" fill="currentColor"/>
              <rect x="{F(px)}" y="0" width="{F(PixelRect.Width)}" height="{F(PixelRect.Height)}" rx="{F(PixelCornerRadius)}" fill="{Hex(PixelColor)}"/>
            </svg>

            """;
    }

    // ---- ICO / PNG encoding -------------------------------------------------------------------------------------

    internal static SKImage RenderIcoEntry(int size)
    {
        int inset = Array.Find(IcoEntries, e => e.Size == size).Inset;
        return RenderTile(size, size, SKRectI.Create(inset, inset, size - 2 * inset, size - 2 * inset));
    }

    /// <summary>32-bit icon: BMP (DIB) entries up to 128 px, a PNG entry at 256 px, like the icon it replaces.</summary>
    internal static byte[] BuildIco()
    {
        var images = new List<byte[]>();
        foreach (var (size, _) in IcoEntries)
        {
            using SKImage image = RenderIcoEntry(size);
            images.Add(size >= 256 ? EncodePng(image) : EncodeDib(image));
        }

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0); // reserved
        writer.Write((ushort)1); // icon
        writer.Write((ushort)IcoEntries.Length);
        int offset = 6 + 16 * IcoEntries.Length;
        for (int i = 0; i < IcoEntries.Length; i++)
        {
            int size = IcoEntries[i].Size;
            writer.Write((byte)(size >= 256 ? 0 : size));
            writer.Write((byte)(size >= 256 ? 0 : size));
            writer.Write((byte)0); // palette
            writer.Write((byte)0); // reserved
            writer.Write((ushort)1); // planes
            writer.Write((ushort)32); // bits per pixel
            writer.Write(images[i].Length);
            writer.Write(offset);
            offset += images[i].Length;
        }

        foreach (byte[] image in images)
        {
            writer.Write(image);
        }

        writer.Flush();
        return stream.ToArray();
    }

    /// <summary>BITMAPINFOHEADER + bottom-up straight-alpha BGRA + the 1-bit AND mask (set where fully transparent).</summary>
    private static byte[] EncodeDib(SKImage image)
    {
        int w = image.Width, h = image.Height;
        var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        using var bitmap = new SKBitmap(info);
        Assert.True(image.ReadPixels(info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0), "ReadPixels failed");
        byte[] pixels = bitmap.Bytes;
        int rowBytes = bitmap.RowBytes;
        int maskStride = (w + 31) / 32 * 4;

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(40); // biSize
        writer.Write(w);
        writer.Write(h * 2); // colour rows + mask rows
        writer.Write((ushort)1); // planes
        writer.Write((ushort)32); // bits per pixel
        writer.Write(0); // BI_RGB
        writer.Write(w * h * 4 + maskStride * h);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        for (int y = h - 1; y >= 0; y--)
        {
            writer.Write(pixels, y * rowBytes, w * 4);
        }

        for (int y = h - 1; y >= 0; y--)
        {
            var row = new byte[maskStride];
            for (int x = 0; x < w; x++)
            {
                if (pixels[y * rowBytes + x * 4 + 3] == 0)
                {
                    row[x >> 3] |= (byte)(0x80 >> (x & 7));
                }
            }

            writer.Write(row);
        }

        writer.Flush();
        return stream.ToArray();
    }

    private static byte[] EncodePng(SKImage image)
    {
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static void WritePng(string path, SKImage image)
    {
        using (image)
        {
            File.WriteAllBytes(path, EncodePng(image));
        }
    }

    // ---- Previews (optional) -----------------------------------------------------------------------------------

    private static void WritePreviews(string dir, string root)
    {
        Directory.CreateDirectory(dir);
        var dark = new SKColor(0x1C, 0x1C, 0x1C); // Windows dark taskbar
        var light = new SKColor(0xF3, 0xF3, 0xF3);

        // 1. The optical sizes, 12x with nearest-neighbour sampling, on dark and light.
        int[] small = { 16, 20, 24, 32 };
        const int zoom = 12, pad = 24;
        int sheetW = pad;
        foreach (int s in small) sheetW += s * zoom + pad;
        int bandH = 32 * zoom + 2 * pad;
        using (var surface = SKSurface.Create(new SKImageInfo(sheetW, bandH * 2)))
        {
            SKCanvas canvas = surface.Canvas;
            for (int band = 0; band < 2; band++)
            {
                canvas.DrawRect(SKRect.Create(0, band * bandH, sheetW, bandH), new SKPaint { Color = band == 0 ? dark : light });
                int x = pad;
                foreach (int s in small)
                {
                    using SKImage icon = RenderIcoEntry(s);
                    float y = band * bandH + pad + (32 - s) * zoom / 2f;
                    canvas.DrawImage(icon, SKRect.Create(x, y, s * zoom, s * zoom), new SKSamplingOptions(SKFilterMode.Nearest), null);
                    x += s * zoom + pad;
                }
            }

            Save(surface, Path.Combine(dir, "small-x12.png"));
        }

        // 2. Everything at its real size (ICO entries, then logo-128 scaled the way the app draws it), then 4x for viewing.
        using SKImage logo = SKImage.FromEncodedData(Path.Combine(root, "src", "Moku", "Moku.Assets.logo-128.png"));
        int[] logoSizes = { 20, 26, 36, 40 };
        int stripW = 8;
        foreach (var (s, _) in IcoEntries) stripW += Math.Min(s, 128) + 8;
        foreach (int s in logoSizes) stripW += s + 8;
        int stripH = 128 + 16;
        using (var strip = SKSurface.Create(new SKImageInfo(stripW, stripH * 2)))
        {
            SKCanvas canvas = strip.Canvas;
            for (int band = 0; band < 2; band++)
            {
                canvas.DrawRect(SKRect.Create(0, band * stripH, stripW, stripH), new SKPaint { Color = band == 0 ? dark : light });
                int x = 8;
                foreach (var (s, _) in IcoEntries)
                {
                    if (s > 128) continue;
                    using SKImage icon = RenderIcoEntry(s);
                    canvas.DrawImage(icon, x, band * stripH + 8 + (128 - s) / 2, new SKSamplingOptions(SKFilterMode.Nearest), null);
                    x += s + 8;
                }

                foreach (int s in logoSizes)
                {
                    canvas.DrawImage(logo, SKRect.Create(x, band * stripH + 8 + (128 - s) / 2, s, s), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), null);
                    x += s + 8;
                }
            }

            using SKImage stripImage = strip.Snapshot();
            using var big = SKSurface.Create(new SKImageInfo(stripW * 2, stripH * 4));
            big.Canvas.DrawImage(stripImage, SKRect.Create(0, 0, stripW * 2, stripH * 4), new SKSamplingOptions(SKFilterMode.Nearest), null);
            Save(big, Path.Combine(dir, "actual-size-x2.png"));
        }

        // 3. The tiles side by side at 1:1 on mid grey.
        string[] tiles =
        {
            Path.Combine(root, "assets", "Square44x44Logo.png"),
            Path.Combine(root, "assets", "StoreLogo.png"),
            Path.Combine(root, "assets", "Square150x150Logo.png"),
            Path.Combine(root, "assets", "Wide310x150Logo.png"),
            Path.Combine(root, "src", "Moku.Core", "Moku.Core.Deck.icon.png"),
            Path.Combine(root, "src", "Moku", "Moku.Assets.logo-128.png"),
        };
        using (var surface = SKSurface.Create(new SKImageInfo(44 + 50 + 150 + 310 + 180 + 128 + 8 * 7, 196)))
        {
            surface.Canvas.Clear(new SKColor(0x80, 0x80, 0x80));
            int x = 8;
            foreach (string tile in tiles)
            {
                using SKImage image = SKImage.FromEncodedData(tile);
                surface.Canvas.DrawImage(image, x, 8, new SKSamplingOptions(SKFilterMode.Nearest), null);
                x += image.Width + 8;
            }

            Save(surface, Path.Combine(dir, "tiles.png"));
        }

        File.Copy(Path.Combine(root, "assets", "brand", "moku-icon.svg"), Path.Combine(dir, "moku-icon.svg"), true);
        File.Copy(Path.Combine(root, "assets", "brand", "moku-mark.svg"), Path.Combine(dir, "moku-mark.svg"), true);
    }

    private static void Save(SKSurface surface, string path)
    {
        using SKImage image = surface.Snapshot();
        File.WriteAllBytes(path, EncodePng(image));
    }

    // ---- Helpers --------------------------------------------------------------------------------------------------

    private static string FindRepoRoot()
    {
        foreach (string start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
        {
            for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "Moku.sln")))
                {
                    return dir.FullName;
                }
            }
        }

        throw new InvalidOperationException("Moku.sln not found above " + AppContext.BaseDirectory);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static int Snap(float value) => (int)MathF.Floor(value + 0.5f);

    private static string F(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);

    private static string Hex(SKColor c) => $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}";
}
