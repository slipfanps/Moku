using System;
using System.Collections.Generic;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace Moku.Scene;

internal sealed class FallbackText : IDisposable
{
	private readonly Dictionary<(int Codepoint, string Family, int Weight), SKTypeface?> _faces = new Dictionary<(int, string, int), SKTypeface>();

	private readonly Dictionary<(SKTypeface Face, float Size), SKFont> _fonts = new Dictionary<(SKTypeface, float), SKFont>();

	private readonly Dictionary<SKTypeface, SKShaper> _shapers = new Dictionary<SKTypeface, SKShaper>();

	private readonly Dictionary<(string Text, SKTypeface Face, float Size), (SKTextBlob? Blob, float Width)> _shapes = new Dictionary<(string, SKTypeface, float), (SKTextBlob, float)>();

	private const int MaxShapes = 256;

	public float Measure(string text, SKFont font)
	{
		if (!string.IsNullOrEmpty(text))
		{
			return Shape(text, font).Width;
		}
		return 0f;
	}

	public void Draw(SKCanvas canvas, string text, float x, float y, SKTextAlign align, SKFont font, SKPaint paint)
	{
		if (!string.IsNullOrEmpty(text))
		{
			var (sKTextBlob, num) = Shape(text, font);
			if (sKTextBlob != null)
			{
				canvas.DrawText(sKTextBlob, align switch
				{
					SKTextAlign.Center => x - num / 2f, 
					SKTextAlign.Right => x - num, 
					_ => x, 
				}, y, paint);
			}
		}
	}

	private (SKTextBlob? Blob, float Width) Shape(string text, SKFont font)
	{
		(string, SKTypeface, float) key = (text, font.Typeface, font.Size);
		if (_shapes.TryGetValue(key, out (SKTextBlob, float) value))
		{
			return value;
		}
		if (_faces.Count > 2000)
		{
			ForgetFallbacks();
		}
		if (_shapes.Count >= 256)
		{
			ForgetShapes();
		}
		(SKTextBlob, float) tuple = Build(text, font);
		_shapes[key] = tuple;
		return tuple;
	}

	private (SKTextBlob? Blob, float Width) Build(string text, SKFont font)
	{
		return TextLayout.Build(text, font, FallbackFont, ShaperFor);
	}

	private SKFont? FallbackFont(int codepoint, SKFont font)
	{
		string familyName = font.Typeface.FamilyName;
		int fontWeight = font.Typeface.FontWeight;
		if (!_faces.TryGetValue((codepoint, familyName, fontWeight), out SKTypeface value))
		{
			SKTypeface sKTypeface = SKFontManager.Default.MatchCharacter(familyName, (SKFontStyleWeight)fontWeight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright, null, codepoint);
			if (sKTypeface != null && sKTypeface.ContainsGlyph(codepoint))
			{
				value = sKTypeface;
			}
			else
			{
				sKTypeface?.Dispose();
				value = null;
			}
			_faces[(codepoint, familyName, fontWeight)] = value;
		}
		if (value == null)
		{
			return null;
		}
		if (!_fonts.TryGetValue((value, font.Size), out SKFont value2))
		{
			value2 = new SKFont(value, font.Size)
			{
				Subpixel = true,
				Edging = SKFontEdging.Antialias
			};
			_fonts[(value, font.Size)] = value2;
		}
		return value2;
	}

	private SKShaper ShaperFor(SKTypeface typeface)
	{
		if (!_shapers.TryGetValue(typeface, out SKShaper value))
		{
			value = new SKShaper(typeface);
			_shapers[typeface] = value;
		}
		return value;
	}

	private void ForgetShapes()
	{
		foreach (var value in _shapes.Values)
		{
			value.Blob?.Dispose();
		}
		_shapes.Clear();
	}

	private void ForgetFallbacks()
	{
		ForgetShapes();
		foreach (SKShaper value in _shapers.Values)
		{
			value.Dispose();
		}
		_shapers.Clear();
		foreach (SKFont value2 in _fonts.Values)
		{
			value2.Dispose();
		}
		_fonts.Clear();
		HashSet<SKTypeface> seen = new HashSet<SKTypeface>(ReferenceEqualityComparer.Instance);
		foreach (SKTypeface? face in _faces.Values)
		{
			if (face != null && seen.Add(face))
			{
				face.Dispose();
			}
		}
		_faces.Clear();
	}

	public void Dispose()
	{
		ForgetFallbacks();
	}
}
