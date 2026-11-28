using System;
using Moku.Rendering;
using SkiaSharp;

namespace Moku.Scene;

internal static class LiquidGlass
{
	private const string Sksl = "uniform shader backdrop;\nuniform float4 rect;      // the island's rounded rectangle, device pixels\nuniform float radius;\nuniform float bend;       // how far the rim pulls the image, device pixels\nuniform float4 tint;      // the surface colour, alpha = how thick the tint is\nuniform float scale;      // device pixels per DIP\nuniform float flare;      // a notch: the radius of the curves joining it to the screen's edge, device pixels; 0 otherwise\nuniform float edge;       // a notch: the screen's edge it hangs from, device pixels (a y for the top, an x for a side)\nuniform float side;       // which edge: 0 the top, 1 the left side, 2 the right side, 3 the bottom (the taskbar)\nuniform float2 light;     // where the light comes from: the top-left, turned with the edge the glass hangs from\nuniform float rimk;       // how strongly the rim catches it: less on a thin strip, which is nearly all rim\n\nfloat box(float2 p) {\n    float2 c = (rect.xy + rect.zw) * 0.5;\n    float2 q = abs(p - c) - (rect.zw - rect.xy) * 0.5 + radius;\n    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;\n}\n\n// The shape the glass is: the rounded rectangle, or for a notch the rectangle joined to the\n// screen's edge by curves of the notch's own radius (a round union with the space beyond\n// the edge), so the glass bends and catches the light along those curves too.\nfloat sdf(float2 p) {\n    float a = box(p);\n    if (flare <= 0.0) return a;\n    float b = side < 0.5 ? p.y - edge : (side < 1.5 ? p.x - edge : (side < 2.5 ? edge - p.x : edge - p.y));   // how far inside the screen\n    float2 u = max(float2(flare - a, flare - b), 0.0);\n    return max(flare, min(a, b)) - length(u);\n}\n\nhalf4 main(float2 p) {\n    float d = sdf(p);                                   // < 0 inside\n    float e = 1.0;\n    float2 g = float2(sdf(p + float2(e, 0)) - sdf(p - float2(e, 0)), sdf(p + float2(0, e)) - sdf(p - float2(0, e)));\n    g = length(g) > 0.0001 ? normalize(g) : float2(0, -1);   // outward normal\n\n    // A thick pane: flat in the middle, curving over the last stretch to the rim.\n    float band = bend * 2.4;\n    float t = clamp(1.0 + d / band, 0.0, 1.0);          // 0 inside the flat part, 1 at the rim\n    float curve = t * t * t;\n    float2 shift = -g * bend * curve;                   // sample toward the centre: the rim magnifies\n\n    half4 col;\n    col.r = backdrop.eval(p + shift * 1.16).r;          // a little colour fringing at the rim\n    col.g = backdrop.eval(p + shift).g;\n    col.b = backdrop.eval(p + shift * 0.84).b;\n    col.a = 1.0;\n\n    // The tint, a shade thicker toward the rim where the glass is deepest.\n    half k = half(clamp(tint.a + 0.12 * curve, 0.0, 0.95));\n    col.rgb = mix(col.rgb, half3(tint.rgb), k);\n\n    // Light catching the rim, brightest where it faces the light.\n    float rim = smoothstep(-2.2 * scale, -0.2 * scale, d) * (1.0 - smoothstep(-0.2 * scale, 0.6 * scale, d));\n    float facing = 0.35 + 0.65 * clamp(dot(g, light), 0.0, 1.0);\n    col.rgb += half3(rim * facing * 0.38 * rimk);\n    // and a soft inner glow along the edge it hangs from\n    float fromEdge = side < 0.5 ? p.y - rect.y : (side < 1.5 ? p.x - rect.x : (side < 2.5 ? rect.z - p.x : rect.w - p.y));\n    float top = clamp(1.0 - fromEdge / (14.0 * scale), 0.0, 1.0);\n    col.rgb += half3(0.05 * top * top * rimk);\n    return col;\n}";

	private const string CardSksl = "uniform shader backdrop;\nuniform float4 rect;\nuniform float radius;\nuniform float bend;\nuniform float4 tint;\nuniform float scale;\n\nhalf4 main(float2 p) {\n    float2 v = p - (rect.xy + rect.zw) * 0.5;\n    float2 q = abs(v) - (rect.zw - rect.xy) * 0.5 + radius;\n    float2 m = max(q, 0.0);\n    float l = length(m);\n    float d = l + min(max(q.x, q.y), 0.0) - radius;\n    float2 s = float2(v.x < 0.0 ? -1.0 : 1.0, v.y < 0.0 ? -1.0 : 1.0);\n    float2 g = l > 0.0001 ? s * m / l : (q.x > q.y ? float2(s.x, 0.0) : float2(0.0, s.y));\n\n    float t = clamp(1.0 + d / (bend * 2.4), 0.0, 1.0);\n    float curve = t * t * t;\n    float2 shift = -g * bend * curve;\n\n    half4 col;\n    col.r = backdrop.eval(p + shift * 1.16).r;\n    col.g = backdrop.eval(p + shift).g;\n    col.b = backdrop.eval(p + shift * 0.84).b;\n    col.a = 1.0;\n\n    half k = half(clamp(tint.a + 0.12 * curve, 0.0, 0.95));\n    col.rgb = mix(col.rgb, half3(tint.rgb), k);\n\n    float rim = smoothstep(-2.2 * scale, -0.2 * scale, d) * (1.0 - smoothstep(-0.2 * scale, 0.6 * scale, d));\n    float facing = 0.35 + 0.65 * clamp(dot(g, float2(-0.55, -0.85)), 0.0, 1.0);\n    col.rgb += half3(rim * facing * 0.38);\n    float top = clamp(1.0 - (p.y - rect.y) / (14.0 * scale), 0.0, 1.0);\n    col.rgb += half3(0.05 * top * top);\n    return col;\n}";

	private static SKRuntimeEffect? _effect;

	private static bool _failed;

	private static SKRuntimeEffect? _cardEffect;

	private static bool _cardFailed;

	[ThreadStatic]
	private static float[]? _rect;

	[ThreadStatic]
	private static float[]? _tint;

	[ThreadStatic]
	private static float[]? _light;

	[ThreadStatic]
	private static SKPaint? _aaShaderPaint;

	[ThreadStatic]
	private static SKPaint? _rectShaderPaint;

	[ThreadStatic]
	private static SKPaint? _rectColorPaint;

	private static SKPaint AaShaderPaint => _aaShaderPaint ?? (_aaShaderPaint = new SKPaint
	{
		IsAntialias = true
	});

	private static SKPaint RectShaderPaint => _rectShaderPaint ?? (_rectShaderPaint = new SKPaint());

	private static SKPaint RectColorPaint => _rectColorPaint ?? (_rectColorPaint = new SKPaint());

	private static readonly object Gate = new object();

	private const float BendDip = 13f;

	private const float BandBends = 2.4f;

	private static SKRuntimeEffect? Effect()
	{
		lock (Gate)
		{
			return Compile(ref _effect, ref _failed, "uniform shader backdrop;\nuniform float4 rect;      // the island's rounded rectangle, device pixels\nuniform float radius;\nuniform float bend;       // how far the rim pulls the image, device pixels\nuniform float4 tint;      // the surface colour, alpha = how thick the tint is\nuniform float scale;      // device pixels per DIP\nuniform float flare;      // a notch: the radius of the curves joining it to the screen's edge, device pixels; 0 otherwise\nuniform float edge;       // a notch: the screen's edge it hangs from, device pixels (a y for the top, an x for a side)\nuniform float side;       // which edge: 0 the top, 1 the left side, 2 the right side, 3 the bottom (the taskbar)\nuniform float2 light;     // where the light comes from: the top-left, turned with the edge the glass hangs from\nuniform float rimk;       // how strongly the rim catches it: less on a thin strip, which is nearly all rim\n\nfloat box(float2 p) {\n    float2 c = (rect.xy + rect.zw) * 0.5;\n    float2 q = abs(p - c) - (rect.zw - rect.xy) * 0.5 + radius;\n    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;\n}\n\n// The shape the glass is: the rounded rectangle, or for a notch the rectangle joined to the\n// screen's edge by curves of the notch's own radius (a round union with the space beyond\n// the edge), so the glass bends and catches the light along those curves too.\nfloat sdf(float2 p) {\n    float a = box(p);\n    if (flare <= 0.0) return a;\n    float b = side < 0.5 ? p.y - edge : (side < 1.5 ? p.x - edge : (side < 2.5 ? edge - p.x : edge - p.y));   // how far inside the screen\n    float2 u = max(float2(flare - a, flare - b), 0.0);\n    return max(flare, min(a, b)) - length(u);\n}\n\nhalf4 main(float2 p) {\n    float d = sdf(p);                                   // < 0 inside\n    float e = 1.0;\n    float2 g = float2(sdf(p + float2(e, 0)) - sdf(p - float2(e, 0)), sdf(p + float2(0, e)) - sdf(p - float2(0, e)));\n    g = length(g) > 0.0001 ? normalize(g) : float2(0, -1);   // outward normal\n\n    // A thick pane: flat in the middle, curving over the last stretch to the rim.\n    float band = bend * 2.4;\n    float t = clamp(1.0 + d / band, 0.0, 1.0);          // 0 inside the flat part, 1 at the rim\n    float curve = t * t * t;\n    float2 shift = -g * bend * curve;                   // sample toward the centre: the rim magnifies\n\n    half4 col;\n    col.r = backdrop.eval(p + shift * 1.16).r;          // a little colour fringing at the rim\n    col.g = backdrop.eval(p + shift).g;\n    col.b = backdrop.eval(p + shift * 0.84).b;\n    col.a = 1.0;\n\n    // The tint, a shade thicker toward the rim where the glass is deepest.\n    half k = half(clamp(tint.a + 0.12 * curve, 0.0, 0.95));\n    col.rgb = mix(col.rgb, half3(tint.rgb), k);\n\n    // Light catching the rim, brightest where it faces the light.\n    float rim = smoothstep(-2.2 * scale, -0.2 * scale, d) * (1.0 - smoothstep(-0.2 * scale, 0.6 * scale, d));\n    float facing = 0.35 + 0.65 * clamp(dot(g, light), 0.0, 1.0);\n    col.rgb += half3(rim * facing * 0.38 * rimk);\n    // and a soft inner glow along the edge it hangs from\n    float fromEdge = side < 0.5 ? p.y - rect.y : (side < 1.5 ? p.x - rect.x : (side < 2.5 ? rect.z - p.x : rect.w - p.y));\n    float top = clamp(1.0 - fromEdge / (14.0 * scale), 0.0, 1.0);\n    col.rgb += half3(0.05 * top * top * rimk);\n    return col;\n}");
		}
	}

	private static SKRuntimeEffect? CardEffect()
	{
		lock (Gate)
		{
			return Compile(ref _cardEffect, ref _cardFailed, "uniform shader backdrop;\nuniform float4 rect;\nuniform float radius;\nuniform float bend;\nuniform float4 tint;\nuniform float scale;\n\nhalf4 main(float2 p) {\n    float2 v = p - (rect.xy + rect.zw) * 0.5;\n    float2 q = abs(v) - (rect.zw - rect.xy) * 0.5 + radius;\n    float2 m = max(q, 0.0);\n    float l = length(m);\n    float d = l + min(max(q.x, q.y), 0.0) - radius;\n    float2 s = float2(v.x < 0.0 ? -1.0 : 1.0, v.y < 0.0 ? -1.0 : 1.0);\n    float2 g = l > 0.0001 ? s * m / l : (q.x > q.y ? float2(s.x, 0.0) : float2(0.0, s.y));\n\n    float t = clamp(1.0 + d / (bend * 2.4), 0.0, 1.0);\n    float curve = t * t * t;\n    float2 shift = -g * bend * curve;\n\n    half4 col;\n    col.r = backdrop.eval(p + shift * 1.16).r;\n    col.g = backdrop.eval(p + shift).g;\n    col.b = backdrop.eval(p + shift * 0.84).b;\n    col.a = 1.0;\n\n    half k = half(clamp(tint.a + 0.12 * curve, 0.0, 0.95));\n    col.rgb = mix(col.rgb, half3(tint.rgb), k);\n\n    float rim = smoothstep(-2.2 * scale, -0.2 * scale, d) * (1.0 - smoothstep(-0.2 * scale, 0.6 * scale, d));\n    float facing = 0.35 + 0.65 * clamp(dot(g, float2(-0.55, -0.85)), 0.0, 1.0);\n    col.rgb += half3(rim * facing * 0.38);\n    float top = clamp(1.0 - (p.y - rect.y) / (14.0 * scale), 0.0, 1.0);\n    col.rgb += half3(0.05 * top * top);\n    return col;\n}");
		}
	}

	private static SKRuntimeEffect? Compile(ref SKRuntimeEffect? effect, ref bool failed, string source)
	{
		if ((effect != null) | failed)
		{
			return effect;
		}
		effect = SKRuntimeEffect.CreateShader(source, out var errors);
		if (effect == null)
		{
			failed = true;
			Log.Write("Liquid glass shader: " + errors);
		}
		return effect;
	}

	// minTint: the least tint alpha that keeps the island's text legible over this backdrop
	// (Theme.LegibleTint); the glass never gets more see-through than that.
	public static SKShader? Shader(GlassBackdrop? backdrop, SKRect device, float radiusPx, float scale, SKColor surface, SKPointI canvasOnScreen, float flarePx = 0f, float edgePx = 0f, IslandSide side = IslandSide.Top, float rimStrength = 1f, float minTint = 0f)
	{
		if ((object)backdrop != null)
		{
			SKRuntimeEffect sKRuntimeEffect = Effect();
			if (sKRuntimeEffect != null)
			{
				float num = MathF.Max(TintAlpha(backdrop), Math.Clamp(minTint, 0f, 0.95f));
				using SKShader sKShader = Picture(backdrop, canvasOnScreen);
				SKRuntimeShaderBuilder sKRuntimeShaderBuilder = new SKRuntimeShaderBuilder(sKRuntimeEffect);
				using SKRuntimeEffectUniforms uniforms = sKRuntimeShaderBuilder.Uniforms;
				using SKRuntimeEffectChildren children = sKRuntimeShaderBuilder.Children;
				{
					children["backdrop"] = sKShader;
					float[] array = _rect ?? (_rect = new float[4]);
					ref float reference = ref array[0];
					ref float reference2 = ref array[1];
					ref float reference3 = ref array[2];
					ref float reference4 = ref array[3];
					float left = device.Left;
					float top = device.Top;
					float right = device.Right;
					float bottom = device.Bottom;
					reference = left;
					reference2 = top;
					reference3 = right;
					reference4 = bottom;
					uniforms["rect"] = array;
					uniforms["radius"] = MathF.Min(radiusPx, MathF.Min(device.Width, device.Height) / 2f);
					uniforms["bend"] = 13f * scale;
					float[] array2 = _tint ?? (_tint = new float[4]);
					reference3 = ref array2[0];
					reference2 = ref array2[1];
					reference = ref array2[2];
					ref float reference5 = ref array2[3];
					bottom = (float)(int)surface.Red / 255f;
					right = (float)(int)surface.Green / 255f;
					top = (float)(int)surface.Blue / 255f;
					left = num;
					reference3 = bottom;
					reference2 = right;
					reference = top;
					reference5 = left;
					uniforms["tint"] = array2;
					uniforms["scale"] = scale;
					uniforms["flare"] = flarePx;
					uniforms["edge"] = edgePx;
					uniforms["side"] = (float)side;
					float[] array3 = _light ?? (_light = new float[2]);
					reference = ref array3[0];
					reference2 = ref array3[1];
					(reference, reference2) = side switch
					{
						IslandSide.Left => (-0.85f, -0.55f), 
						IslandSide.Right => (0.85f, -0.55f), 
						_ => (-0.55f, -0.85f), 
					};
					uniforms["light"] = array3;
					uniforms["rimk"] = Math.Clamp(rimStrength, 0f, 1f);
					return sKRuntimeShaderBuilder.Build();
				}
			}
		}
		return null;
	}

	private static float TintAlpha(GlassBackdrop backdrop)
	{
		return (0.22f + 0.36f * Math.Clamp(backdrop.Luminance, 0f, 1f)) * GlassLook.Screen.Tint;
	}

	private static SKShader Picture(GlassBackdrop backdrop, SKPointI canvasOnScreen)
	{
		SKMatrix localMatrix = SKMatrix.CreateTranslation(backdrop.Origin.X - canvasOnScreen.X, backdrop.Origin.Y - canvasOnScreen.Y);
		float scale = backdrop.Scale;
		if (scale > 0f && scale != 1f)
		{
			localMatrix = localMatrix.PreConcat(SKMatrix.CreateScale(1f / backdrop.Scale, 1f / backdrop.Scale));
		}
		return backdrop.Image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Linear), localMatrix);
	}

	public static bool FillOnCpu(SKCanvas canvas, SKRect card, float radiusPx, float scale, GlassBackdrop? backdrop, SKColor surface, SKPointI canvasOnScreen)
	{
		if ((object)backdrop != null)
		{
			SKRuntimeEffect sKRuntimeEffect = CardEffect();
			if (sKRuntimeEffect != null)
			{
				float num = MathF.Max(31.2f * scale, radiusPx);
				SKRect rect = new SKRect(MathF.Ceiling(card.Left + num), MathF.Ceiling(card.Top + num), MathF.Floor(card.Right - num), MathF.Floor(card.Bottom - num));
				bool flag = rect.Width >= 1f && rect.Height >= 1f;
				using SKShader sKShader = Picture(backdrop, canvasOnScreen);
				SKRuntimeShaderBuilder sKRuntimeShaderBuilder = new SKRuntimeShaderBuilder(sKRuntimeEffect);
				using SKRuntimeEffectUniforms uniforms = sKRuntimeShaderBuilder.Uniforms;
				using SKRuntimeEffectChildren children = sKRuntimeShaderBuilder.Children;
				{
					children["backdrop"] = sKShader;
					float[] array = _rect ?? (_rect = new float[4]);
					ref float reference = ref array[0];
					ref float reference2 = ref array[1];
					ref float reference3 = ref array[2];
					ref float reference4 = ref array[3];
					float left = card.Left;
					float top = card.Top;
					float right = card.Right;
					float bottom = card.Bottom;
					reference = left;
					reference2 = top;
					reference3 = right;
					reference4 = bottom;
					uniforms["rect"] = array;
					uniforms["radius"] = MathF.Min(radiusPx, MathF.Min(card.Width, card.Height) / 2f);
					uniforms["bend"] = 13f * scale;
					float[] array2 = _tint ?? (_tint = new float[4]);
					reference3 = ref array2[0];
					reference2 = ref array2[1];
					reference = ref array2[2];
					ref float reference5 = ref array2[3];
					bottom = (float)(int)surface.Red / 255f;
					right = (float)(int)surface.Green / 255f;
					top = (float)(int)surface.Blue / 255f;
					left = TintAlpha(backdrop);
					reference3 = bottom;
					reference2 = right;
					reference = top;
					reference5 = left;
					uniforms["tint"] = array2;
					uniforms["scale"] = scale;
					using SKShader shader = sKRuntimeShaderBuilder.Build();
					canvas.Save();
					if (flag)
					{
						canvas.ClipRect(rect, SKClipOperation.Difference);
					}
					SKPaint paint = AaShaderPaint;
					paint.Shader = shader;
					try
					{
						canvas.DrawRoundRect(card, radiusPx, radiusPx, paint);
					}
					finally
					{
						paint.Shader = null;
					}
					canvas.Restore();
					if (!flag)
					{
						return true;
					}
					SKPaint paint2 = RectShaderPaint;
					paint2.Shader = sKShader;
					try
					{
						canvas.DrawRect(rect, paint2);
					}
					finally
					{
						paint2.Shader = null;
					}
					SKPaint paint3 = RectColorPaint;
					paint3.Color = surface.WithAlpha((byte)MathF.Round(Math.Clamp(TintAlpha(backdrop), 0f, 0.95f) * 255f));
					canvas.DrawRect(rect, paint3);
					return true;
				}
			}
		}
		return FillCard(canvas, card, radiusPx, scale, backdrop, surface, canvasOnScreen);
	}

	public static bool FillCard(SKCanvas canvas, SKRect card, float radiusPx, float scale, GlassBackdrop? backdrop, SKColor surface, SKPointI canvasOnScreen)
	{
		using SKShader sKShader = Shader(backdrop, card, radiusPx, scale, surface, canvasOnScreen);
		if (sKShader == null)
		{
			return false;
		}
		SKPaint paint = AaShaderPaint;
		paint.Shader = sKShader;
		try
		{
			canvas.DrawRoundRect(card, radiusPx, radiusPx, paint);
		}
		finally
		{
			paint.Shader = null;
		}
		return true;
	}
}
