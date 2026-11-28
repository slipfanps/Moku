using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using Moku.Configuration;
using Moku.Core.Accessibility;
using Moku.Core.Media;
using Moku.Core.Text;
using Moku.Localization;
using Moku.Platform;
using Moku.Scene;
using SkiaSharp;

namespace Moku.Services;

internal sealed class LyricsDrawer : SkiaDrawer
{
	private sealed record PlacedLine(int Index, string[] Rows, float Top, float Height, SKTypeface Face);

	private readonly record struct Frame(SKRect Card, SKRect Header, SKRect Art, SKRect Close, SKRect Body, SKRect Bar, SKRect TurnOn, float Scale);

	private enum Part
	{
		None,
		Header,
		Close,
		TurnOn,
		Line
	}

	private const int FrameMs = 33;

	private const double ManualScrollSeconds = 4.0;

	private const double PlayingIdleSeconds = 0.25;

	private const double PausedIdleSeconds = 1.0;

	private static readonly SKTypeface BoldFace = BrandFonts.Geist(SKFontStyleWeight.Bold) ?? SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold) ?? SKTypeface.Default;

	private static readonly SKTypeface PlainFace = BrandFonts.Geist(SKFontStyleWeight.Normal) ?? SKTypeface.FromFamilyName("Segoe UI") ?? SKTypeface.Default;

	private readonly Func<LyricsView> _source;

	private readonly Action _turnOn;

	private readonly Action<double> _seek;

	private readonly SKPaint _fill = new SKPaint
	{
		IsAntialias = true
	};

	private readonly SKPaint _ink = new SKPaint
	{
		IsAntialias = true
	};

	private readonly SKPaint _stroke = new SKPaint
	{
		IsAntialias = true,
		Style = SKPaintStyle.Stroke,
		StrokeCap = SKStrokeCap.Round
	};

	private readonly SKPaint _image = new SKPaint
	{
		IsAntialias = true
	};

	private SKImage? _art;

	private SKImage? _backdrop;

	private ArtPalette _palette = ArtPalette.Default;

	private SKColor _background = ToSk(ArtPalette.Default.Background);

	private SKColor _accent = ToSk(ArtPalette.Default.Accent);

	private Timer? _tick;

	private int _tickPosted;

	private double _wakeAt;

	private bool _moving;

	private LyricsView? _painted;

	private static readonly Dictionary<int, SKTypeface> FallbackFaces = new Dictionary<int, SKTypeface>();

	private readonly Dictionary<(SKTypeface Face, float Size), SKFont> _fonts = new Dictionary<(SKTypeface, float), SKFont>();

	private FallbackText _text = new FallbackText();

	private LyricSheet? _laidOutFor;

	private float _laidOutWidth;

	private List<PlacedLine> _lines = new List<PlacedLine>();

	private float _scroll;

	private float _manualScroll;

	private double _manualUntil;

	private int _hoverLine = -1;

	private Part _hover;

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private const float HeaderHeightDip = 76f;

	private const float PadDip = 22f;

	private const float RowDip = 31f;

	private const float LineGapDip = 14f;

	private const float FontDip = 23f;

	private const int IdleTickMs = 200;

	private int _tickMs = 33;

	private SKRect _turnOnRect;

	private float _placedAnchor;

	protected override string Name => "Lyrics drawer";

	protected override int DefaultWidth => 380;

	protected override int DefaultHeight => 540;

	protected override int MinWidth => 260;

	protected override int MinHeight => 280;

	protected override float HeaderDip => 76f;

	public LyricsDrawer(Func<LyricsView> source, Action turnOn, Action<double> seek)
	{
		_source = source;
		_turnOn = turnOn;
		_seek = seek;
	}

	protected override RECT DefaultPlace(RECT island, double scale, RECT work)
	{
		double num = (double)DefaultWidth * scale;
		double val = (double)DefaultHeight * scale;
		double x = Math.Clamp((double)(island.Left + island.Right) / 2.0 - num / 2.0, (double)work.Left + 8.0 * scale, (double)work.Right - num - 8.0 * scale);
		double num2 = Math.Max((double)work.Top + 8.0 * scale, (double)island.Bottom + 10.0 * scale);
		val = Math.Min(val, Math.Max((double)MinHeight * scale, (double)work.Bottom - num2 - 16.0 * scale));
		return ChatDrawer.Bounds(x, num2, num, val);
	}

	public void SetArtwork(SKImage? copy)
	{
		UiThread.Post(delegate
		{
			_art?.Dispose();
			_art = copy;
			_palette = ((copy == null) ? ArtPalette.Default : PaletteOf(copy));
			DropBackdrop();
			if (base.IsOpen)
			{
				Draw();
			}
		});
	}

	protected override void Opened()
	{
		_scroll = float.NaN;
		_manualUntil = 0.0;
		_wakeAt = 0.0;
		_tickMs = 33;
		_tick?.Change(33, 33);
		if (_tick != null)
		{
			return;
		}
		_tick = new Timer(delegate
		{
			if (Interlocked.Exchange(ref _tickPosted, 1) == 0)
			{
				UiThread.Post(Tick);
			}
		}, null, 33, 33);
	}

	private void Pace(bool idle)
	{
		int num = (idle ? 200 : 33);
		if (_tick == null || num == _tickMs)
		{
			return;
		}
		_tickMs = num;
		try
		{
			_tick.Change(num, num);
		}
		catch (ObjectDisposedException)
		{
		}
	}

	private void Tick()
	{
		Volatile.Write(ref _tickPosted, 0);
		if (!base.IsOpen)
		{
			_tick?.Dispose();
			_tick = null;
		}
		else if (!(_clock.Elapsed.TotalSeconds < _wakeAt) || !(_painted == _source()))
		{
			Draw();
		}
	}

	private SKFont FontFor(SKTypeface face, float size)
	{
		(SKTypeface, float) key = (face, MathF.Round(size, 2));
		if (!_fonts.TryGetValue(key, out SKFont value))
		{
			if (_fonts.Count > 32)
			{
				ClearFonts();
			}
			value = (_fonts[key] = new SKFont(face, key.Item2));
		}
		return value;
	}

	private void ClearFonts()
	{
		foreach (SKFont value in _fonts.Values)
		{
			value.Dispose();
		}
		_fonts.Clear();
	}

	protected override void TornDown()
	{
		DropBackdrop();
		ClearFonts();
		_text.Dispose();
		_text = new FallbackText();
		_laidOutFor = null;
	}

	protected override void SizeChanged()
	{
		DropBackdrop();
		ClearFonts();
		_laidOutFor = null;
		_wakeAt = 0.0;
	}

	private void DropBackdrop()
	{
		_backdrop?.Dispose();
		_backdrop = null;
	}

	private static ArtPalette PaletteOf(SKImage art)
	{
		try
		{
			using SKBitmap sKBitmap = new SKBitmap(24, 24, SKColorType.Rgba8888, SKAlphaType.Premul);
			using (SKCanvas sKCanvas = new SKCanvas(sKBitmap))
			{
				sKCanvas.DrawImage(art, new SKRect(0f, 0f, 24f, 24f), new SKSamplingOptions(SKFilterMode.Linear));
			}
			Rgb[] array = new Rgb[576];
			for (int i = 0; i < 24; i++)
			{
				for (int j = 0; j < 24; j++)
				{
					SKColor pixel = sKBitmap.GetPixel(j, i);
					array[i * 24 + j] = new Rgb(pixel.Red, pixel.Green, pixel.Blue);
				}
			}
			return ArtPalette.From(array);
		}
		catch (Exception ex)
		{
			Log.Write("Lyrics palette: " + ex.Message);
			return ArtPalette.Default;
		}
	}

	private static SKColor ToSk(Rgb c)
	{
		return new SKColor(c.R, c.G, c.B);
	}

	private SKImage? Backdrop(int width, int height)
	{
		if (_backdrop != null || _art == null || width <= 0 || height <= 0)
		{
			return _backdrop;
		}
		try
		{
			SKImageInfo info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
			using SKSurface sKSurface = SKSurface.Create(info);
			SKCanvas canvas = sKSurface.Canvas;
			canvas.Clear(_background);
			float num = Math.Max((float)width / (float)_art.Width, (float)height / (float)_art.Height) * 1.25f;
			float num2 = (float)_art.Width * num;
			float num3 = (float)_art.Height * num;
			using SKPaint paint = new SKPaint
			{
				ImageFilter = SKImageFilter.CreateBlur((float)width / 7f, (float)width / 7f),
				IsAntialias = true
			};
			canvas.DrawImage(_art, SKRect.Create(((float)width - num2) / 2f, ((float)height - num3) / 2f, num2, num3), new SKSamplingOptions(SKFilterMode.Linear), paint);
			using SKShader shader = SKShader.CreateLinearGradient(new SKPoint(0f, 0f), new SKPoint(0f, height), new SKColor[3]
			{
				_background.WithAlpha(176),
				_background.WithAlpha(216),
				_background.WithAlpha(242)
			}, new float[3] { 0f, 0.55f, 1f }, SKShaderTileMode.Clamp);
			using SKPaint paint2 = new SKPaint
			{
				Shader = shader
			};
			canvas.DrawRect(info.Rect, paint2);
			_backdrop = sKSurface.Snapshot();
		}
		catch (Exception ex)
		{
			Log.Write("Lyrics backdrop: " + ex.Message);
		}
		return _backdrop;
	}

	private Frame Layout()
	{
		float num = (float)base.Scale;
		float num2 = base.Window?.Width ?? 0;
		float num3 = base.Window?.Height ?? 0;
		SKRect header = new SKRect(0f, 0f, num2, 76f * num);
		SKRect art = SKRect.Create(22f * num, 16f * num, 44f * num, 44f * num);
		float num4 = 26f * num;
		SKRect close = SKRect.Create(num2 - 14f * num - num4, 14f * num, num4, num4);
		SKRect bar = new SKRect(22f * num, num3 - 22f * num, num2 - 22f * num, num3 - 19f * num);
		SKRect body = new SKRect(22f * num, header.Bottom, num2 - 22f * num, bar.Top - 14f * num);
		SKRect turnOn = SKRect.Create(num2 / 2f - 80f * num, body.MidY + 46f * num, 160f * num, 34f * num);
		return new Frame(new SKRect(0f, 0f, num2, num3), header, art, close, body, bar, turnOn, num);
	}

	private List<PlacedLine> LayOut(LyricSheet sheet, float width, float s)
	{
		if ((object)sheet == _laidOutFor && Math.Abs(width - _laidOutWidth) < 0.5f)
		{
			return _lines;
		}
		List<PlacedLine> list = new List<PlacedLine>(sheet.Lines.Count);
		float num = 0f;
		for (int i = 0; i < sheet.Lines.Count; i++)
		{
			string text = ((sheet.Lines[i].Text.Length > 0) ? sheet.Lines[i].Text : "♪");
			SKTypeface sKTypeface = FaceFor(text);
			using SKFont font = new SKFont(sKTypeface, 23f * s);
			string[] array = Wrap(text, font, width);
			float num2 = (float)array.Length * 31f * s;
			list.Add(new PlacedLine(i, array, num, num2, sKTypeface));
			num += num2 + 14f * s;
		}
		_lines = list;
		_laidOutFor = sheet;
		_laidOutWidth = width;
		return list;
	}

	private static SKTypeface FaceFor(string text)
	{
		foreach (Rune item in text.EnumerateRunes())
		{
			if (item.Value < 592 || char.IsWhiteSpace((char)Math.Min(item.Value, 65535)))
			{
				continue;
			}
			lock (FallbackFaces)
			{
				if (!FallbackFaces.TryGetValue(item.Value, out SKTypeface value))
				{
					using SKFont sKFont = new SKFont(BoldFace);
					value = (sKFont.ContainsGlyph(item.Value) ? BoldFace : (SKFontManager.Default.MatchCharacter("Segoe UI", SKFontStyle.Bold, null, item.Value) ?? BoldFace));
					if (FallbackFaces.Count < 512)
					{
						FallbackFaces[item.Value] = value;
					}
				}
				if (value != BoldFace)
				{
					return value;
				}
			}
		}
		return BoldFace;
	}

	private string[] Wrap(string text, SKFont font, float width)
	{
		string[] array = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (array.Length == 0)
		{
			return new string[1] { text };
		}
		List<string> list = new List<string>();
		string text2 = "";
		string[] array2 = array;
		foreach (string text3 in array2)
		{
			string text4 = ((text2.Length == 0) ? text3 : (text2 + " " + text3));
			if (text2.Length > 0 && _text.Measure(text4, font) > width)
			{
				list.Add(text2);
				text2 = text3;
			}
			else
			{
				text2 = text4;
			}
		}
		if (text2.Length > 0)
		{
			list.Add(text2);
		}
		return list.ToArray();
	}

	protected override void Paint(SKCanvas canvas)
	{
		Frame l = Layout();
		float scale = l.Scale;
		LyricsView lyricsView = (_painted = _source());
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		canvas.Clear(SKColors.Transparent);
		SKColor sKColor = ToSk(_palette.Background);
		SKColor sKColor2 = ToSk(_palette.Accent);
		_background = Ease(_background, sKColor, 0.12f);
		_accent = Ease(_accent, sKColor2, 0.12f);
		_moving = !Near(_background, sKColor) || !Near(_accent, sKColor2);
		_wakeAt = totalSeconds + (lyricsView.Media.IsPlaying ? 0.25 : 1.0);
		float num = 22f * scale;
		using SKRoundRect rect = new SKRoundRect(l.Card, num);
		canvas.Save();
		canvas.ClipRoundRect(rect, SKClipOperation.Intersect, antialias: true);
		_fill.Color = _background;
		canvas.DrawRect(l.Card, _fill);
		SKImage sKImage = Backdrop((int)l.Card.Width, (int)l.Card.Height);
		if (sKImage != null)
		{
			canvas.DrawImage(sKImage, 0f, 0f, _image);
		}
		DrawHeader(canvas, l, lyricsView);
		MediaSnapshot media = lyricsView.Media;
		if (!lyricsView.Enabled)
		{
			DrawMessage(canvas, l, Loc.T("Lyrics are off"), Loc.T("Turn them on to see the words of whatever is playing. The title, artist, album and length go to LRCLIB (lrclib.net) to find them; nothing else."), withButton: true);
		}
		else if (!media.HasSession)
		{
			DrawMessage(canvas, l, Loc.T("Nothing is playing"), Loc.T("Play a song and its lyrics show up here."), withButton: false);
		}
		else if (!lyricsView.MusicSource)
		{
			DrawMessage(canvas, l, Loc.T("Lyrics are for music apps"), Loc.T("Videos often start with an intro or are cut differently, so lyrics can't keep time with them. Play the song in Spotify, YouTube Music, SoundCloud, Apple Music or Amazon Music."), withButton: false);
		}
		else if (!media.Timeline.HasDuration)
		{
			DrawMessage(canvas, l, Loc.T("No timing from this player"), Loc.T("This app doesn't say where in the song it is, so the lyrics can't follow along."), withButton: false);
		}
		else if (lyricsView.Lyrics.Failed)
		{
			DrawMessage(canvas, l, Loc.T("Couldn't reach the lyrics library"), Loc.T("LRCLIB isn't answering right now. Trying again in a moment."), withButton: false);
		}
		else if (lyricsView.Lyrics.Pending || lyricsView.Lyrics.Key.Length == 0)
		{
			DrawMessage(canvas, l, Loc.T("Finding the lyrics…"), "", withButton: false);
		}
		else
		{
			LyricSheet sheet = lyricsView.Lyrics.Sheet;
			if ((object)sheet == null || !sheet.Synced)
			{
				DrawMessage(canvas, l, Loc.T("No synced lyrics for this song"), Loc.T("LRCLIB doesn't have this one yet."), withButton: false);
			}
			else
			{
				DrawLyrics(canvas, l, sheet, media, totalSeconds);
			}
		}
		DrawProgress(canvas, l, media);
		canvas.Restore();
		if (_moving || totalSeconds < _manualUntil)
		{
			_wakeAt = 0.0;
		}
		Pace(_wakeAt > 0.0 && !lyricsView.Media.IsPlaying);
		_stroke.StrokeWidth = 1f * scale;
		_stroke.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 31);
		canvas.DrawRoundRect(SKRect.Inflate(l.Card, -0.5f, -0.5f), num - 0.5f, _stroke);
	}

	private void DrawHeader(SKCanvas canvas, Frame l, LyricsView view)
	{
		float scale = l.Scale;
		MediaSnapshot media = view.Media;
		if (_art != null)
		{
			canvas.Save();
			canvas.ClipRoundRect(l.Art, 10f * scale, SKClipOperation.Intersect, antialias: true);
			canvas.DrawImage(_art, l.Art, new SKSamplingOptions(SKFilterMode.Linear), _image);
			canvas.Restore();
		}
		else
		{
			_fill.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 26);
			canvas.DrawRoundRect(l.Art, 10f * scale, _fill);
		}
		float num = l.Art.Right + 12f * scale;
		float num2 = l.Close.Left - 10f * scale;
		SKFont font = FontFor(FaceFor(media.Title), 15f * scale);
		SKFont font2 = FontFor(PlainFace, 13f * scale);
		_ink.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 242);
		_text.Draw(canvas, Ellipsize(media.HasSession ? media.Title : Loc.T("Lyrics"), font, num2 - num), num, l.Art.MidY - 3f * scale, SKTextAlign.Left, font, _ink);
		_ink.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 153);
		_text.Draw(canvas, Ellipsize(media.Artist, font2, num2 - num), num, l.Art.MidY + 15f * scale, SKTextAlign.Left, font2, _ink);
		if (_hover == Part.Close)
		{
			_fill.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 38);
			canvas.DrawCircle(l.Close.MidX, l.Close.MidY, l.Close.Width / 2f, _fill);
		}
		_stroke.StrokeWidth = 1.6f * scale;
		_stroke.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 204);
		float num3 = 4.5f * scale;
		canvas.DrawLine(l.Close.MidX - num3, l.Close.MidY - num3, l.Close.MidX + num3, l.Close.MidY + num3, _stroke);
		canvas.DrawLine(l.Close.MidX + num3, l.Close.MidY - num3, l.Close.MidX - num3, l.Close.MidY + num3, _stroke);
	}

	private void DrawMessage(SKCanvas canvas, Frame l, string title, string detail, bool withButton)
	{
		float scale = l.Scale;
		using SKFont font = new SKFont(BoldFace, 17f * scale);
		using SKFont font2 = new SKFont(PlainFace, 13f * scale);
		_ink.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 230);
		_text.Draw(canvas, title, l.Body.MidX, l.Body.MidY - 10f * scale, SKTextAlign.Center, font, _ink);
		if (detail.Length > 0)
		{
			_ink.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 153);
			float num = l.Body.MidY + 14f * scale;
			string[] array = Wrap(detail, font2, l.Body.Width - 20f * scale);
			foreach (string text in array)
			{
				_text.Draw(canvas, text, l.Body.MidX, num, SKTextAlign.Center, font2, _ink);
				num += 18f * scale;
			}
		}
		if (!withButton)
		{
			return;
		}
		SKRect turnOn = l.TurnOn;
		turnOn.Offset(0f, (float)Math.Max(0, Wrap(detail, font2, l.Body.Width - 20f * scale).Length - 2) * 18f * scale);
		_fill.Color = ((_hover == Part.TurnOn) ? _accent : _accent.WithAlpha(224));
		canvas.DrawRoundRect(turnOn, turnOn.Height / 2f, _fill);
		_ink.Color = ((Value(_accent) > 0.6f) ? new SKColor(16, 16, 18) : SKColors.White);
		using SKFont font3 = new SKFont(BoldFace, 13f * scale);
		_text.Draw(canvas, Loc.T("Turn on lyrics"), turnOn.MidX, turnOn.MidY + 4.5f * scale, SKTextAlign.Center, font3, _ink);
		_turnOnRect = turnOn;
	}

	private void DrawLyrics(SKCanvas canvas, Frame l, LyricSheet sheet, MediaSnapshot media, double now)
	{
		float scale = l.Scale;
		List<PlacedLine> list = LayOut(sheet, l.Body.Width, scale);
		if (list.Count == 0)
		{
			return;
		}
		TimeSpan timeSpan = media.Timeline.PositionAt(DateTimeOffset.Now);
		int num = Math.Max(0, sheet.IndexAt(timeSpan));
		int num2 = sheet.IndexAt(timeSpan) + 1;
		double rate = media.Timeline.Rate;
		if (media.IsPlaying && rate > 0.0 && num2 < sheet.Lines.Count)
		{
			_wakeAt = Math.Min(_wakeAt, now + Math.Max(0.0, (sheet.Lines[num2].At - timeSpan).TotalSeconds / rate));
		}
		float num3 = l.Body.Top + l.Body.Height * 0.4f;
		float num4 = list[num].Top + list[num].Height / 2f;
		if (float.IsNaN(_scroll))
		{
			_scroll = num4;
		}
		if (now < _manualUntil)
		{
			num4 = _manualScroll;
		}
		_scroll += (num4 - _scroll) * 0.16f;
		if (Math.Abs(num4 - _scroll) > 0.5f)
		{
			_moving = true;
		}
		canvas.Save();
		canvas.ClipRect(l.Body);
		foreach (PlacedLine item in list)
		{
			float num5 = num3 + item.Top - _scroll;
			if (num5 + item.Height < l.Body.Top - 40f * scale || num5 > l.Body.Bottom + 40f * scale)
			{
				continue;
			}
			int num6 = Math.Abs(item.Index - num);
			bool flag = item.Index == num;
			float num7 = Math.Clamp(Math.Min(num5 + item.Height - l.Body.Top, l.Body.Bottom - num5) / (60f * scale), 0f, 1f);
			float num8 = (flag ? 1f : MathF.Max(0.16f, 0.5f - (float)num6 * 0.1f));
			if (item.Index == _hoverLine && !flag)
			{
				num8 = MathF.Min(1f, num8 + 0.25f);
			}
			num8 *= num7;
			if (num8 <= 0.01f)
			{
				continue;
			}
			SKFont font = FontFor(item.Face, 23f * scale * (flag ? 1f : 0.92f));
			_ink.Color = (flag ? Ease(SKColors.White, _accent, 0.25f) : SKColors.White).WithAlpha((byte)(255f * num8));
			float num9 = num5 + 31f * scale * 0.72f;
			string[] rows = item.Rows;
			foreach (string text in rows)
			{
				if (Bidi.HasRightToLeft(text))
				{
					_text.Draw(canvas, text, l.Body.Right, num9, SKTextAlign.Right, font, _ink);
				}
				else
				{
					_text.Draw(canvas, text, l.Body.Left, num9, SKTextAlign.Left, font, _ink);
				}
				num9 += 31f * scale;
			}
		}
		canvas.Restore();
		_placedAnchor = num3;
	}

	private void DrawProgress(SKCanvas canvas, Frame l, MediaSnapshot media)
	{
		if (media.HasSession && media.Timeline.HasDuration)
		{
			float num = (float)media.Timeline.ProgressAt(DateTimeOffset.Now);
			_fill.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 38);
			canvas.DrawRoundRect(l.Bar, l.Bar.Height / 2f, _fill);
			SKRect rect = new SKRect(l.Bar.Left, l.Bar.Top, l.Bar.Left + l.Bar.Width * num, l.Bar.Bottom);
			_fill.Color = _accent;
			canvas.DrawRoundRect(rect, l.Bar.Height / 2f, _fill);
		}
	}

	private static SKColor Ease(SKColor from, SKColor to, float t)
	{
		return new SKColor((byte)((float)(int)from.Red + (float)(to.Red - from.Red) * t), (byte)((float)(int)from.Green + (float)(to.Green - from.Green) * t), (byte)((float)(int)from.Blue + (float)(to.Blue - from.Blue) * t), (byte)((float)(int)from.Alpha + (float)(to.Alpha - from.Alpha) * t));
	}

	private static bool Near(SKColor a, SKColor b)
	{
		if (Math.Abs(a.Red - b.Red) <= 8 && Math.Abs(a.Green - b.Green) <= 8 && Math.Abs(a.Blue - b.Blue) <= 8)
		{
			return Math.Abs(a.Alpha - b.Alpha) <= 8;
		}
		return false;
	}

	private static float Value(SKColor c)
	{
		return (float)(int)Math.Max(c.Red, Math.Max(c.Green, c.Blue)) / 255f;
	}

	private string Ellipsize(string text, SKFont font, float width)
	{
		if (_text.Measure(text, font) <= width)
		{
			return text;
		}
		int num = 0;
		int num2 = text.Length;
		while (num < num2)
		{
			int num3 = (num + num2 + 1) / 2;
			if (_text.Measure(text.Substring(0, num3) + "…", font) <= width)
			{
				num = num3;
			}
			else
			{
				num2 = num3 - 1;
			}
		}
		return text.Substring(0, num) + "…";
	}

	private Part PartAt(POINT p, out int line)
	{
		line = -1;
		Frame frame = Layout();
		SKPoint pt = new SKPoint(p.X, p.Y);
		if (frame.Close.Contains(pt))
		{
			return Part.Close;
		}
		LyricsView lyricsView = _source();
		if (!lyricsView.Enabled && _turnOnRect.Contains(pt))
		{
			return Part.TurnOn;
		}
		if (frame.Header.Contains(pt))
		{
			return Part.Header;
		}
		if (lyricsView.Enabled)
		{
			LyricSheet sheet = lyricsView.Lyrics.Sheet;
			if ((object)sheet != null && sheet.Synced && frame.Body.Contains(pt))
			{
				foreach (PlacedLine line2 in _lines)
				{
					float num = _placedAnchor + line2.Top - _scroll;
					if (pt.Y >= num && pt.Y <= num + line2.Height)
					{
						line = line2.Index;
						return Part.Line;
					}
				}
			}
		}
		return Part.None;
	}

	protected override bool Hover(POINT? p)
	{
		Part part = Part.None;
		int line = -1;
		if (p.HasValue)
		{
			POINT valueOrDefault = p.GetValueOrDefault();
			part = PartAt(valueOrDefault, out line);
		}
		if (part == _hover && line == _hoverLine)
		{
			return false;
		}
		_hover = part;
		_hoverLine = line;
		return true;
	}

	protected override bool Click(POINT p)
	{
		int line;
		switch (PartAt(p, out line))
		{
		case Part.Close:
			Hide();
			return true;
		case Part.TurnOn:
			_turnOn();
			return true;
		case Part.Line:
		{
			LyricsView lyricsView = _source();
			LyricSheet sheet = lyricsView.Lyrics.Sheet;
			if ((object)sheet != null && lyricsView.Media.CanSeek && lyricsView.Media.Timeline.HasDuration && line < sheet.Lines.Count)
			{
				_seek(sheet.Lines[line].At.TotalSeconds / lyricsView.Media.Timeline.Duration.TotalSeconds);
				_manualUntil = 0.0;
			}
			return true;
		}
		default:
			return false;
		}
	}

	protected override nint ButtonCursor(POINT p)
	{
		int line;
		Part part = PartAt(p, out line);
		bool flag = (uint)(part - 2) <= 1u;
		if (!flag && (PartAt(p, out line) != Part.Line || !_source().Media.CanSeek))
		{
			return 0;
		}
		return Win32.LoadCursorW(0, 32649);
	}

	protected override void Wheel(POINT p, int delta)
	{
		if (_lines.Count != 0)
		{
			float num = (float)base.Scale;
			float num2 = ((_clock.Elapsed.TotalSeconds < _manualUntil) ? _manualScroll : _scroll);
			List<PlacedLine> lines = _lines;
			PlacedLine placedLine = lines[lines.Count - 1];
			_manualScroll = Math.Clamp(num2 - (float)Math.Sign(delta) * 31f * num * 3f, 0f, placedLine.Top + placedLine.Height);
			_manualUntil = _clock.Elapsed.TotalSeconds + 4.0;
			Draw();
		}
	}
}
