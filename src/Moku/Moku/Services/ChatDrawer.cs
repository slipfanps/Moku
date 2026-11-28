using System;
using System.Collections.Generic;
using System.Linq;
using Moku.Configuration;
using Moku.Core.Accessibility;
using Moku.Core.Integrations;
using Moku.Localization;
using Moku.Platform;
using Moku.Scene;
using SkiaSharp;

namespace Moku.Services;

internal sealed class ChatDrawer : SkiaDrawer
{
	private enum Part
	{
		None,
		Header,
		Close,
		Latest,
		Messages
	}

	private readonly record struct MessageLayout(List<PlacedRun> Runs, int Lines);

	private readonly record struct Frame(SKRect Card, SKRect Header, SKRect Close, SKRect Messages, SKRect Latest, float Scale);

	private readonly Func<ChatView> _source;

	private ChatLook _look = ChatLook.Default;

	private Part _hover;

	private const float HeaderHeightDip = 36f;

	private const float PadDip = 12f;

	private const float GapDip = 7f;

	private static readonly SKTypeface SystemBold = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold) ?? SKTypeface.Default;

	private FallbackText _headings = new FallbackText();

	private static readonly SKColor TwitchPurple = new SKColor(145, 70, byte.MaxValue);

	private static readonly SKColor YouTubeRed = new SKColor(byte.MaxValue, 0, 51);

	private static readonly SKColor[] NamePalette = new SKColor[8]
	{
		new SKColor(byte.MaxValue, 122, 122),
		new SKColor(byte.MaxValue, 176, 92),
		new SKColor(245, 215, 110),
		new SKColor(139, 224, 139),
		new SKColor(92, 214, 201),
		new SKColor(111, 183, byte.MaxValue),
		new SKColor(169, 155, byte.MaxValue),
		new SKColor(240, 139, 217)
	};

	private static readonly SKPath TwitchMark = EvenOdd(SKPath.ParseSvgPathData("M11.571 4.714h1.715v5.143H11.57zm4.715 0H18v5.143h-1.714zM6 0L1.714 4.286v15.428h5.143V24l4.286-4.286h3.428L22.286 12V0zm14.571 11.143l-3.428 3.428h-3.429l-3 3v-3H6.857V1.714h13.714Z"));

	private static readonly SKPath TwitchFace = SKPath.ParseSvgPathData("M20.571 11.143l-3.428 3.428h-3.429l-3 3v-3H6.857V1.714h13.714Z");

	private readonly SKPaint _fill = new SKPaint
	{
		IsAntialias = true
	};

	private readonly SKPaint _ink = new SKPaint
	{
		IsAntialias = true
	};

	private readonly SKPaint _outline = new SKPaint
	{
		IsAntialias = true,
		Style = SKPaintStyle.Stroke,
		StrokeJoin = SKStrokeJoin.Round
	};

	private readonly SKPaint _stroke = new SKPaint
	{
		IsAntialias = true,
		Style = SKPaintStyle.Stroke,
		StrokeCap = SKStrokeCap.Round
	};

	private ChatText? _text;

	private float _textScale;

	private readonly Dictionary<ChatMessage, MessageLayout> _layouts = new Dictionary<ChatMessage, MessageLayout>(ReferenceEqualityComparer.Instance);

	private float _layoutWidth;

	private float _scrollPx;

	private float _maxScroll;

	private ChatMessage? _newest;

	private static readonly SKPaint LogoPaint = new SKPaint
	{
		IsAntialias = true
	};

	protected override string Name => "Chat drawer";

	protected override int DefaultWidth => 340;

	protected override int DefaultHeight => 460;

	protected override int MinWidth => 220;

	protected override int MinHeight => 160;

	protected override float HeaderDip => 36f;

	private static SKTypeface BoldFace => BrandFonts.InterForUi(SKFontStyleWeight.SemiBold) ?? SystemBold;

	private static readonly SKColor DefaultDrawer = new SKColor(28, 28, 30);

	private static SKColor DrawerFill(SKColor background)
	{
		if (background.Red == ChatLook.Default.Background.Red && background.Green == ChatLook.Default.Background.Green && background.Blue == ChatLook.Default.Background.Blue)
		{
			return DefaultDrawer;
		}
		return background.WithAlpha(byte.MaxValue);
	}

	public ChatDrawer(Func<ChatView> source)
	{
		_source = source;
	}

	public void SetLook(ChatLook look)
	{
		UiThread.Post(delegate
		{
			if (!(look == _look))
			{
				_look = look;
				DropLayouts();
				Draw();
			}
		});
	}

	protected override void Opened()
	{
		_scrollPx = 0f;
	}

	protected override void TornDown()
	{
		_text?.Dispose();
		_text = null;
		_headings.Dispose();
		_headings = new FallbackText();
		DropLayouts();
		_hover = Part.None;
	}

	protected override void SizeChanged()
	{
		DropLayouts();
	}

	protected override RECT DefaultPlace(RECT island, double scale, RECT work)
	{
		double num = (double)DefaultWidth * scale;
		double val = (double)DefaultHeight * scale;
		double x = (double)work.Right - num - 16.0 * scale;
		double num2 = Math.Max((double)work.Top + 16.0 * scale, (double)island.Bottom + 8.0 * scale);
		val = Math.Min(val, Math.Max((double)MinHeight * scale, (double)work.Bottom - num2 - 16.0 * scale));
		return Bounds(x, num2, num, val);
	}

	internal static RECT Bounds(double x, double y, double w, double h)
	{
		int num = (int)Math.Round(x);
		int num2 = (int)Math.Round(y);
		RECT result = default(RECT);
		result.Left = num;
		result.Top = num2;
		result.Right = num + (int)Math.Round(w);
		result.Bottom = num2 + (int)Math.Round(h);
		return result;
	}

	protected override bool Hover(POINT? p)
	{
		int num;
		if (p.HasValue)
		{
			POINT valueOrDefault = p.GetValueOrDefault();
			num = (int)PartAt(valueOrDefault);
		}
		else
		{
			num = 0;
		}
		Part part = (Part)num;
		if (part == _hover)
		{
			return false;
		}
		_hover = part;
		return true;
	}

	protected override bool Click(POINT p)
	{
		switch (PartAt(p))
		{
		case Part.Close:
			Hide();
			return true;
		case Part.Latest:
			_scrollPx = 0f;
			Draw();
			return true;
		default:
			return false;
		}
	}

	protected override nint ButtonCursor(POINT p)
	{
		Part part = PartAt(p);
		if ((uint)(part - 2) > 1u)
		{
			return 0;
		}
		return Win32.LoadCursorW(0, 32649);
	}

	protected override void Wheel(POINT p, int delta)
	{
		float num = (_text?.LineHeight ?? 18f) * 3f;
		_scrollPx = Math.Clamp(_scrollPx + ((delta > 0) ? num : (0f - num)), 0f, _maxScroll);
		Draw();
	}

	private Part PartAt(POINT p)
	{
		Frame frame = Layout();
		SKPoint pt = new SKPoint(p.X, p.Y);
		if (frame.Close.Contains(pt))
		{
			return Part.Close;
		}
		if (_scrollPx > 0f && frame.Latest.Contains(pt))
		{
			return Part.Latest;
		}
		if (frame.Header.Contains(pt))
		{
			return Part.Header;
		}
		return Part.Messages;
	}

	private static SKPath EvenOdd(SKPath path)
	{
		path.FillType = SKPathFillType.EvenOdd;
		return path;
	}

	private Frame Layout()
	{
		float num = (float)base.Scale;
		float num2 = base.Window?.Width ?? 0;
		float num3 = base.Window?.Height ?? 0;
		SKRect header = new SKRect(0f, 0f, num2, 36f * num);
		float num4 = 24f * num;
		SKRect close = SKRect.Create(num2 - 10f * num - num4, (header.Height - num4) / 2f, num4, num4);
		SKRect messages = new SKRect(12f * num, header.Bottom, num2 - 12f * num, num3 - 10f * num);
		SKRect latest = SKRect.Create(num2 / 2f - 70f * num, messages.Bottom - 34f * num, 140f * num, 26f * num);
		return new Frame(new SKRect(0f, 0f, num2, num3), header, close, messages, latest, num);
	}

	private void DropLayouts()
	{
		_layouts.Clear();
		_layoutWidth = 0f;
	}

	private ChatText Text(float scale)
	{
		float num = _look.TextSize * scale;
		if (_text != null && Math.Abs(_textScale - num) < 0.01f)
		{
			return _text;
		}
		_text?.Dispose();
		_text = new ChatText(num);
		_textScale = num;
		DropLayouts();
		return _text;
	}

	protected override void Paint(SKCanvas canvas)
	{
		Frame l = Layout();
		ChatText text = Text(l.Scale);
		ChatView view = _source();
		canvas.Clear(SKColors.Transparent);
		float radius = _look.CornerRadius * l.Scale;
		// Without a blur behind it, a translucent card lets windows show through the messages: the
		// drawer is opaque (#1C1C1E for the default colour) unless see-through was chosen on purpose.
		_fill.Color = (_look.SeeThrough ? _look.Background.WithAlpha(_look.Opacity) : DrawerFill(_look.Background));
		canvas.DrawRoundRect(l.Card, radius, _fill);
		if (base.PointerInside && _look.SeeThrough)
		{
			_stroke.StrokeWidth = 1f * l.Scale;
			_stroke.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 64);
			canvas.DrawRoundRect(SKRect.Inflate(l.Card, -0.5f, -0.5f), radius, _stroke);
		}
		float num = ((!_look.SeeThrough || base.PointerInside) ? 1f : 0f);
		if (num > 0f)
		{
			DrawHeader(canvas, l, view, text, num);
		}
		canvas.Save();
		canvas.ClipRect(l.Messages);
		DrawMessages(canvas, l, view, text);
		canvas.Restore();
		if (_scrollPx > 0f)
		{
			DrawLatest(canvas, l, text);
		}
	}

	private void DrawHeader(SKCanvas canvas, Frame l, ChatView view, ChatText text, float alpha)
	{
		float scale = l.Scale;
		byte alpha2 = (byte)(255f * alpha);
		float num = 12f * scale;
		float midY = l.Header.MidY;
		_ink.Color = _look.Text.WithAlpha(alpha2);
		using (SKFont font = new SKFont(BoldFace, 13f * scale))
		{
			_headings.Draw(canvas, Loc.T("Chat"), num, midY + 4.5f * scale, SKTextAlign.Left, font, _ink);
			num += _headings.Measure(Loc.T("Chat"), font) + 12f * scale;
		}
		ChatSource[] array = new ChatSource[2] { view.Twitch, view.YouTube };
		for (int i = 0; i < array.Length; i++)
		{
			ChatSource chatSource = array[i];
			if (chatSource.Status != 0)
			{
				SKRect box = SKRect.Create(num, midY - 7f * scale, 14f * scale, 14f * scale);
				DrawLogo(canvas, chatSource.Platform, box, alpha);
				SKPaint fill = _fill;
				SKColor sKColor;
				switch (chatSource.Status)
				{
				case ChatStatus.Live:
					sKColor = new SKColor(52, 199, 89);
					break;
				case ChatStatus.Connecting:
				case ChatStatus.NotLive:
					sKColor = new SKColor(byte.MaxValue, 176, 32);
					break;
				default:
					sKColor = new SKColor(byte.MaxValue, 69, 58);
					break;
				}
				fill.Color = sKColor.WithAlpha(alpha2);
				canvas.DrawCircle(box.Right + 1f * scale, box.Bottom - 1f * scale, 3f * scale, _fill);
				num = box.Right + 12f * scale;
			}
		}
		_fill.Color = _look.Text.WithAlpha((byte)((float)((_hover == Part.Close) ? 56 : 28) * alpha));
		canvas.DrawRoundRect(l.Close, l.Close.Height / 2f, _fill);
		_stroke.Color = _look.Text.WithAlpha((byte)(216f * alpha));
		_stroke.StrokeWidth = 1.5f * scale;
		float midX = l.Close.MidX;
		float midY2 = l.Close.MidY;
		float num2 = 4f * scale;
		canvas.DrawLine(midX - num2, midY2 - num2, midX + num2, midY2 + num2, _stroke);
		canvas.DrawLine(midX + num2, midY2 - num2, midX - num2, midY2 + num2, _stroke);
	}

	private void DrawMessages(SKCanvas canvas, Frame l, ChatView view, ChatText text)
	{
		IReadOnlyList<ChatMessage> messages = view.Log.Messages;
		if (messages.Count == 0)
		{
			DrawEmpty(canvas, l, view, text);
			_maxScroll = 0f;
			return;
		}
		float scale = l.Scale;
		float num = text.Size * 1.05f;
		float num2 = l.Messages.Left + num + 7f * scale;
		float num3 = l.Messages.Right - num2;
		if (Math.Abs(num3 - _layoutWidth) > 0.5f)
		{
			_layouts.Clear();
			_layoutWidth = num3;
		}
		float num4 = 7f * scale;
		ChatMessage chatMessage = messages[messages.Count - 1];
		if (_scrollPx > 0f && (object)_newest != null && (object)chatMessage != _newest)
		{
			int num5 = messages.Count - 1;
			while (num5 >= 0 && (object)messages[num5] != _newest)
			{
				_scrollPx += (float)LayoutOf(messages[num5], text, num3).Lines * text.LineHeight + num4;
				num5--;
			}
		}
		_newest = chatMessage;
		float num6 = 0f;
		foreach (ChatMessage item in messages)
		{
			num6 += (float)LayoutOf(item, text, num3).Lines * text.LineHeight + num4;
		}
		_maxScroll = Math.Max(0f, num6 - l.Messages.Height);
		_scrollPx = Math.Min(_scrollPx, _maxScroll);
		bool seeThrough = _look.SeeThrough;
		_outline.StrokeWidth = Math.Max(2f, text.Size * 0.2f);
		_outline.Color = new SKColor(0, 0, 0, 200);
		float num7 = l.Messages.Bottom + _scrollPx;
		int num8 = messages.Count - 1;
		while (num8 >= 0)
		{
			ChatMessage chatMessage2 = messages[num8];
			MessageLayout messageLayout = LayoutOf(chatMessage2, text, num3);
			float num9 = (float)messageLayout.Lines * text.LineHeight;
			float num10 = num7 - num9;
			if (num10 < l.Messages.Bottom && num7 > l.Messages.Top)
			{
				SKRect box = SKRect.Create(l.Messages.Left, num10 + (text.LineHeight - num) / 2f, num, num);
				DrawLogo(canvas, chatMessage2.Platform, box);
				foreach (PlacedRun run in messageLayout.Runs)
				{
					float baseline = num10 + (float)run.Line * text.LineHeight + (text.LineHeight - text.Size) / 2f + text.Ascent * 0.92f;
					if (seeThrough)
					{
						text.Draw(canvas, run.Run, num2 + run.X, baseline, _outline);
					}
					_ink.Color = run.Color;
					text.Draw(canvas, run.Run, num2 + run.X, baseline, _ink);
				}
			}
			num7 = num10 - num4;
			if (!(num7 < l.Messages.Top))
			{
				num8--;
				continue;
			}
			break;
		}
	}

	private MessageLayout LayoutOf(ChatMessage message, ChatText text, float width)
	{
		if (_layouts.TryGetValue(message, out var value))
		{
			return value;
		}
		List<(string, bool, SKColor)> list = new List<(string, bool, SKColor)> { (message.Author, true, NameColor(message)) };
		if (message.Amount.Length > 0)
		{
			list.Add((message.Amount, true, _look.Accent));
		}
		string[] array = message.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		foreach (string item in array)
		{
			list.Add((item, false, _look.Text));
		}
		(List<PlacedRun> Runs, int Lines) tuple = text.Wrap(list, 0f, width);
		List<PlacedRun> item2 = tuple.Runs;
		int item3 = tuple.Lines;
		MessageLayout messageLayout = new MessageLayout(item2, item3);
		if (_layouts.Count > 600)
		{
			_layouts.Clear();
		}
		_layouts[message] = messageLayout;
		return messageLayout;
	}

	private SKColor NameColor(ChatMessage message)
	{
		SKColor sKColor = ((message.Color != 0) ? new SKColor((byte)(message.Color >> 16), (byte)(message.Color >> 8), (byte)message.Color) : NamePalette[(int)((uint)StringComparer.Ordinal.GetHashCode(message.Author) % NamePalette.Length)]);
		bool flag = Luminance(_look.Background) < 0.5f || _look.SeeThrough;
		float num = Luminance(sKColor);
		if (flag && num < 0.45f)
		{
			return Mix(sKColor, SKColors.White, 0.45f - num + 0.2f);
		}
		if (!flag && num > 0.55f)
		{
			return Mix(sKColor, SKColors.Black, num - 0.55f + 0.25f);
		}
		return sKColor;
	}

	private static float Luminance(SKColor c)
	{
		return (0.2126f * (float)(int)c.Red + 0.7152f * (float)(int)c.Green + 0.0722f * (float)(int)c.Blue) / 255f;
	}

	private static SKColor Mix(SKColor a, SKColor b, float t)
	{
		t = Math.Clamp(t, 0f, 1f);
		return new SKColor((byte)((float)(int)a.Red + (float)(b.Red - a.Red) * t), (byte)((float)(int)a.Green + (float)(b.Green - a.Green) * t), (byte)((float)(int)a.Blue + (float)(b.Blue - a.Blue) * t));
	}

	private void DrawEmpty(SKCanvas canvas, Frame l, ChatView view, ChatText text)
	{
		List<string> list = new List<string>();
		ChatSource[] array = new ChatSource[2] { view.Twitch, view.YouTube };
		for (int i = 0; i < array.Length; i++)
		{
			ChatSource source = array[i];
			if (source.Status != 0)
			{
				list.Add(ChatService.Describe(source));
			}
		}
		list.Add((list.Count == 0) ? Loc.T("Add your Twitch or YouTube channel in Settings, under Connections.") : Loc.T("Messages show up here as they arrive."));
		float num = l.Messages.MidY - (float)list.Count * text.LineHeight / 2f;
		foreach (string item in list)
		{
			IEnumerable<(string, bool, SKColor)> words = from w in item.Split(' ')
				select (w: w, false, _look.Text.WithAlpha(176));
			var (list2, num2) = text.Wrap(words, 0f, l.Messages.Width);
			foreach (PlacedRun item2 in list2)
			{
				if (_look.SeeThrough)
				{
					text.Draw(canvas, item2.Run, l.Messages.Left + item2.X, num + (float)item2.Line * text.LineHeight + text.Ascent, _outline);
				}
				_ink.Color = item2.Color;
				text.Draw(canvas, item2.Run, l.Messages.Left + item2.X, num + (float)item2.Line * text.LineHeight + text.Ascent, _ink);
			}
			num += (float)num2 * text.LineHeight + 6f * l.Scale;
		}
	}

	private void DrawLatest(SKCanvas canvas, Frame l, ChatText text)
	{
		AccentPalette accentPalette = AccentPalette.For(Theme.ToRgb(_look.Accent), Theme.ToRgb(_look.Background));
		bool flag = _hover == Part.Latest;
		_fill.Color = Theme.ToSk(flag ? accentPalette.HoverFill : accentPalette.Fill);
		canvas.DrawRoundRect(l.Latest, l.Latest.Height / 2f, _fill);
		SKColor color = Theme.ToSk(flag ? accentPalette.HoverText : accentPalette.Text);
		using SKFont font = new SKFont(BoldFace, 12f * l.Scale);
		_ink.Color = color;
		_headings.Draw(canvas, Loc.T("Latest messages"), l.Latest.MidX, l.Latest.MidY + 4.2f * l.Scale, SKTextAlign.Center, font, _ink);
	}

	internal static void DrawLogo(SKCanvas canvas, ChatPlatform platform, SKRect box, float alpha = 1f)
	{
		lock (LogoPaint)
		{
			byte alpha2 = (byte)(255f * alpha);
			canvas.Save();
			canvas.Translate(box.Left, box.Top);
			canvas.Scale(box.Width / 24f);
			if (platform == ChatPlatform.Twitch)
			{
				LogoPaint.Color = SKColors.White.WithAlpha(alpha2);
				canvas.DrawPath(TwitchFace, LogoPaint);
				LogoPaint.Color = TwitchPurple.WithAlpha(alpha2);
				canvas.DrawPath(TwitchMark, LogoPaint);
			}
			else
			{
				LogoPaint.Color = YouTubeRed.WithAlpha(alpha2);
				canvas.DrawRoundRect(new SKRect(0f, 4f, 24f, 20f), 5f, LogoPaint);
				LogoPaint.Color = SKColors.White.WithAlpha(alpha2);
				using SKPath sKPath = new SKPath();
				sKPath.MoveTo(9.6f, 8.2f);
				sKPath.LineTo(16.2f, 12f);
				sKPath.LineTo(9.6f, 15.8f);
				sKPath.Close();
				canvas.DrawPath(sKPath, LogoPaint);
			}
			canvas.Restore();
		}
	}
}
