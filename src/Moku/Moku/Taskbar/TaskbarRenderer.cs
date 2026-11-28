using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Moku.Core.Accessibility;
using Moku.Core.Taskbar;
using Moku.Rendering;
using Moku.Scene;
using Moku.Services;
using SkiaSharp;

namespace Moku.Taskbar;

public sealed class TaskbarRenderer : IDisposable
{
	public const float DefaultBarHeight = 46f;

	public const float DockBarHeight = 54f;

	public const float LabelRoom = 38f;

	public const float CornerRadius = 15f;

	public const float Flare = 11f;

	private float _scale = 1f;

	private const float AppSlot = 42f;

	private const float DockAppSlot = 46f;

	public const float AppIconSize = 24f;

	public const float DockAppIconSize = 30f;

	public const float MacBarHeight = 58f;

	public const float MacFloatGap = 8f;

	public const float MacAppIconSize = 40f;

	private const float MacAppSlot = 50f;

	private const float MacRadius = 18f;

	private const float MacDividerSlot = 13f;

	private const float MacClusterSlot = 44f;

	internal static readonly SKColor MacFill = new SKColor(30, 30, 32, 184);

	private const float TraySlot = 30f;

	// Tray glyphs are drawn a little larger than Windows' 16, so they balance the app icons beside them.
	private const float TrayIconSize = 18f;

	private const int TrayCap = 3;

	private const float MoreSlot = 26f;

	private const float ClusterSlot = 34f;

	private const float DividerSlot = 11f;

	private const float GroupGap = 8f;

	private const float MusicSlot = 58f;

	// The quick settings glyphs match the tray glyphs' size, so the stroke weight reads the same across the cluster.
	private const float GlyphSize = 18f;

	private const float QuickGlyphGap = 8f;

	private const float SlotInset = 12f;

	private const float StartGlyph = 14f;

	private const float CapsuleHeight = 30f;

	private static readonly SKColor Ink = SKColors.White.WithAlpha(242);

	private static readonly SKColor SoftInk = SKColors.White.WithAlpha(180);

	private static readonly SKColor FlashColor = new SKColor(byte.MaxValue, 159, 10);

	private readonly SKFont _timeFont = Font(SKFontStyleWeight.Medium, 13f);

	private readonly SKFont _dateFont = Font(SKFontStyleWeight.Normal, 11f);

	private readonly SKFont _labelFont = Font(SKFontStyleWeight.Medium, 12f);

	private readonly SKFont _timerFont = new SKFont(BrandFonts.GeistMono(SKFontStyleWeight.Medium) ?? SKTypeface.Default)
	{
		Subpixel = true
	};

	private readonly SKFont _letterFont = Font(SKFontStyleWeight.SemiBold, 13f);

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

	private readonly SKPaint _iconPaint = new SKPaint
	{
		IsAntialias = false
	};

	// Tray icons rest partly desaturated and a little faded, so they do not compete with the apps but a red badge or a
	// yellow warning still reads; the hovered one gets its full colour back (TrayLook).
	private readonly SKColorFilter _restingTray = SKColorFilter.CreateColorMatrix(TrayLook.SaturationMatrix());

	private readonly SKPaint _trayPaint = new SKPaint
	{
		IsAntialias = false
	};

	// The macOS style has no hover fill; a pressed icon darkens instead, as the Dock's do.
	private readonly SKColorFilter _pressedIcon = SKColorFilter.CreateBlendMode(new SKColor(0, 0, 0, 90), SKBlendMode.SrcATop);

	private readonly SKPaint _pressedPaint = new SKPaint
	{
		IsAntialias = false
	};

	private readonly SKPaint _shadow = new SKPaint
	{
		IsAntialias = true
	};

	private readonly SKFont _bigLetterFont = Font(SKFontStyleWeight.SemiBold, 18f);

	// Fades a held icon that letting go would remove.
	private readonly SKPaint _fadePaint = new SKPaint
	{
		Color = SKColors.White.WithAlpha(130)
	};

	private readonly SKRoundRect _clipRRect = new SKRoundRect();

	private SKPath? _notchPath;

	private SKRect _notchPathRect;

	private bool _notchPathFloats;

	private readonly SKMaskFilter _softShadow = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 9f);

	private readonly SKMaskFilter _contactShadow = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 1.2f);

	private readonly SKMaskFilter _liftShadow = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 4.5f);

	private SKShader? _glassShader;

	private ( nint Backdrop, SKPointI Origin, float BackdropScale, float BackdropLum, SKRect Rect, float Scale, SKColor Pill, SKPointI Stage ) _glassKey;

	private long _clockMinute = long.MinValue;

	private CultureInfo? _clockCulture;

	private string _cachedTime = "";

	private string _cachedDate = "";

	private string? _clockLanguage;

	private float _cachedClockWidth;

	private const float ProgressWidth = 24f;

	private const float ProgressHeight = 3f;

	private static readonly SKColor FailedColor = new SKColor(byte.MaxValue, 69, 58);

	public Theme Theme { get; set; } = Moku.Scene.Theme.Resolve("black", "white");

	public GlassBackdrop? GlassBackdrop { get; set; }

	/// <summary>Resource saver: 0 draws the glass, 1 a flat opaque fill of the bar's tint; in between the fill fades over the glass.</summary>
	public float FlatGlass { get; set; }

	public bool SolidUnderText
	{
		get
		{
			if (Frame == BarStyle.MacOS)
			{
				if (Theme.Glass)
				{
					return (object)GlassBackdrop != null || FlatGlass >= 0.999f;
				}
				return false;
			}
			if (Theme.Pill.Alpha != byte.MaxValue)
			{
				if (Theme.Glass)
				{
					return (object)GlassBackdrop != null || FlatGlass >= 0.999f;
				}
				return false;
			}
			return true;
		}
	}

	public SKPointI StageOnScreen { get; set; }

	// Whether a bar that sits on the screen's edge curves out into it at the bottom corners, as the island's notch does
	// (Settings.TaskbarFlare). Off by default: the sides go straight down to the edge, as the Dock's do.
	public bool Flared
	{
		get => _flared;
		set
		{
			if (_flared != value)
			{
				_flared = value;
				_glassShader?.Dispose();
				_glassShader = null;
			}
		}
	}

	private bool _flared;

	private float FlareNow => _flared ? Flare : 0f;

	private bool _notchPathFlared;

	// The style the window was built for: it fixes the bar's height, whether it floats, and the icon size.
	// The scene's own style picks the slots, so the two only differ for the frame or so before a rebuild.
	public BarStyle Frame { get; set; }

	public float BarHeight => BarHeightFor(Frame);

	public float FloatGap => FloatGapFor(Frame);

	public TaskbarRenderer()
	{
		_trayPaint.ColorFilter = _restingTray;
		_pressedPaint.ColorFilter = _pressedIcon;
	}

	public static float BarHeightFor(BarStyle style)
	{
		return style switch
		{
			BarStyle.Dock => DockBarHeight,
			BarStyle.MacOS => MacBarHeight,
			_ => DefaultBarHeight,
		};
	}

	// How far the bar floats above the screen's bottom edge; the gap is kept free of windows too.
	public static float FloatGapFor(BarStyle style)
	{
		if (style != BarStyle.MacOS)
		{
			return 0f;
		}
		return MacFloatGap;
	}

	public static float AppIconFor(BarStyle style)
	{
		return style switch
		{
			BarStyle.Dock => DockAppIconSize,
			BarStyle.MacOS => MacAppIconSize,
			_ => AppIconSize,
		};
	}

	// Whether a bar built for one style can show another without building the window again.
	public static bool SameFrame(BarStyle a, BarStyle b)
	{
		if (BarHeightFor(a) == BarHeightFor(b) && FloatGapFor(a) == FloatGapFor(b))
		{
			return AppIconFor(a) == AppIconFor(b);
		}
		return false;
	}

	// What the label above the clock says: the short date, in the user's own format.
	public static string DateLabel(DateTime now)
	{
		return now.ToString("ddd, d MMM", CultureInfo.CurrentCulture);
	}

	// The short date under (or beside) the clock, in Moku's own language: "22 нояб.", "Nov 22", "11月22日".
	public static string ShortDate(DateTime now)
	{
		CultureInfo culture = UiCulture();
		return now.ToString(ClockDate.ShortPattern(culture.DateTimeFormat.MonthDayPattern), culture);
	}

	// The weekday with the short date ("вс, 22 нояб."), for Minimal's flyout, whose bar already shows the time and date.
	public static string WeekdayDate(DateTime now)
	{
		CultureInfo culture = UiCulture();
		return now.ToString("ddd", culture) + ", " + now.ToString(ClockDate.ShortPattern(culture.DateTimeFormat.MonthDayPattern), culture);
	}

	private static CultureInfo UiCulture()
	{
		try
		{
			return CultureInfo.GetCultureInfo(Moku.Localization.Loc.Current.Code);
		}
		catch (CultureNotFoundException)
		{
			return CultureInfo.CurrentCulture;
		}
	}

	public TaskbarArrangement Arrange(TaskbarScene scene)
	{
		// The floating dock keeps about the same room round its icons on every side.
		return TaskbarLayout.Arrange(Slots(scene), (scene.Style == BarStyle.MacOS) ? 3f : TaskbarLayout.Padding);
	}

	public static SKRect NotchRect(float stageWidth, float stageHeight, float width, float scale, float barHeight, float floatGap = 0f)
	{
		float num = Snap(TaskbarLayout.CentredLeft(stageWidth, width), scale);
		float num2 = stageHeight - floatGap;
		return new SKRect(num, num2 - barHeight, Snap(num + width, scale), num2);
	}

	public static float ContentLeft(float stageWidth, TaskbarArrangement layout, float scale)
	{
		return Snap(TaskbarLayout.CentredLeft(stageWidth, layout.Width), scale);
	}

	private static float Snap(float dip, float scale)
	{
		return MathF.Round(dip * scale) / scale;
	}

	private static SKRect Snap(SKRect box, float scale)
	{
		float num = Snap(box.Left, scale);
		float num2 = Snap(box.Top, scale);
		return new SKRect(num, num2, num + Snap(box.Width, scale), num2 + Snap(box.Height, scale));
	}

	public void Draw(SKCanvas canvas, float scale, float stageWidth, float stageHeight, TaskbarScene scene, TaskbarArrangement layout, float notchWidth, TaskbarPointer pointer)
	{
		canvas.Clear(SKColors.Transparent);
		canvas.Save();
		canvas.Scale(scale);
		_scale = scale;
		bool flag2 = Frame == BarStyle.MacOS;
		SKRect sKRect = NotchRect(stageWidth, stageHeight, notchWidth, scale, BarHeight, FloatGap);
		SKPath sKPath = CachedNotchPath(sKRect, flag2);
		if (flag2)
		{
			DrawFloatingSurface(canvas, sKPath, sKRect, scale);
		}
		else
		{
			DrawSurface(canvas, sKPath, sKRect);
			DrawHairline(canvas, sKPath, sKRect, scale);
		}
		canvas.Save();
		canvas.ClipPath(sKPath, SKClipOperation.Intersect, antialias: true);
		float num = ContentLeft(stageWidth, layout, scale);
		// On the macOS dock the icons sit a little high, leaving room under them for the running dot.
		float num3 = sKRect.Bottom - ((scene.Style == BarStyle.MacOS) ? 4f : 0f);
		for (int i = 0; i < layout.Slots.Count; i++)
		{
			if (i != pointer.Dragged)
			{
				PlacedSlot placedSlot = layout.Slots[i];
				IReadOnlyDictionary<int, float> moved = pointer.Moved;
				float value;
				float num2 = ((moved != null && moved.TryGetValue(i, out value)) ? value : placedSlot.X);
				SKRect sKRect2 = new SKRect(num + num2, sKRect.Top, num + num2 + placedSlot.Slot.Width, num3);
				bool flag = i == pointer.Hover && pointer.Dragged < 0;
				bool dropOn = i == pointer.DropOn && pointer.Dragged >= 0;
				if (Toggled(placedSlot.Slot, scene))
				{
					DrawBox(canvas, placedSlot.Slot, sKRect2, 16);
				}
				if (dropOn)
				{
					DrawBox(canvas, placedSlot.Slot, sKRect2, 44);
				}
				if (flag && HoverFill(placedSlot.Slot, scene))
				{
					DrawBox(canvas, placedSlot.Slot, sKRect2, (byte)((i == pointer.Pressed) ? 18 : 30));
				}
				DrawSlot(canvas, placedSlot.Slot, sKRect2, scene, flag || dropOn, flag && i == pointer.Pressed);
			}
		}
		canvas.Restore();
		// The dragged icon is lifted off the bar, so it is drawn over everything and free of the bar's outline.
		if (pointer.Dragged >= 0 && pointer.Dragged < layout.Slots.Count)
		{
			IReadOnlyDictionary<int, float>? moved2 = pointer.Moved;
			if (moved2 != null && moved2.TryGetValue(pointer.Dragged, out var value2))
			{
				PlacedSlot placedSlot2 = layout.Slots[pointer.Dragged];
				SKRect sKRect3 = new SKRect(num + value2, sKRect.Top, num + value2 + placedSlot2.Slot.Width, num3);
				DrawLifted(canvas, placedSlot2.Slot, sKRect3, scene, pointer, stageWidth);
			}
		}
		if (pointer.Poof > 0f && pointer.Poof < 1f)
		{
			DrawPoof(canvas, pointer.PoofAt, pointer.Poof);
		}
		string label = pointer.Label;
		if (label != null && label.Length > 0)
		{
			DrawLabel(canvas, label, pointer.LabelX, sKRect.Top, stageWidth);
		}
		canvas.Restore();
	}

	// How a held icon is drawn: a little larger, as the Dock's lifts, on a soft shadow; faded when letting go removes it.
	public const float LiftScale = 1.08f;

	private void DrawLifted(SKCanvas canvas, TaskbarSlot slot, SKRect r, TaskbarScene scene, TaskbarPointer pointer, float stageWidth)
	{
		float size = slot.Kind == TaskbarSlotKind.Tray ? TrayIconSize : AppIconFor(scene.Style);
		bool mac = scene.Style == BarStyle.MacOS;
		float scale = (pointer.DragScale > 0f) ? pointer.DragScale : LiftScale;
		float iconTop = r.MidY - size / 2f - ((slot.Kind == TaskbarSlotKind.App && !mac) ? 2f : 0f);
		// The stage ends a label's height above the bar: past that the icon stops rising, so it stays in sight.
		float lift = Math.Clamp(pointer.DragLift, -4f, MathF.Max(0f, iconTop - size * (scale - 1f) / 2f - 3f));
		SKRect at = new SKRect(r.Left, r.Top - lift, r.Right, r.Bottom - lift);
		float cx = at.MidX;
		float cy = iconTop - lift + size / 2f;
		canvas.Save();
		canvas.Scale(scale, scale, cx, cy);
		if (pointer.DragRemoves)
		{
			canvas.SaveLayer(_fadePaint);
		}
		// The shadow fades with the lift, so an icon settling back onto the bar lands without a jump.
		float shadow = Math.Clamp((scale - 1f) / (LiftScale - 1f), 0f, 1f);
		_shadow.MaskFilter = _liftShadow;
		_shadow.Color = new SKColor(0, 0, 0, (byte)(110f * shadow));
		SKRect shade = SKRect.Create(cx - size / 2f + 2f, cy - size / 2f + 5f, size - 4f, size - 2f);
		canvas.DrawRoundRect(shade, size * 0.25f, size * 0.25f, _shadow);
		_shadow.MaskFilter = null;
		if (slot.Kind == TaskbarSlotKind.App && slot.Index >= 0 && slot.Index < scene.Apps.Count)
		{
			DrawApp(canvas, at, scene.Apps[slot.Index], scene, pressed: false, lifted: true);
		}
		else
		{
			DrawSlot(canvas, slot, at, scene, hot: true);
		}
		if (pointer.DragRemoves)
		{
			canvas.Restore();
		}
		canvas.Restore();
		string? hint = pointer.DragHint;
		if (hint != null && hint.Length > 0)
		{
			// The Dock says "Remove" over the icon; here the stage has no room above it, so the word sits beside it.
			float w = MathF.Min(_text.Measure(hint, _labelFont) + 24f, 240f);
			float left = cx + size * scale / 2f + 8f;
			if (left + w > stageWidth - 8f)
			{
				left = cx - size * scale / 2f - 8f - w;
			}
			SKRect pill = new SKRect(left, cy - 14f, left + w, cy + 14f);
			_fill.Color = new SKColor(28, 28, 30, 235);
			canvas.DrawRoundRect(pill, 14f, 14f, _fill);
			_fill.Color = SKColors.White.WithAlpha(238);
			_text.Draw(canvas, hint, pill.MidX, pill.MidY + _labelFont.Size * 0.36f, SKTextAlign.Center, _labelFont, _fill);
		}
	}

	// The Dock's puff when an icon is let go off it: a few soft rings of smoke that spread and fade.
	private void DrawPoof(SKCanvas canvas, SKPoint at, float t)
	{
		float ease = 1f - (1f - t) * (1f - t);
		byte alpha = (byte)(150f * (1f - t));
		_fill.Color = SKColors.White.WithAlpha(alpha);
		for (int i = 0; i < 7; i++)
		{
			float angle = (float)i / 7f * MathF.PI * 2f + 0.4f;
			float reach = 4f + 16f * ease;
			float radius = 3f + 6f * ease * (0.7f + 0.3f * (i % 3) / 2f);
			canvas.DrawCircle(at.X + MathF.Cos(angle) * reach, at.Y + MathF.Sin(angle) * reach, radius, _fill);
		}
		_fill.Color = SKColors.White.WithAlpha((byte)(alpha * 0.6f));
		canvas.DrawCircle(at.X, at.Y, 6f * (1f - t) + 2f, _fill);
	}

	// What a slot is to the eye, kept across arrangements so an icon that moves can slide from where it was: an app by
	// its key, a tray icon by its id, everything else by its kind and how many of that kind came before it.
	public static string[] SlotKeys(TaskbarArrangement layout, TaskbarScene? scene)
	{
		string[] keys = new string[layout.Slots.Count];
		Dictionary<(TaskbarSlotKind, int), int> seen = new Dictionary<(TaskbarSlotKind, int), int>();
		for (int i = 0; i < keys.Length; i++)
		{
			TaskbarSlot slot = layout.Slots[i].Slot;
			if (scene != null && slot.Kind == TaskbarSlotKind.App && slot.Index >= 0 && slot.Index < scene.Apps.Count)
			{
				keys[i] = "app:" + scene.Apps[slot.Index].AppKey;
				continue;
			}
			if (scene != null && slot.Kind == TaskbarSlotKind.Tray && slot.Index >= 0 && slot.Index < scene.Tray.Count)
			{
				keys[i] = "tray:" + scene.Tray[slot.Index].Id;
				continue;
			}
			seen.TryGetValue((slot.Kind, slot.Index), out int n);
			seen[(slot.Kind, slot.Index)] = n + 1;
			keys[i] = $"{slot.Kind}:{slot.Index}#{n}";
		}
		return keys;
	}

	private SKPath CachedNotchPath(SKRect r, bool floating)
	{
		if (_notchPath != null && _notchPathRect == r && _notchPathFloats == floating && _notchPathFlared == _flared)
		{
			return _notchPath;
		}
		_notchPath?.Dispose();
		_notchPathRect = r;
		_notchPathFloats = floating;
		_notchPathFlared = _flared;
		_notchPath = (floating ? ContinuousRect(r, MacRadius) : NotchPath(r, CornerRadius, FlareNow));
		return _notchPath;
	}

	// A rounded rectangle with continuous corners, the way Apple draws its icons and the Dock: each corner eases
	// in over about 1.53 radii through three cubics instead of meeting the straight edge with a circular arc.
	private static SKPath ContinuousRect(SKRect r, float radius)
	{
		float num = MathF.Max(0f, MathF.Min(radius, MathF.Min(r.Width, r.Height) / 2f / 1.5286648f));
		float left = r.Left;
		float top = r.Top;
		float right = r.Right;
		float bottom = r.Bottom;
		float num2 = 1.5286648f * num;
		float num3 = 1.088493f * num;
		float num4 = 0.86840695f * num;
		float num5 = 0.631494f * num;
		float num6 = 0.07491139f * num;
		float num7 = 0.37282383f * num;
		float num8 = 0.16905956f * num;
		SKPath sKPath = new SKPath();
		sKPath.MoveTo(left + num2, top);
		sKPath.LineTo(right - num2, top);
		sKPath.CubicTo(right - num3, top, right - num4, top, right - num5, top + num6);
		sKPath.CubicTo(right - num7, top + num8, right - num8, top + num7, right - num6, top + num5);
		sKPath.CubicTo(right, top + num4, right, top + num3, right, top + num2);
		sKPath.LineTo(right, bottom - num2);
		sKPath.CubicTo(right, bottom - num3, right, bottom - num4, right - num6, bottom - num5);
		sKPath.CubicTo(right - num8, bottom - num7, right - num7, bottom - num8, right - num5, bottom - num6);
		sKPath.CubicTo(right - num4, bottom, right - num3, bottom, right - num2, bottom);
		sKPath.LineTo(left + num2, bottom);
		sKPath.CubicTo(left + num3, bottom, left + num4, bottom, left + num5, bottom - num6);
		sKPath.CubicTo(left + num7, bottom - num8, left + num8, bottom - num7, left + num6, bottom - num5);
		sKPath.CubicTo(left, bottom - num4, left, bottom - num3, left, bottom - num2);
		sKPath.LineTo(left, top + num2);
		sKPath.CubicTo(left, top + num3, left, top + num4, left + num6, top + num5);
		sKPath.CubicTo(left + num8, top + num7, left + num7, top + num8, left + num5, top + num6);
		sKPath.CubicTo(left + num4, top, left + num3, top, left + num2, top);
		sKPath.Close();
		return sKPath;
	}

	// The macOS style floats: a soft shadow under it, then liquid glass when the look has it and the desktop has
	// been read, otherwise a translucent dark fill with a faint inner edge, so it reads on any wallpaper.
	private void DrawFloatingSurface(SKCanvas canvas, SKPath shape, SKRect body, float scale)
	{
		canvas.Save();
		canvas.ClipPath(shape, SKClipOperation.Difference, antialias: true);
		_shadow.MaskFilter = _softShadow;
		_shadow.Color = new SKColor(0, 0, 0, 72);
		canvas.Save();
		canvas.Translate(0f, 4f);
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
		float flat = (Theme.Glass ? Math.Clamp(FlatGlass, 0f, 1f) : 0f);
		if (Theme.Glass && flat < 0.999f && DrawFloatingGlass(canvas, shape, body))
		{
			if (flat > 0f)
			{
				_fill.Shader = null;
				_fill.Color = Opaque(MacFill, flat);
				canvas.DrawPath(shape, _fill);
			}
			return;
		}
		_fill.Shader = null;
		_fill.Color = ((flat > 0f) ? Toward(MacFill, flat) : MacFill);
		canvas.DrawPath(shape, _fill);
		canvas.Save();
		canvas.ClipPath(shape, SKClipOperation.Intersect, antialias: true);
		_stroke.Color = SKColors.White.WithAlpha(31);
		_stroke.StrokeWidth = 2f / scale;
		canvas.DrawPath(shape, _stroke);
		canvas.Restore();
	}

	private bool DrawFloatingGlass(SKCanvas canvas, SKPath shape, SKRect body)
	{
		GlassBackdrop glassBackdrop = GlassBackdrop;
		if ((object)glassBackdrop == null)
		{
			return false;
		}
		SKMatrix totalMatrix = canvas.TotalMatrix;
		float scaleX = totalMatrix.ScaleX;
		SKRect sKRect = totalMatrix.MapRect(body);
		float legible = LegibleAlpha(Theme, glassBackdrop);
		var key = (glassBackdrop.Image.Handle, glassBackdrop.Origin, glassBackdrop.Scale, glassBackdrop.Luminance, sKRect, scaleX, Theme.Pill.WithAlpha((byte)(legible * 255f)), StageOnScreen);
		if (_glassShader == null || _glassKey != key)
		{
			_glassShader?.Dispose();
			_glassShader = LiquidGlass.Shader(glassBackdrop, sKRect, MacRadius * scaleX, scaleX, Theme.Pill, StageOnScreen, minTint: legible);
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
		canvas.DrawRect(SKRect.Inflate(sKRect, 2f, 2f), _fill);
		_fill.Shader = null;
		canvas.Restore();
		return true;
	}

	// The bar on the screen's edge: rounded at the top, and at the bottom either straight down into the edge or, flared,
	// curving out along it.
	private static SKPath NotchPath(SKRect r, float radius, float flare)
	{
		radius = MathF.Min(radius, MathF.Min(r.Width, r.Height) / 2f);
		flare = MathF.Min(flare, r.Height / 2f);
		SKPath sKPath = new SKPath();
		if (flare <= 0f)
		{
			sKPath.MoveTo(r.Left, r.Bottom);
			sKPath.LineTo(r.Left, r.Top + radius);
			sKPath.ArcTo(new SKRect(r.Left, r.Top, r.Left + 2f * radius, r.Top + 2f * radius), 180f, 90f, forceMoveTo: false);
			sKPath.LineTo(r.Right - radius, r.Top);
			sKPath.ArcTo(new SKRect(r.Right - 2f * radius, r.Top, r.Right, r.Top + 2f * radius), 270f, 90f, forceMoveTo: false);
			sKPath.LineTo(r.Right, r.Bottom);
			sKPath.Close();
			return sKPath;
		}
		sKPath.MoveTo(r.Left - flare, r.Bottom);
		sKPath.CubicTo(r.Left - flare + 0.5523f * flare, r.Bottom, r.Left, r.Bottom - flare + 0.5523f * flare, r.Left, r.Bottom - flare);
		sKPath.LineTo(r.Left, r.Top + radius);
		sKPath.ArcTo(new SKRect(r.Left, r.Top, r.Left + 2f * radius, r.Top + 2f * radius), 180f, 90f, forceMoveTo: false);
		sKPath.LineTo(r.Right - radius, r.Top);
		sKPath.ArcTo(new SKRect(r.Right - 2f * radius, r.Top, r.Right, r.Top + 2f * radius), 270f, 90f, forceMoveTo: false);
		sKPath.LineTo(r.Right, r.Bottom - flare);
		sKPath.CubicTo(r.Right, r.Bottom - flare + 0.5523f * flare, r.Right + flare - 0.5523f * flare, r.Bottom, r.Right + flare, r.Bottom);
		sKPath.Close();
		return sKPath;
	}

	private void DrawSurface(SKCanvas canvas, SKPath shape, SKRect notch)
	{
		float flat = (Theme.Glass ? Math.Clamp(FlatGlass, 0f, 1f) : 0f);
		if (Theme.Glass && flat < 0.999f && DrawGlass(canvas, shape, notch))
		{
			if (flat > 0f)
			{
				_fill.Shader = null;
				_fill.Color = Opaque(Theme.Pill, flat);
				canvas.DrawPath(shape, _fill);
			}
			return;
		}
		_fill.Shader = null;
		SKColor tint = Theme.Glass ? LegibleFlat(Theme) : Theme.Pill;
		_fill.Color = ((flat > 0f) ? Toward(tint, flat) : tint);
		canvas.DrawPath(shape, _fill);
	}

	// Resource saver fade: the tint, opaque, at the fade's strength (drawn over the glass while it fades).
	private static SKColor Opaque(SKColor tint, float flat)
	{
		return tint.WithAlpha((byte)(255f * flat));
	}

	// Resource saver fade: the tint on its own, its alpha raised toward opaque as the fade goes on.
	private static SKColor Toward(SKColor tint, float flat)
	{
		return tint.WithAlpha((byte)((float)(int)tint.Alpha + (255f - (float)(int)tint.Alpha) * flat));
	}

	// ---- Legibility (WCAG 2.2) ----

	// The pinned | running divider of the Dock styles marks where a dragged app gets pinned, so it carries meaning and
	// keeps 3:1 against the bar over a white desktop; the other dividers only group and may stay faint.
	internal const byte MeaningfulDividerEdge = 100;

	internal const byte MeaningfulDividerMac = 136;

	// Tray icons at rest (TrayLook.RestingAlpha), as a white glyph, for the contrast report.
	private static readonly SKColor RestingTrayGlyph = SKColors.White.WithAlpha((byte)(255f * TrayLook.RestingAlpha));

	// The least tint alpha that keeps the bar's text legible over what is behind it (Theme.LegibleTint, as the island
	// uses it): from the backdrop's luminance, a mean of gamma-encoded values made linear first; with no picture of the
	// desktop yet, as over white. Opaque looks pass as they are.
	internal static float LegibleAlpha(Theme theme, GlassBackdrop? backdrop)
	{
		float linear = 1f;
		if ((object?)backdrop != null)
		{
			float encoded = Math.Clamp(backdrop.Luminance, 0f, 1f);
			linear = (encoded <= 0.04045f) ? (encoded / 12.92f) : MathF.Pow((encoded + 0.055f) / 1.055f, 2.4f);
		}
		return (float)(int)Moku.Scene.Theme.LegibleTint(theme.Pill, theme.Name, linear).Alpha / 255f;
	}

	// A see-through look's tint for a flat fill (no glass drawn): raised as over white, since nothing says what is behind.
	internal static SKColor LegibleFlat(Theme theme)
	{
		return Moku.Scene.Theme.LegibleTint(theme.Pill, theme.Name, 1f);
	}

	// The bar's surface at its least legible: the look's tint, or for a see-through look its legible tint over white.
	internal static SKColor WorstSurface(Theme theme)
	{
		SKColor pill = theme.Pill;
		if (pill.Alpha == byte.MaxValue)
		{
			return pill;
		}
		return Over(SKColors.White, LegibleFlat(theme));
	}

	private static SKColor Over(SKColor below, SKColor above)
	{
		Rgb mixed = ColorContrast.Mix(new Rgb(below.Red, below.Green, below.Blue), new Rgb(above.Red, above.Green, above.Blue), (double)(int)above.Alpha / 255.0);
		return new SKColor(mixed.R, mixed.G, mixed.B);
	}

	internal static double Ratio(SKColor fg, SKColor surface)
	{
		SKColor seen = Over(surface.WithAlpha(byte.MaxValue), fg);
		return ColorContrast.Ratio(new Rgb(seen.Red, seen.Green, seen.Blue), new Rgb(surface.Red, surface.Green, surface.Blue));
	}

	private Theme? _accentFor;

	private SKColor _accentOnBar;

	// The running app's mark and progress in the accent only where the accent keeps 3:1 against the bar at its least
	// legible; otherwise in the bar's own ink.
	private SKColor AccentOnBar
	{
		get
		{
			if (!object.ReferenceEquals(_accentFor, Theme))
			{
				_accentFor = Theme;
				_accentOnBar = AccentFor(Theme);
			}
			return _accentOnBar;
		}
	}

	internal static SKColor AccentFor(Theme theme)
	{
		if (!(Ratio(theme.Accent, WorstSurface(theme)) >= 3.0))
		{
			return Ink;
		}
		return theme.Accent;
	}

	// The bar's own text and marks against its surface at its least legible (a see-through look over a white desktop),
	// with what each needs: 4.5:1 for text, 3:1 for glyphs and marks that carry meaning.
	internal static IReadOnlyList<(string Item, double Ratio, double Need)> Contrasts(Theme theme, BarStyle style)
	{
		// The floating Dock wears its own dark glass (MacFill) whenever the look's glass is not drawn: the lighter case.
		bool mac = style == BarStyle.MacOS;
		SKColor surface = mac ? Over(SKColors.White, MacFill) : WorstSurface(theme);
		List<(string, double, double)> list = new List<(string, double, double)>();
		// Only Grouped and Minimal show the clock on the bar; the Dock styles show it in their flyout (below).
		if (style == BarStyle.Grouped || style == BarStyle.Minimal)
		{
			list.Add(("clock", Ratio(Ink, surface), 4.5));
			list.Add(("date (secondary)", Ratio(SoftInk, surface), 4.5));
			list.Add(("tray icon at rest (white glyph)", Ratio(RestingTrayGlyph, surface), 3.0));
		}
		list.Add(("\"•••\" and chevron", Ratio(SoftInk, surface), 3.0));
		if (HasAppsDivider(style))
		{
			list.Add(("pinned | running divider", Ratio(SKColors.White.WithAlpha(mac ? MeaningfulDividerMac : MeaningfulDividerEdge), surface), 3.0));
		}
		list.Add(("running mark", Ratio(mac ? SKColors.White.WithAlpha(179) : SoftInk, surface), 3.0));
		list.Add(("running mark (active)", Ratio(mac ? SKColors.White.WithAlpha(242) : AccentFor(theme), surface), 3.0));
		SKColor flyout = Over(SKColors.White, TrayExtrasRenderer.FlyoutFillFor(theme, mac ? MacFill : null));
		list.Add(("flyout clock", Ratio(Ink, flyout), 4.5));
		list.Add(("flyout date (secondary)", Ratio(SoftInk, flyout), 4.5));
		list.Add(("flyout tray icon at rest", Ratio(RestingTrayGlyph, flyout), 3.0));
		SKColor capsule = WorstSurface(theme);
		list.Add(("capsule time", Ratio(Ink, capsule), 4.5));
		list.Add(("capsule date (secondary)", Ratio(SoftInk, capsule), 4.5));
		return list;
	}

	private bool DrawGlass(SKCanvas canvas, SKPath shape, SKRect notch)
	{
		GlassBackdrop glassBackdrop = GlassBackdrop;
		if ((object)glassBackdrop == null)
		{
			return false;
		}
		SKMatrix totalMatrix = canvas.TotalMatrix;
		float scaleX = totalMatrix.ScaleX;
		SKRect sKRect = totalMatrix.MapRect(notch);
		float num = 15f * scaleX;
		// No flare: the glass is the rounded box carried on below the edge, so its sides run straight down too.
		float num2 = MathF.Min(FlareNow, notch.Height / 2f) * scaleX;
		float bottom = sKRect.Bottom;
		sKRect = new SKRect(sKRect.Left, sKRect.Top, sKRect.Right, sKRect.Bottom + num);
		float legible = LegibleAlpha(Theme, glassBackdrop);
		var key = (glassBackdrop.Image.Handle, glassBackdrop.Origin, glassBackdrop.Scale, glassBackdrop.Luminance, sKRect, scaleX, Theme.Pill.WithAlpha((byte)(legible * 255f)), StageOnScreen);
		if (_glassShader == null || _glassKey != key)
		{
			_glassShader?.Dispose();
			_glassShader = LiquidGlass.Shader(glassBackdrop, sKRect, num, scaleX, Theme.Pill, StageOnScreen, num2, bottom, IslandSide.Bottom, minTint: legible);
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
		canvas.DrawRect(SKRect.Inflate(sKRect, 2f + num2, 2f), _fill);
		_fill.Shader = null;
		canvas.Restore();
		return true;
	}

	private void DrawHairline(SKCanvas canvas, SKPath shape, SKRect notch, float scale)
	{
		SKColor color = Theme.Edge?.WithAlpha(102) ?? SKColors.White.WithAlpha((byte)(Theme.Glass ? 48 : 30));
		_stroke.Color = color;
		_stroke.StrokeWidth = 1f / scale;
		canvas.Save();
		canvas.ClipRect(new SKRect(notch.Left - FlareNow - 2f, notch.Top - 2f, notch.Right + FlareNow + 2f, notch.Bottom - 1.5f));
		canvas.DrawPath(shape, _stroke);
		canvas.Restore();
	}

	// The hover, press and "on" fill behind a slot. Apps get a tall rounded square; the right-hand cluster keeps
	// one shorter height, and the quick settings and the clock are capsules.
	private void DrawBox(SKCanvas canvas, TaskbarSlot slot, SKRect r, byte alpha)
	{
		_fill.Color = SKColors.White.WithAlpha(alpha);
		SKRect rect;
		float num;
		switch (slot.Kind)
		{
		case TaskbarSlotKind.Start:
		case TaskbarSlotKind.App:
			rect = new SKRect(r.Left + 1f, r.Top + 6f, r.Right - 1f, r.Bottom - 6f);
			num = 10f;
			break;
		case TaskbarSlotKind.Quick:
		case TaskbarSlotKind.Clock:
			rect = new SKRect(r.Left, r.MidY - CapsuleHeight / 2f, r.Right, r.MidY + CapsuleHeight / 2f);
			num = CapsuleHeight / 2f;
			break;
		default:
			rect = new SKRect(r.Left + 1f, r.MidY - CapsuleHeight / 2f, r.Right - 1f, r.MidY + CapsuleHeight / 2f);
			num = 10f;
			break;
		}
		canvas.DrawRoundRect(rect, num, num, _fill);
	}

	private static bool Toggled(TaskbarSlot slot, TaskbarScene scene)
	{
		return slot.Kind switch
		{
			TaskbarSlotKind.TrayMore => scene.TrayExpanded,
			TaskbarSlotKind.Cluster => scene.ClusterOpen,
			TaskbarSlotKind.Clock => scene.Style == BarStyle.Minimal && scene.ClusterOpen,
			_ => false,
		};
	}

	// The macOS dock has no hover fill behind its icons: only the label above says what is under the pointer.
	private static bool HoverFill(TaskbarSlot slot, TaskbarScene scene)
	{
		if (scene.Style == BarStyle.MacOS)
		{
			TaskbarSlotKind kind = slot.Kind;
			if (kind == TaskbarSlotKind.Start || kind == TaskbarSlotKind.App || kind == TaskbarSlotKind.Cluster)
			{
				return false;
			}
		}
		return true;
	}

	private void DrawLabel(SKCanvas canvas, string text, float centreX, float notchTop, float stageWidth)
	{
		float num = MathF.Min(_text.Measure(text, _labelFont) + 24f, 420f);
		float num2 = Math.Clamp(centreX - num / 2f, 8f, MathF.Max(8f, stageWidth - num - 8f));
		SKRect rect = new SKRect(num2, notchTop - 8f - 28f, num2 + num, notchTop - 8f);
		_fill.Color = new SKColor(28, 28, 30);
		canvas.DrawRoundRect(rect, 14f, 14f, _fill);
		_fill.Color = SKColors.White.WithAlpha(238);
		canvas.Save();
		canvas.ClipRect(SKRect.Inflate(rect, -10f, 0f));
		_text.Draw(canvas, text, rect.MidX, rect.MidY + _labelFont.Size * 0.36f, SKTextAlign.Center, _labelFont, _fill);
		canvas.Restore();
	}

	private static SKFont Font(SKFontStyleWeight weight, float size)
	{
		return new SKFont(BrandFonts.ForUi(weight) ?? SKTypeface.FromFamilyName("Segoe UI Variable", weight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright), size)
		{
			Subpixel = true,
			Edging = SKFontEdging.SubpixelAntialias
		};
	}

	// Grouped: Start, apps | tray, chevron, quick settings, clock. Dock and macOS: Start, pinned apps | running apps |
	// "•••" (the divider between the pinned and running apps only when both sides have some). Minimal: Start, apps | clock.
	// The chevron, the "•••" and Minimal's clock open the tray flyout (TrayFlyout); nothing unfolds on the bar. With the
	// tray at the top (scene.TrayOnTop) the bar leaves out the tray, the quick settings and the clock.
	private List<TaskbarSlot> Slots(TaskbarScene scene)
	{
		BarStyle style = scene.Style;
		float width = style switch
		{
			BarStyle.Dock => DockAppSlot,
			BarStyle.MacOS => MacAppSlot,
			_ => AppSlot,
		};
		float width2 = ((style == BarStyle.MacOS) ? MacDividerSlot : DividerSlot);
		List<TaskbarSlot> list = new List<TaskbarSlot>
		{
			new TaskbarSlot(TaskbarSlotKind.Start, width)
		};
		int running = RunningStart(scene);
		for (int i = 0; i < scene.Apps.Count; i++)
		{
			// The Dock's divider between the kept apps and the ones only running, when both sides have some.
			if (i == running && i > 0 && HasAppsDivider(style))
			{
				list.Add(new TaskbarSlot(TaskbarSlotKind.Divider, width2, AppsDividerIndex));
			}
			list.Add(new TaskbarSlot(TaskbarSlotKind.App, width, i));
		}
		bool top = scene.TrayOnTop;
		switch (style)
		{
		case BarStyle.Dock:
		case BarStyle.MacOS:
			// With the tray at the top the dock is apps only, as the Dock is.
			if (!top)
			{
				list.Add(new TaskbarSlot(TaskbarSlotKind.Divider, width2));
				list.Add(new TaskbarSlot(TaskbarSlotKind.Cluster, (style == BarStyle.MacOS) ? MacClusterSlot : ClusterSlot));
			}
			break;
		case BarStyle.Minimal:
			if (!top)
			{
				list.Add(new TaskbarSlot(TaskbarSlotKind.Divider, width2));
				list.Add(new TaskbarSlot(TaskbarSlotKind.Clock, ClockWidth(scene.Now)));
			}
			break;
		default:
			if (!top)
			{
				list.Add(new TaskbarSlot(TaskbarSlotKind.Divider, width2));
				AddCluster(list, scene, clock: true);
			}
			else if (scene.Extras.HasMusic || scene.Extras.Timer != null)
			{
				// The song and the timer are not the tray's: they stay on the bar.
				list.Add(new TaskbarSlot(TaskbarSlotKind.Divider, width2));
				AddExtras(list, scene);
			}
			break;
		}
		return list;
	}

	private void AddExtras(List<TaskbarSlot> list, TaskbarScene scene)
	{
		if (scene.Extras.HasMusic)
		{
			list.Add(new TaskbarSlot(TaskbarSlotKind.Extra, MusicSlot, 0));
		}
		string? timer = scene.Extras.Timer;
		if (timer != null)
		{
			list.Add(new TaskbarSlot(TaskbarSlotKind.Extra, TimerWidth(timer), 1));
		}
	}

	// The right-hand cluster: the song and the timer, the tray, the quick settings capsule and the clock capsule,
	// with one even gap between the groups.
	private void AddCluster(List<TaskbarSlot> list, TaskbarScene scene, bool clock)
	{
		bool first = true;
		TaskbarExtras extras = scene.Extras;
		string? timer = extras.Timer;
		if (extras.HasMusic || timer != null)
		{
			Group();
			if (extras.HasMusic)
			{
				list.Add(new TaskbarSlot(TaskbarSlotKind.Extra, MusicSlot, 0));
			}
			if (timer != null)
			{
				list.Add(new TaskbarSlot(TaskbarSlotKind.Extra, TimerWidth(timer), 1));
			}
		}
		// The icons on the bar, then the chevron. The icons behind it open in the flyout above it, never on the bar: an
		// icon dragged onto the chevron goes there, and one dragged out of the flyout onto the bar comes back.
		var (onBar, _, more) = TrayPlaces(scene.Tray, scene.AllTray, scene.TrayChosen ? int.MaxValue : TrayCap);
		if (onBar.Count > 0 || more)
		{
			Group();
			foreach (int item in onBar)
			{
				list.Add(new TaskbarSlot(TaskbarSlotKind.Tray, TraySlot, item));
			}
			if (more)
			{
				list.Add(new TaskbarSlot(TaskbarSlotKind.TrayMore, MoreSlot));
			}
		}
		Group();
		list.Add(new TaskbarSlot(TaskbarSlotKind.Quick, QuickWidth(scene.Quick)));
		if (clock)
		{
			Group();
			list.Add(new TaskbarSlot(TaskbarSlotKind.Clock, ClockWidth(scene.Now)));
		}
		void Group()
		{
			if (!first)
			{
				list.Add(new TaskbarSlot(TaskbarSlotKind.Gap, GroupGap));
			}
			first = false;
		}
	}

	// Which tray icons sit on the bar, and whether a "•••" is needed: at most three of the icons Windows shows,
	// the rest behind it; all of them while it is open, or when every icon is asked for.
	public static (List<int> Shown, bool More) TrayShown(IReadOnlyList<TrayIconState> tray, bool expanded, bool all)
	{
		var (onBar, behind, more) = TrayPlaces(tray, all, TrayCap);
		if (expanded)
		{
			onBar.AddRange(behind);
		}
		return (Shown: onBar, More: more);
	}

	// Which tray icons sit on the bar (those marked Shown, at most cap of them) and which wait behind the "•••".
	public static (List<int> OnBar, List<int> Behind, bool More) TrayPlaces(IReadOnlyList<TrayIconState> tray, bool all, int cap)
	{
		List<int> onBar = new List<int>(Math.Min(tray.Count, 8));
		List<int> behind = new List<int>();
		for (int i = 0; i < tray.Count; i++)
		{
			if (all || (tray[i].Shown && onBar.Count < cap))
			{
				onBar.Add(i);
			}
			else
			{
				behind.Add(i);
			}
		}
		return (OnBar: onBar, Behind: behind, More: behind.Count > 0);
	}

	// The tray icons that sit on the bar (not behind the "•••") in this scene.
	public static List<int> TrayOnBar(TaskbarScene scene)
	{
		return TrayPlaces(scene.Tray, scene.AllTray, scene.TrayChosen ? int.MaxValue : TrayCap).OnBar;
	}

	// The tray icons kept out (on the bar, or in the top capsule) and those behind the chevron, in this scene.
	public static (List<int> Out, List<int> Behind) TraySplit(TaskbarScene scene)
	{
		var (onBar, behind, _) = TrayPlaces(scene.Tray, scene.AllTray, scene.TrayChosen ? int.MaxValue : TrayCap);
		return (Out: onBar, Behind: behind);
	}

	// The divider between the pinned apps and the running ones carries this index, to tell it from the one before the
	// right-hand cluster.
	public const int AppsDividerIndex = 1;

	// Only the dock styles split the pinned apps from the running ones, as the Dock does; Windows' own bar does not.
	public static bool HasAppsDivider(BarStyle style)
	{
		if (style != BarStyle.Dock)
		{
			return style == BarStyle.MacOS;
		}
		return true;
	}

	// Where the running apps that are not pinned begin (the pinned ones come first); the app count when none run.
	public static int RunningStart(TaskbarScene scene)
	{
		for (int i = 0; i < scene.Apps.Count; i++)
		{
			if (!scene.Apps[i].IsPinned)
			{
				return i;
			}
		}
		return scene.Apps.Count;
	}

	private float TimerWidth(string text)
	{
		return MathF.Ceiling(22f + _text.Measure(text, _timerFont) + 24f);
	}

	// The quick settings capsule: network, volume and (on a laptop) battery glyphs, inset on both sides.
	internal static float QuickWidth(QuickStatus quick, float glyph = GlyphSize, float gap = QuickGlyphGap, float inset = SlotInset)
	{
		int glyphs = quick.HasBattery ? 3 : 2;
		return 2f * inset + glyph * (float)glyphs + gap * (float)(glyphs - 1);
	}

	// The clock shows the time over the short date; the slot is as wide as the longer of the two.
	private void EnsureClock(DateTime now)
	{
		long minute = now.Ticks / TimeSpan.TicksPerMinute;
		CultureInfo currentCulture = CultureInfo.CurrentCulture;
		string language = Moku.Localization.Loc.Current.Code;
		if (minute != _clockMinute || !object.ReferenceEquals(currentCulture, _clockCulture) || language != _clockLanguage)
		{
			_clockMinute = minute;
			_clockCulture = currentCulture;
			_clockLanguage = language;
			_cachedTime = now.ToString("t", currentCulture);
			_cachedDate = ShortDate(now);
			_cachedClockWidth = MathF.Ceiling(MathF.Max(_text.Measure(_cachedTime, _timeFont), _text.Measure(_cachedDate, _dateFont)) + 24f);
		}
	}

	private float ClockWidth(DateTime now)
	{
		EnsureClock(now);
		return _cachedClockWidth;
	}

	private void DrawSlot(SKCanvas canvas, TaskbarSlot slot, SKRect r, TaskbarScene scene, bool hot, bool pressed = false)
	{
		bool flag = scene.Style == BarStyle.MacOS;
		switch (slot.Kind)
		{
		case TaskbarSlotKind.Start:
			if (flag)
			{
				DrawStartTile(canvas, r, hot, pressed);
			}
			else
			{
				DrawStart(canvas, r, hot);
			}
			break;
		case TaskbarSlotKind.App:
			DrawApp(canvas, r, scene.Apps[slot.Index], scene, pressed && flag);
			break;
		case TaskbarSlotKind.Divider:
			DrawDivider(canvas, r, scene.Style, slot.Index == AppsDividerIndex);
			break;
		case TaskbarSlotKind.Extra:
			if (slot.Index == 0)
			{
				DrawMusic(canvas, r, scene.Extras);
			}
			else
			{
				DrawTimer(canvas, r, scene.Extras.Timer ?? "");
			}
			break;
		case TaskbarSlotKind.Tray:
			DrawTrayIcon(canvas, r, scene.Tray[slot.Index], hot);
			break;
		case TaskbarSlotKind.TrayMore:
			// A chevron pointing where the flyout opens, as Windows 11's overflow button does.
			Lucide.Draw(canvas, LucideIcon.ChevronUp, r.MidX, r.MidY, 16f, (hot || scene.TrayExpanded) ? Ink : SoftInk);
			break;
		case TaskbarSlotKind.Cluster:
			DrawDots(canvas, r, (hot || scene.ClusterOpen) ? Ink : SoftInk);
			break;
		case TaskbarSlotKind.Quick:
			DrawQuick(canvas, r, scene.Quick);
			break;
		case TaskbarSlotKind.Clock:
			DrawClock(canvas, r, scene.Now);
			break;
		case TaskbarSlotKind.Gap:
			break;
		}
	}

	// Start is Moku's own mark rather than Windows' logo: the brand's capsule with its one pixel beside it, monochrome,
	// soft at rest and full white under the pointer, about as wide as a tray glyph.
	private void DrawStart(SKCanvas canvas, SKRect r, bool hot, float size = StartGlyph)
	{
		DrawMokuMark(canvas, r.MidX, r.MidY, size * 1.45f, hot ? Ink : SoftInk, _fill, _scale);
	}

	// The brand mark: a capsule and a square pixel of the capsule's height, a small gap between them (the app icon's
	// proportions: 46 : 17 capsule, 7 gap, 16 pixel), centred on (cx, cy) and snapped to whole pixels.
	internal static void DrawMokuMark(SKCanvas canvas, float cx, float cy, float width, SKColor color, SKPaint fill, float scale)
	{
		float h = MathF.Max(3f, Snap(width / 4.05f, scale));
		float capsule = Snap(h * 2.7f, scale);
		float gap = MathF.Max(1f / scale, Snap(h * 0.42f, scale));
		float pixel = h;
		float total = capsule + gap + pixel;
		float left = Snap(cx - total / 2f, scale);
		float top = Snap(cy - h / 2f, scale);
		fill.Color = color;
		canvas.DrawRoundRect(new SKRect(left, top, left + capsule, top + h), h / 2f, h / 2f, fill);
		float px = left + capsule + gap;
		canvas.DrawRoundRect(new SKRect(px, top, px + pixel, top + h), h * 0.22f, h * 0.22f, fill);
	}

	// On the macOS dock Start is a tile the size of an app icon, so it reads as the dock's first item.
	private void DrawStartTile(SKCanvas canvas, SKRect r, bool hot, bool pressed)
	{
		SKRect sKRect = Snap(SKRect.Create(r.MidX - MacAppIconSize / 2f, r.MidY - MacAppIconSize / 2f, MacAppIconSize, MacAppIconSize), _scale);
		using (SKPath path = ContinuousRect(sKRect, MacAppIconSize * 0.225f))
		{
			_fill.Color = SKColors.White.WithAlpha((byte)(pressed ? 16 : 26));
			canvas.DrawPath(path, _fill);
		}
		DrawStart(canvas, sKRect, hot && !pressed, 16f);
	}

	private void DrawDots(SKCanvas canvas, SKRect r, SKColor color)
	{
		_fill.Color = color;
		for (int i = -1; i <= 1; i++)
		{
			canvas.DrawCircle(r.MidX + (float)i * 5f, r.MidY, 1.4f, _fill);
		}
	}

	private void DrawApp(SKCanvas canvas, SKRect r, TaskbarApp app, TaskbarScene scene, bool pressed = false, bool lifted = false)
	{
		bool flag = scene.Style == BarStyle.MacOS;
		float num2 = AppIconFor(scene.Style);
		SKRect box = Snap(SKRect.Create(r.MidX - num2 / 2f, r.MidY - num2 / 2f - (flag ? 0f : 2f), num2, num2), _scale);
		if (scene.AppIcons.TryGetValue(app.AppKey, out SKImage value))
		{
			DrawIcon(canvas, value, box, pressed ? _pressedPaint : null);
		}
		else if (scene.IconLoading(app.AppKey))
		{
			DrawTile(canvas, box);
		}
		else
		{
			DrawLetter(canvas, box, app.Name);
		}
		// A held icon leaves its running mark behind, as the Dock's does.
		if (!app.IsRunning || lifted)
		{
			return;
		}
		TaskProgress progress = app.Progress;
		if (progress.Kind != 0)
		{
			DrawProgress(canvas, r, progress, flag ? (box.Bottom + 3f) : (r.Bottom - 6.5f));
			return;
		}
		if (flag)
		{
			// The Dock's running dot: 4 px, just under the icon; the app in front a little brighter.
			_fill.Color = (app.IsFlashing ? FlashColor : SKColors.White.WithAlpha((byte)(app.IsActive ? 242 : 179)));
			canvas.DrawCircle(r.MidX, box.Bottom + 4.5f, 2f, _fill);
			return;
		}
		float num = (app.IsActive ? 16f : 6f);
		SKColor color = (app.IsFlashing ? FlashColor : (app.IsActive ? AccentOnBar : SoftInk));
		_fill.Color = color;
		canvas.DrawRoundRect(SKRect.Create(r.MidX - num / 2f, r.Bottom - 6.5f, num, 3f), 1.5f, 1.5f, _fill);
	}

	private void DrawProgress(SKCanvas canvas, SKRect r, TaskProgress progress, float top)
	{
		SKRect rect = SKRect.Create(r.MidX - 12f, top, 24f, 3f);
		SKColor color = progress.Kind switch
		{
			TaskProgressKind.Failed => FailedColor, 
			TaskProgressKind.Paused => FlashColor, 
			_ => AccentOnBar, 
		};
		if (progress.Kind == TaskProgressKind.Busy)
		{
			_fill.Color = color;
			for (int i = -1; i <= 1; i++)
			{
				canvas.DrawCircle(rect.MidX + (float)i * 7f, rect.MidY, 1.5f, _fill);
			}
		}
		else
		{
			_fill.Color = SKColors.White.WithAlpha(56);
			canvas.DrawRoundRect(rect, 1.5f, 1.5f, _fill);
			float width = MathF.Max(3f, rect.Width * Math.Clamp(progress.Fraction, 0f, 1f));
			_fill.Color = color;
			canvas.DrawRoundRect(SKRect.Create(rect.Left, rect.Top, width, rect.Height), 1.5f, 1.5f, _fill);
		}
	}

	private void DrawLetter(SKCanvas canvas, SKRect box, string name)
	{
		DrawTile(canvas, box);
		string text = ((name.Length > 0) ? char.ToUpperInvariant(name[0]).ToString() : "?");
		_fill.Color = Ink;
		SKFont sKFont = ((box.Width >= 36f) ? _bigLetterFont : _letterFont);
		_text.Draw(canvas, text, box.MidX, box.MidY + sKFont.Size * 0.36f, SKTextAlign.Center, sKFont, _fill);
	}

	private void DrawTile(SKCanvas canvas, SKRect box)
	{
		_fill.Color = SKColors.White.WithAlpha(38);
		canvas.DrawRoundRect(box, box.Width * 0.29f, box.Width * 0.29f, _fill);
	}

	// Grouped and Minimal keep a short tick. The dock styles draw the Dock's separator: one faint hairline as tall as the
	// bar less a little padding, centred on the icons and snapped to whole pixels so it stays crisp.
	private void DrawDivider(SKCanvas canvas, SKRect r, BarStyle style, bool meaningful = false)
	{
		if (!HasAppsDivider(style))
		{
			_stroke.Color = SKColors.White.WithAlpha(42);
			_stroke.StrokeWidth = 1f;
			canvas.DrawLine(r.MidX, r.MidY - 11f, r.MidX, r.MidY + 11f, _stroke);
			return;
		}
		float pixels = MathF.Max(1f, MathF.Round(_scale));
		float x = (MathF.Floor(r.MidX * _scale) + pixels / 2f) / _scale;
		float mid = r.MidY - ((style == BarStyle.MacOS) ? 0f : 2f);
		float half = r.Height / 2f - DividerPadding;
		if (style == BarStyle.MacOS)
		{
			// The floating Dock's separator: a soft rounded bar a little shorter than the icons, as before the Dock's Trash.
			float w = MathF.Max(1.5f, 2f * pixels / _scale);
			float left = Snap(r.MidX - w / 2f, _scale);
			half = MathF.Min(half, MacAppIconSize / 2f - 2f);
			_fill.Color = SKColors.White.WithAlpha(meaningful ? MeaningfulDividerMac : (byte)64);
			canvas.DrawRoundRect(new SKRect(left, mid - half, left + w, mid + half), w / 2f, w / 2f, _fill);
			return;
		}
		_stroke.Color = SKColors.White.WithAlpha(meaningful ? MeaningfulDividerEdge : (byte)58);
		_stroke.StrokeWidth = pixels / _scale;
		canvas.DrawLine(x, mid - half, x, mid + half, _stroke);
	}

	private const float DividerPadding = 8f;

	private void DrawMusic(SKCanvas canvas, SKRect r, TaskbarExtras extras)
	{
		SKRect sKRect = Snap(SKRect.Create(r.Left + 6f, r.MidY - 14f, 28f, 28f), _scale);
		SKImage artwork = extras.Artwork;
		if (artwork != null)
		{
			canvas.Save();
			_clipRRect.SetRect(sKRect, 7f, 7f);
			canvas.ClipRoundRect(_clipRRect, SKClipOperation.Intersect, antialias: true);
			canvas.DrawImage(artwork, sKRect, new SKSamplingOptions(SKCubicResampler.Mitchell));
			canvas.Restore();
		}
		else
		{
			_fill.Color = SKColors.White.WithAlpha(34);
			canvas.DrawRoundRect(sKRect, 7f, 7f, _fill);
			Lucide.Draw(canvas, LucideIcon.Music, sKRect.MidX, sKRect.MidY, 14f, SoftInk);
		}
		Lucide.Draw(canvas, extras.Playing ? LucideIcon.Pause : LucideIcon.Play, sKRect.Right + 11f, r.MidY, 14f, Ink, filled: true);
	}

	private void DrawTimer(SKCanvas canvas, SKRect r, string text)
	{
		Lucide.Draw(canvas, LucideIcon.Timer, r.Left + 12f + 8f, r.MidY, 16f, AccentOnBar);
		_fill.Color = Ink;
		_text.Draw(canvas, text, r.Left + 12f + 16f + 6f, r.MidY + _timerFont.Size * 0.36f, SKTextAlign.Left, _timerFont, _fill);
	}

	private void DrawIcon(SKCanvas canvas, SKImage icon, SKRect box, SKPaint? paint = null)
	{
		SKSamplingOptions sampling = ((Math.Abs((float)icon.Width - box.Width * _scale) < 0.5f && Math.Abs((float)icon.Height - box.Height * _scale) < 0.5f) ? new SKSamplingOptions(SKFilterMode.Nearest) : new SKSamplingOptions(SKCubicResampler.Mitchell));
		canvas.DrawImage(icon, box, sampling, paint ?? _iconPaint);
	}

	private void DrawTrayIcon(SKCanvas canvas, SKRect r, TrayIconState icon, bool hot)
	{
		SKRect box = Snap(SKRect.Create(r.MidX - TrayIconSize / 2f, r.MidY - TrayIconSize / 2f, TrayIconSize, TrayIconSize), _scale);
		SKImage icon2 = icon.Icon;
		if (icon2 != null)
		{
			DrawIcon(canvas, icon2, box, hot ? _iconPaint : _trayPaint);
			return;
		}
		_fill.Color = SoftInk;
		canvas.DrawCircle(box.MidX, box.MidY, 3f, _fill);
	}

	internal static void DrawQuick(SKCanvas canvas, SKRect r, QuickStatus quick, float glyph = GlyphSize, float gap = QuickGlyphGap, float inset = SlotInset)
	{
		float step = glyph + gap;
		float num = r.Left + inset + glyph / 2f;
		Lucide.Draw(canvas, NetworkIcon(quick.Network), num, r.MidY, glyph, (quick.Network.Kind == NetworkKind.None) ? SoftInk : Ink);
		num += step;
		LucideIcon icon = ((quick.Muted || quick.Volume <= 0.001f) ? LucideIcon.VolumeX : ((quick.Volume < 0.5f) ? LucideIcon.Volume1 : LucideIcon.Volume));
		Lucide.Draw(canvas, icon, num, r.MidY, glyph, Ink);
		if (quick.HasBattery)
		{
			num += step;
			Lucide.Draw(canvas, quick.Charging ? LucideIcon.BatteryCharging : LucideIcon.Battery, num, r.MidY, glyph, (quick.BatteryPercent <= 15 && !quick.Charging) ? FlashColor : Ink);
		}
	}

	internal static LucideIcon NetworkIcon(NetworkSnapshot network)
	{
		switch (network.Kind)
		{
		case NetworkKind.Ethernet:
			return LucideIcon.EthernetPort;
		case NetworkKind.Wifi:
		{
			int bars = network.Bars;
			return (bars >= 4) ? LucideIcon.Wifi : ((bars < 2) ? LucideIcon.WifiLow : LucideIcon.WifiHigh);
		}
		case NetworkKind.Other:
			return LucideIcon.Globe;
		default:
			return LucideIcon.WifiOff;
		}
	}

	// The time over the short date, Windows 11's way, where the bar is tall enough; otherwise the time alone.
	private void DrawClock(SKCanvas canvas, SKRect r, DateTime now)
	{
		EnsureClock(now);
		_fill.Color = Ink;
		if (r.Height < 40f || _cachedDate.Length == 0)
		{
			_text.Draw(canvas, _cachedTime, r.MidX, r.MidY + _timeFont.Size * 0.36f, SKTextAlign.Center, _timeFont, _fill);
			return;
		}
		_text.Draw(canvas, _cachedTime, r.MidX, r.MidY - 2f, SKTextAlign.Center, _timeFont, _fill);
		_fill.Color = SoftInk;
		_text.Draw(canvas, _cachedDate, r.MidX, r.MidY + 12f, SKTextAlign.Center, _dateFont, _fill);
	}

	public void Dispose()
	{
		_glassShader?.Dispose();
		_glassShader = null;
		_notchPath?.Dispose();
		_notchPath = null;
		_clipRRect.Dispose();
		_fill.Dispose();
		_stroke.Dispose();
		_iconPaint.Dispose();
		_trayPaint.Dispose();
		_restingTray.Dispose();
		_pressedPaint.Dispose();
		_pressedIcon.Dispose();
		_shadow.Dispose();
		_fadePaint.Dispose();
		_softShadow.Dispose();
		_contactShadow.Dispose();
		_liftShadow.Dispose();
		_bigLetterFont.Dispose();
		_text.Dispose();
		_timeFont.Dispose();
		_dateFont.Dispose();
		_labelFont.Dispose();
		_timerFont.Dispose();
		_letterFont.Dispose();
	}
}
