using System;
using System.Runtime.CompilerServices;

namespace SkiaSharp;

internal static class SkiaRoundRectExtensions
{
	[ThreadStatic]
	private static SKRoundRect? _scratch;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static SKRoundRect Scratch(SKRect rect, float radius)
	{
		SKRoundRect rrect = _scratch ?? (_scratch = new SKRoundRect());
		rrect.SetRect(rect, radius, radius);
		return rrect;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void DrawRoundRect(this SKCanvas canvas, SKRect rect, float radius, SKPaint paint)
	{
		canvas.DrawRoundRect(rect, radius, radius, paint);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void ClipRoundRect(this SKCanvas canvas, SKRect rect, float radius, SKClipOperation operation = SKClipOperation.Intersect, bool antialias = false)
	{
		canvas.ClipRoundRect(Scratch(rect, radius), operation, antialias);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void AddRoundRect(this SKPath path, SKRect rect, float radius)
	{
		path.AddRoundRect(rect, radius, radius);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void AddRoundRect(this SKPathBuilder builder, SKRect rect, float radius)
	{
		builder.AddRoundRect(Scratch(rect, radius));
	}
}
