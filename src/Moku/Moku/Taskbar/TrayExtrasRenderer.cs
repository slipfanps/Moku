using System;
using System.Collections.Generic;
using System.Globalization;
using Moku.Core.Motion;
using Moku.Core.Taskbar;
using Moku.Rendering;
using Moku.Scene;
using SkiaSharp;

namespace Moku.Taskbar;

// What the tray flyout shows: tray icons (as places in the scene's tray) and, where its button also held them, the row
// with the quick settings and the clock (the time left out where the bar already shows it, as Minimal's does).
public sealed record TrayFlyoutContent(TaskbarScene Scene, IReadOnlyList<int> Items, bool Status, bool StatusTime);

// The pointer over the flyout: what it is over and pressing, the icon being dragged out (as a place in Items) and
// where (in stage dip, the icon's middle), and the label to show over the hovered part.
public readonly record struct FlyoutPointer(FlyoutHit Hover, FlyoutHit Pressed, int Dragged, SKPoint DragAt, bool DragLands, string? Label)
{
	public static readonly FlyoutPointer None = new FlyoutPointer(FlyoutHit.None, FlyoutHit.None, -1, default(SKPoint), DragLands: false, null);
}

// Draws the tray flyout and the top-right status capsule with the island's surface (its tint, or Liquid Glass for the
// capsule, a 1 px hairline and a soft shadow), tray icons resting grey and coloured under the pointer, the quick settings
// glyphs and the clock with the date. Both are drawn in dip on a canvas the caller has not scaled.
public sealed class TrayExtrasRenderer : IDisposable
{
	private const float CapsuleIcon = 16f;

	private const float CapsuleGlyph = 16f;

	private const float CapsuleGlyphGap = 6f;

	private const float CapsuleInset = 9f;

	private const float FlyoutGlyph = 16f;

	private const float FlyoutGlyphGap = 8f;

	private const float FlyoutInset = 12f;

	private const float ClockInset = 10f;

	private const float DateGap = 6f;

	private static readonly SKColor Ink = SKColors.White.WithAlpha(242);

	private static readonly SKColor SoftInk = SKColors.White.WithAlpha(180);

	private readonly SKFont _timeFont = Font(SKFontStyleWeight.Medium, 13f);

	private readonly SKFont _dateFont = Font(SKFontStyleWeight.Normal, 11f);

	private readonly SKFont _capsuleFont = Font(SKFontStyleWeight.Medium, 12.5f);

	private readonly SKFont _labelFont = Font(SKFontStyleWeight.Medium, 12f);

	private readonly FallbackText _text = new FallbackText();

	private readonly SKPaint _fill = new SKPaint
	{
		IsAntialias = true
	};

	private readonly SKPaint _stroke = new SKPaint
	{
		IsAntialias = true,
		Style = SKPaintStyle.Stroke
	};

	private readonly SKPaint _shadow = new SKPaint
	{
		IsAntialias = true
	};

	private readonly SKPaint _iconPaint = new SKPaint
	{
		IsAntialias = false
	};

	// The tray icons rest partly desaturated, as on the bar; the one under the pointer gets its full colour back.
	private readonly SKColorFilter _restingTray = SKColorFilter.CreateColorMatrix(TrayLook.SaturationMatrix());

	private readonly SKPaint _trayPaint = new SKPaint
	{
		IsAntialias = false
	};

	private readonly SKPaint _layerPaint = new SKPaint();

	private readonly SKMaskFilter _softShadow = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 12f);

	private readonly SKMaskFilter _capsuleShadow = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 6f);

	private readonly SKMaskFilter _contactShadow = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 1.2f);

	private readonly SKMaskFilter _liftShadow = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 4.5f);

	private SKShader? _glassShader;

	private (nint Backdrop, SKPointI Origin, float BackdropScale, float BackdropLum, SKRect Rect, float Radius, SKColor Pill, SKPointI Stage) _glassKey;

	private long _clockMinute = long.MinValue;

	private string? _clockLanguage;

	private CultureInfo? _clockCulture;

	private string _time = "";

	private string _date = "";

	private string _weekday = "";

	public Theme Theme { get; set; } = Moku.Scene.Theme.Resolve("black", "white");

	public GlassBackdrop? GlassBackdrop { get; set; }

	/// <summary>Resource saver: 0 draws the glass, 1 a flat opaque fill of the tint; in between the fill fades over it.</summary>
	public float FlatGlass { get; set; }

	public SKPointI StageOnScreen { get; set; }

	public bool SolidUnderText
	{
		get
		{
			if (Theme.Pill.Alpha != byte.MaxValue)
			{
				if (Theme.Glass)
				{
					return (object?)GlassBackdrop != null || FlatGlass >= 0.999f;
				}
				return false;
			}
			return true;
		}
	}

	public TrayExtrasRenderer()
	{
		_trayPaint.ColorFilter = _restingTray;
	}

	// ---- Measuring ----

	public float FlyoutQuickWidth(QuickStatus quick)
	{
		return TaskbarRenderer.QuickWidth(quick, FlyoutGlyph, FlyoutGlyphGap, FlyoutInset);
	}

	public float FlyoutClockWidth(DateTime now, bool withTime)
	{
		EnsureClock(now);
		float w = withTime ? _text.Measure(_date, _dateFont) : _text.Measure(_weekday, _timeFont);
		if (withTime)
		{
			w = MathF.Max(w, _text.Measure(_time, _timeFont));
		}
		return MathF.Ceiling(w + 2f * ClockInset);
	}

	public float CapsuleQuickWidth(QuickStatus quick)
	{
		return TaskbarRenderer.QuickWidth(quick, CapsuleGlyph, CapsuleGlyphGap, CapsuleInset);
	}

	// The capsule's clock: the short date, then the time, on one line, as macOS' menu bar has them.
	public float CapsuleClockWidth(DateTime now)
	{
		EnsureClock(now);
		return MathF.Ceiling(_text.Measure(_date, _capsuleFont) + DateGap + _text.Measure(_time, _capsuleFont) + 2f * ClockInset);
	}

	public TrayFlyoutLayout FlyoutLayout(TrayFlyoutContent content)
	{
		if (!content.Status)
		{
			return TrayFlyoutLayout.Build(content.Items.Count, status: false);
		}
		return TrayFlyoutLayout.Build(content.Items.Count, status: true, FlyoutQuickWidth(content.Scene.Quick), FlyoutClockWidth(content.Scene.Now, content.StatusTime));
	}

	public TaskbarArrangement CapsuleLayout(TaskbarScene scene)
	{
		var (shown, behind) = TaskbarRenderer.TraySplit(scene);
		return StatusCapsuleLayout.Arrange(shown, behind.Count > 0, CapsuleQuickWidth(scene.Quick), CapsuleClockWidth(scene.Now));
	}

	private void EnsureClock(DateTime now)
	{
		long minute = now.Ticks / TimeSpan.TicksPerMinute;
		CultureInfo culture = CultureInfo.CurrentCulture;
		string language = Moku.Localization.Loc.Current.Code;
		if (minute != _clockMinute || language != _clockLanguage || !object.ReferenceEquals(culture, _clockCulture))
		{
			_clockMinute = minute;
			_clockLanguage = language;
			_clockCulture = culture;
			_time = now.ToString("t", culture);
			_date = TaskbarRenderer.ShortDate(now);
			_weekday = TaskbarRenderer.WeekdayDate(now);
		}
	}

	// ---- The flyout ----

	// The panel (stage dip) grows from origin as it opens: progress 0 is closed, 1 open.
	public void DrawFlyout(SKCanvas canvas, float scale, SKSize stage, SKRect panel, TrayFlyoutLayout layout, TrayFlyoutContent content, FlyoutPointer pointer, float progress, SKPoint origin, bool reduceMotion, FlyoutSide side)
	{
		canvas.Clear(SKColors.Transparent);
		var (zoom, alpha) = FlyoutMotion.At(progress, reduceMotion);
		if (alpha <= 0.001f)
		{
			return;
		}
		canvas.Save();
		canvas.Scale(scale);
		int layer = -1;
		if (alpha < 0.999f)
		{
			_layerPaint.Color = SKColors.White.WithAlpha((byte)(255f * alpha));
			layer = canvas.SaveLayer(_layerPaint);
		}
		canvas.Save();
		if (zoom != 1f)
		{
			canvas.Scale(zoom, zoom, origin.X, origin.Y);
		}
		using (SKPath shape = new SKPath())
		{
			shape.AddRoundRect(panel, TrayFlyoutLayout.Radius, TrayFlyoutLayout.Radius);
			DrawShadow(canvas, shape, _softShadow, 90, 6f);
			_fill.Shader = null;
			_fill.Color = FlyoutFill();
			canvas.DrawPath(shape, _fill);
			DrawHairline(canvas, panel, TrayFlyoutLayout.Radius, scale);
		}
		TaskbarScene scene = content.Scene;
		for (int i = 0; i < layout.Cells.Count && i < content.Items.Count; i++)
		{
			int tray = content.Items[i];
			if (tray < 0 || tray >= scene.Tray.Count)
			{
				continue;
			}
			SKRect cell = Offset(layout.Cells[i], panel);
			bool hot = pointer.Hover.Part == FlyoutPart.Icon && pointer.Hover.Index == i && pointer.Dragged < 0;
			if (i == pointer.Dragged)
			{
				// The cell the icon was taken from keeps a faint outline until it lands.
				_fill.Color = SKColors.White.WithAlpha(14);
				canvas.DrawRoundRect(SKRect.Inflate(cell, -3f, -3f), 8f, 8f, _fill);
				continue;
			}
			if (hot)
			{
				bool pressed = pointer.Pressed.Part == FlyoutPart.Icon && pointer.Pressed.Index == i;
				_fill.Color = SKColors.White.WithAlpha((byte)(pressed ? 18 : 30));
				canvas.DrawRoundRect(SKRect.Inflate(cell, -2f, -2f), 8f, 8f, _fill);
			}
			DrawTrayGlyph(canvas, cell.MidX, cell.MidY, TrayFlyoutLayout.IconSize, scene.Tray[tray], hot, scale);
		}
		if (layout.HasStatus)
		{
			if (layout.HairlineY >= 0f)
			{
				float pixels = MathF.Max(1f, MathF.Round(scale));
				float y = Snap(panel.Top + layout.HairlineY, scale) + pixels / 2f / scale;
				_stroke.Color = SKColors.White.WithAlpha(34);
				_stroke.StrokeWidth = pixels / scale;
				canvas.DrawLine(panel.Left + TrayFlyoutLayout.Padding + 4f, y, panel.Right - TrayFlyoutLayout.Padding - 4f, y, _stroke);
			}
			SKRect quick = Offset(layout.Quick, panel);
			SKRect clock = Offset(layout.Clock, panel);
			StatusBox(canvas, quick, pointer, FlyoutPart.Quick);
			StatusBox(canvas, clock, pointer, FlyoutPart.Clock);
			TaskbarRenderer.DrawQuick(canvas, quick, scene.Quick, FlyoutGlyph, FlyoutGlyphGap, FlyoutInset);
			EnsureClock(scene.Now);
			if (content.StatusTime)
			{
				_fill.Color = Ink;
				_text.Draw(canvas, _time, clock.MidX, clock.MidY - 2f, SKTextAlign.Center, _timeFont, _fill);
				_fill.Color = SoftInk;
				_text.Draw(canvas, _date, clock.MidX, clock.MidY + 12f, SKTextAlign.Center, _dateFont, _fill);
			}
			else
			{
				_fill.Color = Ink;
				_text.Draw(canvas, _weekday, clock.MidX, clock.MidY + _timeFont.Size * 0.36f, SKTextAlign.Center, _timeFont, _fill);
			}
		}
		canvas.Restore();
		string? label = pointer.Label;
		if (label != null && label.Length > 0 && pointer.Dragged < 0 && progress >= 0.999f)
		{
			SKRect at = HoverRect(layout, panel, pointer.Hover);
			float y = (side == FlyoutSide.Above) ? (panel.Top - 8f - 28f) : (panel.Bottom + 8f);
			DrawLabel(canvas, label, at.MidX, y, stage.Width);
		}
		if (layer >= 0)
		{
			canvas.Restore();
		}
		if (pointer.Dragged >= 0 && pointer.Dragged < content.Items.Count)
		{
			int tray = content.Items[pointer.Dragged];
			if (tray >= 0 && tray < scene.Tray.Count)
			{
				DrawLifted(canvas, pointer.DragAt, 18f, scene.Tray[tray], pointer.DragLands, scale);
			}
		}
		canvas.Restore();
	}

	// The bar's own fill when it is not the look's tint (the floating Dock's dark glass), so the flyout matches its bar.
	public SKColor? Surface { get; set; }

	private SKColor FlyoutFill()
	{
		return FlyoutFillFor(Theme, Surface);
	}

	// The flyout floats over windows, so a translucent look is made dense enough to read, as macOS' menus are (well
	// above Theme.LegibleTint's floor over white).
	internal static SKColor FlyoutFillFor(Theme theme, SKColor? surface)
	{
		SKColor pill = surface ?? theme.Pill;
		byte alpha = Math.Max(Math.Max(pill.Alpha, (byte)238), TaskbarRenderer.LegibleFlat(theme).Alpha);
		if (theme.Glass && pill.Red > 200 && pill.Green > 200 && pill.Blue > 200)
		{
			return new SKColor(40, 40, 44, alpha);
		}
		return pill.WithAlpha(alpha);
	}

	private void StatusBox(SKCanvas canvas, SKRect r, FlyoutPointer pointer, FlyoutPart part)
	{
		if (pointer.Hover.Part != part || pointer.Dragged >= 0)
		{
			return;
		}
		bool pressed = pointer.Pressed.Part == part;
		_fill.Color = SKColors.White.WithAlpha((byte)(pressed ? 18 : 30));
		float h = MathF.Min(34f, r.Height - 4f);
		canvas.DrawRoundRect(new SKRect(r.Left, r.MidY - h / 2f, r.Right, r.MidY + h / 2f), 10f, 10f, _fill);
	}

	private static SKRect HoverRect(TrayFlyoutLayout layout, SKRect panel, FlyoutHit hit)
	{
		switch (hit.Part)
		{
		case FlyoutPart.Icon:
			if (hit.Index >= 0 && hit.Index < layout.Cells.Count)
			{
				return Offset(layout.Cells[hit.Index], panel);
			}
			break;
		case FlyoutPart.Quick:
			return Offset(layout.Quick, panel);
		case FlyoutPart.Clock:
			return Offset(layout.Clock, panel);
		}
		return panel;
	}

	// ---- The capsule ----

	// alpha below 1 while the capsule fades in or out with the island.
	public void DrawCapsule(SKCanvas canvas, float scale, SKSize stage, SKRect body, float radius, TaskbarArrangement layout, TaskbarScene scene, TaskbarPointer pointer, float alpha = 1f)
	{
		canvas.Clear(SKColors.Transparent);
		int restoreTo = canvas.Save();
		if (alpha < 0.999f)
		{
			_layerPaint.Color = SKColors.White.WithAlpha((byte)(255f * Math.Clamp(alpha, 0f, 1f)));
			canvas.SaveLayer(_layerPaint);
		}
		canvas.Scale(scale);
		using (SKPath shape = new SKPath())
		{
			shape.AddRoundRect(body, radius, radius);
			DrawShadow(canvas, shape, _capsuleShadow, 60, 2f);
			DrawCapsuleSurface(canvas, shape, body, radius);
			DrawHairline(canvas, body, radius, scale);
			canvas.Save();
			canvas.ClipPath(shape, SKClipOperation.Intersect, antialias: true);
			float left = body.Left;
			for (int i = 0; i < layout.Slots.Count; i++)
			{
				if (i == pointer.Dragged)
				{
					continue;
				}
				PlacedSlot placed = layout.Slots[i];
				IReadOnlyDictionary<int, float>? moved = pointer.Moved;
				float x = (moved != null && moved.TryGetValue(i, out float m)) ? m : placed.X;
				SKRect r = new SKRect(left + x, body.Top, left + x + placed.Slot.Width, body.Bottom);
				bool hot = i == pointer.Hover && pointer.Dragged < 0;
				bool on = placed.Slot.Kind == TaskbarSlotKind.TrayMore && scene.TrayExpanded;
				bool dropOn = i == pointer.DropOn;
				if ((hot || on || dropOn) && placed.Slot.Kind != TaskbarSlotKind.Gap)
				{
					byte a = (byte)(dropOn ? 44 : (on && !hot) ? 18 : (i == pointer.Pressed ? 18 : 30));
					float h = body.Height - 6f;
					float rr = MathF.Min(MathF.Max(0f, radius - 3f), h / 2f);
					_fill.Color = SKColors.White.WithAlpha(a);
					canvas.DrawRoundRect(new SKRect(r.Left, r.MidY - h / 2f, r.Right, r.MidY + h / 2f), rr, rr, _fill);
				}
				DrawCapsuleSlot(canvas, placed.Slot, r, scene, hot || dropOn || on, scale);
			}
			canvas.Restore();
		}
		if (pointer.Dragged >= 0 && pointer.Dragged < layout.Slots.Count)
		{
			IReadOnlyDictionary<int, float>? moved = pointer.Moved;
			if (moved != null && moved.TryGetValue(pointer.Dragged, out float x))
			{
				PlacedSlot placed = layout.Slots[pointer.Dragged];
				if (placed.Slot.Kind == TaskbarSlotKind.Tray && placed.Slot.Index >= 0 && placed.Slot.Index < scene.Tray.Count)
				{
					SKPoint at = new SKPoint(body.Left + x + placed.Slot.Width / 2f, body.MidY + pointer.DragLift);
					DrawLifted(canvas, at, CapsuleIcon, scene.Tray[placed.Slot.Index], lands: true, scale);
				}
			}
		}
		string? label = pointer.Label;
		if (label != null && label.Length > 0 && pointer.Dragged < 0)
		{
			DrawLabel(canvas, label, pointer.LabelX, body.Bottom + 8f, stage.Width);
		}
		canvas.RestoreToCount(restoreTo);
	}

	private void DrawCapsuleSlot(SKCanvas canvas, TaskbarSlot slot, SKRect r, TaskbarScene scene, bool hot, float scale)
	{
		switch (slot.Kind)
		{
		case TaskbarSlotKind.Tray:
			if (slot.Index >= 0 && slot.Index < scene.Tray.Count)
			{
				DrawTrayGlyph(canvas, r.MidX, r.MidY, CapsuleIcon, scene.Tray[slot.Index], hot, scale);
			}
			break;
		case TaskbarSlotKind.TrayMore:
			// Down, toward where the flyout opens below the capsule.
			Lucide.Draw(canvas, LucideIcon.ChevronDown, r.MidX, r.MidY, 14f, hot ? Ink : SoftInk);
			break;
		case TaskbarSlotKind.Quick:
			TaskbarRenderer.DrawQuick(canvas, r, scene.Quick, CapsuleGlyph, CapsuleGlyphGap, CapsuleInset);
			break;
		case TaskbarSlotKind.Clock:
		{
			EnsureClock(scene.Now);
			float baseline = r.MidY + _capsuleFont.Size * 0.36f;
			float dateWidth = _text.Measure(_date, _capsuleFont);
			_fill.Color = SoftInk;
			_text.Draw(canvas, _date, r.Left + ClockInset, baseline, SKTextAlign.Left, _capsuleFont, _fill);
			_fill.Color = Ink;
			_text.Draw(canvas, _time, r.Left + ClockInset + dateWidth + DateGap, baseline, SKTextAlign.Left, _capsuleFont, _fill);
			break;
		}
		}
	}

	// The capsule wears the island's surface: Liquid Glass when the look has it and the desktop has been read, otherwise
	// the look's tint (faded toward opaque while the resource saver goes flat).
	private void DrawCapsuleSurface(SKCanvas canvas, SKPath shape, SKRect body, float radius)
	{
		float flat = Theme.Glass ? Math.Clamp(FlatGlass, 0f, 1f) : 0f;
		if (Theme.Glass && flat < 0.999f && DrawGlass(canvas, shape, body, radius))
		{
			if (flat > 0f)
			{
				_fill.Shader = null;
				_fill.Color = Theme.Pill.WithAlpha((byte)(255f * flat));
				canvas.DrawPath(shape, _fill);
			}
			return;
		}
		_fill.Shader = null;
		SKColor pill = Theme.Glass ? TaskbarRenderer.LegibleFlat(Theme) : Theme.Pill;
		_fill.Color = (flat > 0f) ? pill.WithAlpha((byte)((float)(int)pill.Alpha + (255f - (float)(int)pill.Alpha) * flat)) : pill;
		canvas.DrawPath(shape, _fill);
	}

	private bool DrawGlass(SKCanvas canvas, SKPath shape, SKRect body, float radius)
	{
		GlassBackdrop? backdrop = GlassBackdrop;
		if ((object?)backdrop == null)
		{
			return false;
		}
		SKMatrix matrix = canvas.TotalMatrix;
		float s = matrix.ScaleX;
		SKRect device = matrix.MapRect(body);
		float legible = TaskbarRenderer.LegibleAlpha(Theme, backdrop);
		var key = (backdrop.Image.Handle, backdrop.Origin, backdrop.Scale, backdrop.Luminance, device, radius * s, Theme.Pill.WithAlpha((byte)(legible * 255f)), StageOnScreen);
		if (_glassShader == null || _glassKey != key)
		{
			_glassShader?.Dispose();
			_glassShader = LiquidGlass.Shader(backdrop, device, radius * s, s, Theme.Pill, StageOnScreen, minTint: legible);
			_glassKey = key;
		}
		if (_glassShader == null)
		{
			return false;
		}
		canvas.Save();
		canvas.ClipPath(shape, SKClipOperation.Intersect, antialias: true);
		canvas.ResetMatrix();
		_fill.Color = SKColors.White;
		_fill.Shader = _glassShader;
		canvas.DrawRect(SKRect.Inflate(device, 2f, 2f), _fill);
		_fill.Shader = null;
		canvas.Restore();
		return true;
	}

	// ---- Shared pieces ----

	private void DrawShadow(SKCanvas canvas, SKPath shape, SKMaskFilter blur, byte alpha, float drop)
	{
		canvas.Save();
		canvas.ClipPath(shape, SKClipOperation.Difference, antialias: true);
		_shadow.MaskFilter = blur;
		_shadow.Color = new SKColor(0, 0, 0, alpha);
		canvas.Save();
		canvas.Translate(0f, drop);
		canvas.DrawPath(shape, _shadow);
		canvas.Restore();
		_shadow.MaskFilter = _contactShadow;
		_shadow.Color = new SKColor(0, 0, 0, 46);
		canvas.Save();
		canvas.Translate(0f, 0.5f);
		canvas.DrawPath(shape, _shadow);
		canvas.Restore();
		_shadow.MaskFilter = null;
		canvas.Restore();
	}

	// The same 1 px edge the bar and the island draw, kept just inside the shape.
	private void DrawHairline(SKCanvas canvas, SKRect r, float radius, float scale)
	{
		float px = 1f / scale;
		SKRect inner = SKRect.Inflate(r, -px / 2f, -px / 2f);
		_stroke.Color = Theme.Edge?.WithAlpha(102) ?? SKColors.White.WithAlpha((byte)(Theme.Glass ? 48 : 30));
		_stroke.StrokeWidth = px;
		canvas.DrawRoundRect(inner, MathF.Max(0f, radius - px / 2f), MathF.Max(0f, radius - px / 2f), _stroke);
	}

	private void DrawTrayGlyph(SKCanvas canvas, float cx, float cy, float size, TrayIconState icon, bool hot, float scale)
	{
		SKRect box = Snap(SKRect.Create(cx - size / 2f, cy - size / 2f, size, size), scale);
		SKImage? image = icon.Icon;
		if (image != null)
		{
			SKSamplingOptions sampling = (Math.Abs((float)image.Width - box.Width * scale) < 0.5f && Math.Abs((float)image.Height - box.Height * scale) < 0.5f) ? new SKSamplingOptions(SKFilterMode.Nearest) : new SKSamplingOptions(SKCubicResampler.Mitchell);
			canvas.DrawImage(image, box, sampling, hot ? _iconPaint : _trayPaint);
			return;
		}
		_fill.Color = SoftInk;
		canvas.DrawCircle(box.MidX, box.MidY, 3f, _fill);
	}

	// An icon held under the pointer: a little larger, on a soft shadow, faded while letting go would not land it.
	private void DrawLifted(SKCanvas canvas, SKPoint at, float size, TrayIconState icon, bool lands, float scale)
	{
		const float lift = 1.15f;
		canvas.Save();
		canvas.Scale(lift, lift, at.X, at.Y);
		int layer = -1;
		if (!lands)
		{
			_layerPaint.Color = SKColors.White.WithAlpha(150);
			layer = canvas.SaveLayer(_layerPaint);
		}
		_shadow.MaskFilter = _liftShadow;
		_shadow.Color = new SKColor(0, 0, 0, 90);
		canvas.DrawRoundRect(SKRect.Create(at.X - size / 2f - 5f, at.Y - size / 2f - 2f, size + 10f, size + 12f), 9f, 9f, _shadow);
		_shadow.MaskFilter = null;
		_fill.Color = new SKColor(44, 44, 48, 245);
		canvas.DrawRoundRect(SKRect.Create(at.X - size / 2f - 7f, at.Y - size / 2f - 7f, size + 14f, size + 14f), 9f, 9f, _fill);
		DrawTrayGlyph(canvas, at.X, at.Y, size, icon, hot: true, scale);
		if (layer >= 0)
		{
			canvas.Restore();
		}
		canvas.Restore();
	}

	private void DrawLabel(SKCanvas canvas, string text, float centreX, float top, float stageWidth)
	{
		float w = MathF.Min(_text.Measure(text, _labelFont) + 24f, MathF.Min(420f, MathF.Max(40f, stageWidth - 16f)));
		float left = Math.Clamp(centreX - w / 2f, 8f, MathF.Max(8f, stageWidth - w - 8f));
		SKRect rect = new SKRect(left, top, left + w, top + 28f);
		_fill.Color = new SKColor(28, 28, 30);
		canvas.DrawRoundRect(rect, 14f, 14f, _fill);
		_fill.Color = SKColors.White.WithAlpha(238);
		canvas.Save();
		canvas.ClipRect(SKRect.Inflate(rect, -10f, 0f));
		_text.Draw(canvas, text, rect.MidX, rect.MidY + _labelFont.Size * 0.36f, SKTextAlign.Center, _labelFont, _fill);
		canvas.Restore();
	}

	private static SKRect Offset(StageRect r, SKRect panel)
	{
		return new SKRect(panel.Left + r.Left, panel.Top + r.Top, panel.Left + r.Right, panel.Top + r.Bottom);
	}

	private static float Snap(float dip, float scale)
	{
		return MathF.Round(dip * scale) / scale;
	}

	private static SKRect Snap(SKRect box, float scale)
	{
		float left = Snap(box.Left, scale);
		float top = Snap(box.Top, scale);
		return new SKRect(left, top, left + Snap(box.Width, scale), top + Snap(box.Height, scale));
	}

	private static SKFont Font(SKFontStyleWeight weight, float size)
	{
		return new SKFont(BrandFonts.ForUi(weight) ?? SKTypeface.FromFamilyName("Segoe UI Variable", weight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright), size)
		{
			Subpixel = true,
			Edging = SKFontEdging.SubpixelAntialias
		};
	}

	public void Dispose()
	{
		_glassShader?.Dispose();
		_glassShader = null;
		_fill.Dispose();
		_stroke.Dispose();
		_shadow.Dispose();
		_iconPaint.Dispose();
		_trayPaint.Dispose();
		_restingTray.Dispose();
		_layerPaint.Dispose();
		_softShadow.Dispose();
		_capsuleShadow.Dispose();
		_contactShadow.Dispose();
		_liftShadow.Dispose();
		_text.Dispose();
		_timeFont.Dispose();
		_dateFont.Dispose();
		_capsuleFont.Dispose();
		_labelFont.Dispose();
	}
}
