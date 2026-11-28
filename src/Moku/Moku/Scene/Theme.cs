using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.Win32;
using Moku.Core.Accessibility;
using Moku.Rendering;
using SkiaSharp;

namespace Moku.Scene;

public sealed record Theme(string Name, SKColor Pill, bool Glass, SKColor Accent, SKColor? Edge = null)
{
	public AccentPalette Palette { get; } = AccentPalette.For(ToRgb(Accent), ToRgb(Pill));

	public SKColor OnAccent => ToSk(Palette.Text);

	public bool Acrylic => Name == "acrylic";

	public const string DefaultName = "black";

	public const string DefaultAccent = "white";

	// Each soft theme has one clear name and its own hue; Rosé was retired as a near twin of Sakura
	// (saved "rose" settings now resolve to Sakura). Keys stay as they were, so saved choices still work.
	public static readonly IReadOnlyList<(string Key, string Label)> SoftSurfaces = new global::_003C_003Ez__ReadOnlyArray<(string, string)>(new(string, string)[4]
	{
		("lavender", "Lavender"),
		("peach", "Peach"),
		("sakura", "Sakura"),
		("candyglass", "Pink glass")
	});

	public static readonly IReadOnlyList<(string Key, string Label)> Surfaces;

	public static readonly IReadOnlyList<(string Key, string Label)> Accents;

	public static Rgb ToRgb(SKColor c)
	{
		return new Rgb(c.Red, c.Green, c.Blue);
	}

	public static SKColor ToSk(Rgb c)
	{
		return new SKColor(c.R, c.G, c.B);
	}

	public static string? MatchingAccent(string surface)
	{
		switch (surface)
		{
		case "rose":
		case "candyglass":
			return "blush";
		case "lavender":
			return "lilac";
		case "peach":
			return "peach";
		case "sakura":
			return "sakura";
		default:
			return null;
		}
	}

	public static bool IsLiquidGlass(string surface)
	{
		if (surface == "glass" || surface == "candyglass")
		{
			return true;
		}
		return false;
	}

	public static Theme Resolve(string surface, string accent)
	{
		if (surface == "rose")
		{
			surface = "sakura";
		}
		if (surface == "acrylic" && !AcrylicBackdrop.IsSupported)
		{
			surface = "black";
		}
		(SKColor pill, bool glass, SKColor? edge) = surface switch
		{
			"graphite" => (new SKColor(28, 28, 30), false, (SKColor?)null), 
			"pureblack" => (SKColors.Black, false, (SKColor?)null), 
			"glass" => (new SKColor(20, 20, 22, 210), true, (SKColor?)null), 
			"acrylic" => (new SKColor(18, 18, 20, 158), true, (SKColor?)null), 
			"rose" => (new SKColor(58, 23, 43), false, (SKColor?)new SKColor(232, 180, 160)), 
			"lavender" => (new SKColor(39, 29, 64), false, (SKColor?)new SKColor(195, 166, byte.MaxValue)), 
			"peach" => (new SKColor(58, 34, 28), false, (SKColor?)new SKColor(byte.MaxValue, 200, 168)), 
			"sakura" => (new SKColor(44, 21, 34), false, (SKColor?)new SKColor(byte.MaxValue, 196, 210)), 
			"candyglass" => (new SKColor(58, 22, 44, 200), true, (SKColor?)new SKColor(byte.MaxValue, 183, 213)), 
			_ => (new SKColor(11, 11, 12), false, (SKColor?)null), 
		};
		return new Theme(surface, pill, glass, AccentColor(accent), edge);
	}

	public static SKColor AccentColor(string key)
	{
		return key switch
		{
			"system" => SystemAccent(), 
			"blue" => new SKColor(10, 132, byte.MaxValue), 
			"purple" => new SKColor(191, 90, 242), 
			"pink" => new SKColor(byte.MaxValue, 55, 95), 
			"orange" => new SKColor(byte.MaxValue, 159, 10), 
			"green" => new SKColor(48, 209, 88), 
			"teal" => new SKColor(100, 210, byte.MaxValue), 
			"blush" => new SKColor(byte.MaxValue, 143, 177), 
			"lilac" => new SKColor(195, 166, byte.MaxValue), 
			"peach" => new SKColor(byte.MaxValue, 179, 138), 
			"sakura" => new SKColor(byte.MaxValue, 183, 197), 
			_ => SKColors.White, 
		};
	}

	private static SKColor SystemAccent()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\DWM");
			if (registryKey?.GetValue("AccentColor") is int num)
			{
				return new SKColor((byte)(num & 0xFF), (byte)((num >> 8) & 0xFF), (byte)((num >> 16) & 0xFF));
			}
		}
		catch
		{
		}
		return SKColors.White;
	}

	[CompilerGenerated]
	private Theme(Theme original)
	{
		Name = original.Name;
		Pill = original.Pill;
		Glass = original.Glass;
		Accent = original.Accent;
		Edge = original.Edge;
		Palette = original.Palette;
	}

	static Theme()
	{
		List<(string, string)> list = new List<(string, string)>();
		list.Add(("black", "Black"));
		list.Add(("pureblack", "OLED"));
		list.Add(("graphite", "Graphite"));
		list.Add(("glass", "Glass"));
		list.AddRange((!AcrylicBackdrop.IsSupported) ? ((IEnumerable<(string, string)>)Array.Empty<(string, string)>()) : ((IEnumerable<(string, string)>)new(string, string)[1] { ("acrylic", "Acrylic") }));
		list.AddRange(SoftSurfaces);
		Surfaces = new global::_003C_003Ez__ReadOnlyList<(string, string)>(list);
		Accents = new global::_003C_003Ez__ReadOnlyArray<(string, string)>(new(string, string)[12]
		{
			("white", "White"),
			("system", "Windows accent"),
			("blue", "Blue"),
			("purple", "Purple"),
			("pink", "Pink"),
			("orange", "Orange"),
			("green", "Green"),
			("teal", "Teal"),
			("blush", "Blush"),
			("lilac", "Lilac"),
			("peach", "Peach"),
			("sakura", "Sakura pink")
		});
	}

	// Legible see-through surfaces (glass, acrylic, candy glass), as Apple's materials adapt to what is
	// behind them: over a dark desktop the tint keeps its transparency; over a bright one it darkens just
	// enough that 60% text stays at 4.5:1, 45% text and accents at 3:1 (WCAG 2.2). The minimum alphas
	// were computed over white (relative luminance 1) and mid grey (0.58). Opaque surfaces pass as they are.
	public static SKColor LegibleTint(SKColor pill, string surface, float backdropLuminance)
	{
		if (pill.Alpha == byte.MaxValue)
		{
			return pill;
		}
		float baseAlpha = (float)(int)pill.Alpha / 255f;
		float atMid = ((surface == "candyglass") ? 0.84f : 0.78f);
		float atWhite = ((surface == "candyglass") ? 0.88f : 0.83f);
		float l = Math.Clamp(backdropLuminance, 0f, 1f);
		float need = ((l <= 0.3f) ? baseAlpha : ((l <= 0.58f) ? (baseAlpha + (atMid - baseAlpha) * ((l - 0.3f) / 0.28f)) : (atMid + (atWhite - atMid) * ((l - 0.58f) / 0.42f))));
		return pill.WithAlpha((byte)Math.Round(Math.Max(baseAlpha, need) * 255f));
	}
}
