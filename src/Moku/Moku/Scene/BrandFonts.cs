using System;
using System.Collections.Generic;
using System.IO;
using Moku.Localization;
using SkiaSharp;

namespace Moku.Scene;

internal static class BrandFonts
{
	private static readonly Dictionary<string, SKTypeface?> Faces = new Dictionary<string, SKTypeface>();

	private static readonly object Gate = new object();

	public static string Folder => Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts");

	public static SKTypeface? Geist(SKFontStyleWeight weight)
	{
		string file = ((weight >= SKFontStyleWeight.SemiBold) ? ((weight < SKFontStyleWeight.Bold) ? "Geist-SemiBold.ttf" : "Geist-Bold.ttf") : ((weight < SKFontStyleWeight.Medium) ? "Geist-Regular.ttf" : "Geist-Medium.ttf"));
		return Load(file);
	}

	public static SKTypeface? ForUi(SKFontStyleWeight weight)
	{
		SKTypeface sKTypeface = Geist(weight);
		if (sKTypeface == null || (Loc.SampleCodepoint != 65 && !sKTypeface.ContainsGlyph(Loc.SampleCodepoint)))
		{
			return null;
		}
		return sKTypeface;
	}

	// Inter 4.1, the face Settings uses: the island and its drawers draw every word in it.
	public static SKTypeface? Inter(SKFontStyleWeight weight)
	{
		string file = ((weight >= SKFontStyleWeight.SemiBold) ? ((weight < SKFontStyleWeight.Bold) ? "Inter-SemiBold.ttf" : "Inter-Bold.ttf") : ((weight < SKFontStyleWeight.Medium) ? "Inter-Regular.ttf" : "Inter-Medium.ttf"));
		return Load(file);
	}

	// Inter when it can write the interface language (Latin, Cyrillic, Greek, Vietnamese); null for scripts it lacks.
	public static SKTypeface? InterForUi(SKFontStyleWeight weight)
	{
		SKTypeface? face = Inter(weight);
		if (face == null || (Loc.SampleCodepoint != 65 && !face.ContainsGlyph(Loc.SampleCodepoint)))
		{
			return null;
		}
		return face;
	}

	public static SKTypeface? GeistMono(SKFontStyleWeight weight)
	{
		return Load((weight >= SKFontStyleWeight.Medium) ? "GeistMono-Medium.ttf" : "GeistMono-Regular.ttf");
	}

	public static SKTypeface? GeistPixel()
	{
		return Load("GeistPixel-Square.ttf");
	}

	public static SKTypeface? Quicksand()
	{
		return Load("Quicksand-Bold.otf");
	}

	private static SKTypeface? Load(string file)
	{
		lock (Gate)
		{
			if (Faces.TryGetValue(file, out SKTypeface value))
			{
				return value;
			}
			string path = Path.Combine(Folder, file);
			try
			{
				value = (File.Exists(path) ? SKTypeface.FromFile(path) : null);
			}
			catch (Exception ex)
			{
				Log.Write("Font " + file + ": " + ex.Message);
				value = null;
			}
			if (value == null)
			{
				Log.Write("Font " + file + " is missing; the system font stands in.");
			}
			Faces[file] = value;
			return value;
		}
	}
}
