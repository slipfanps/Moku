using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Moku.Configuration;
using Moku.Localization;
using Moku.Platform;
using Moku.Rendering;
using Moku.Scene;
using SkiaSharp;

namespace Moku.Services;

internal sealed class PhoneDrawer : SkiaDrawer
{
	private enum Part
	{
		None,
		Close,
		Done,
		Network,
		Clipboard,
		KeepOpen,
		ConfirmClose
	}

	private readonly record struct Row(ChatText Text, List<PlacedRun> Runs, int Lines, bool Bullet, float GapAfter, Part Hit)
	{
		public float Height => (float)Lines * Text.LineHeight + GapAfter;
	}

	private const float HeaderHeightDip = 40f;

	private const float PadDip = 16f;

	private const float QuietDip = 10f;

	private const float ButtonDip = 34f;

	private const float MinCodeDip = 110f;

	private const int MaxFileRows = 4;

	private static readonly SKColor Ink = IslandRenderer.Paper;

	private static readonly SKColor ButtonInk = IslandRenderer.Ink;

	private SKColor _surface = new SKColor(11, 11, 12, 245);

	private static readonly SKColor Warning = new SKColor(byte.MaxValue, 176, 64);

	private readonly Func<PhoneView> _source;

	private readonly Action _openNetworkSettings;

	private readonly Action _toggleClipboard;

	private readonly float _cardWidthDip;

	private SKColor _accent = new SKColor(10, 132, byte.MaxValue);

	private float _radiusDip = 22f;

	private ChatText? _title;

	private ChatText? _body;

	private ChatText? _small;

	private float _textScale;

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

	private Part _hover;

	private SKRect _closeRect;

	private SKRect _doneRect;

	private SKRect _networkRect;

	private SKRect _clipboardRect;

	private SKRect _keepRect;

	private SKRect _confirmRect;

	private bool _confirming;

	private static readonly SKColor CloseRed = new SKColor(232, 59, 48);

	private Timer? _scan;

	private bool _scanShowing = true;

	private readonly Stopwatch _scanClock = Stopwatch.StartNew();

	private const int ScanFrameMs = 33;

	protected override float MorphRadiusDip => _radiusDip;

	protected override string Name => "Phone drawer";

	protected override int DefaultWidth => 300;

	protected override int DefaultHeight => 500;

	protected override int MinWidth => 250;

	protected override int MinHeight => 400;

	protected override float HeaderDip => 40f;

	public PhoneDrawer(Func<PhoneView> source, Action openNetworkSettings, Action toggleClipboard, float cardWidthDip)
	{
		_source = source;
		_openNetworkSettings = openNetworkSettings;
		_toggleClipboard = toggleClipboard;
		_cardWidthDip = cardWidthDip;
	}

	public void SetLook(Theme theme, float radiusDip)
	{
		UiThread.Post(delegate
		{
			_accent = theme.Accent;
			_surface = theme.Pill.WithAlpha(Math.Max(theme.Pill.Alpha, (byte)242));
			_radiusDip = radiusDip;
			Draw();
		});
	}

	protected override RECT DefaultPlace(RECT island, double scale, RECT work)
	{
		// Hangs under the island as one piece: the card's width, centred on it, 8 dip below, instead of a
		// second slab beside it at another height.
		double num = Math.Max((double)DefaultWidth, (double)_cardWidthDip) * scale;
		double num2 = 12.0 * scale;
		double num3 = (double)(island.Left + island.Right) / 2.0;
		double num5 = num3 - num / 2.0;
		num5 = Math.Clamp(num5, (double)work.Left + num2, Math.Max((double)work.Left + num2, (double)work.Right - num2 - num));
		double num6 = Math.Max((double)work.Top + num2, (double)island.Bottom + 8.0 * scale);
		double h = Math.Min((double)DefaultHeight * scale, Math.Max((double)MinHeight * scale, (double)work.Bottom - num6 - num2));
		return ChatDrawer.Bounds(num5, num6, num, h);
	}

	protected override void Opened()
	{
		_confirming = false;
		if (!LiquidMorph.Enabled || _scan != null)
		{
			return;
		}
		_scan = new Timer(delegate
		{
			if (Volatile.Read(in _scanShowing))
			{
				Refresh();
			}
		}, null, 33, 33);
	}

	protected override void TornDown()
	{
		_scan?.Dispose();
		_scan = null;
		_title?.Dispose();
		_body?.Dispose();
		_small?.Dispose();
		_title = (_body = (_small = null));
		_hover = Part.None;
		_closeRect = (_doneRect = (_networkRect = (_clipboardRect = (_keepRect = (_confirmRect = SKRect.Empty)))));
		_confirming = false;
	}

	private Part PartAt(POINT p)
	{
		SKPoint pt = new SKPoint(p.X, p.Y);
		if (_confirming && _keepRect.Contains(pt))
		{
			return Part.KeepOpen;
		}
		if (_confirming && _confirmRect.Contains(pt))
		{
			return Part.ConfirmClose;
		}
		if (_closeRect.Contains(pt))
		{
			return Part.Close;
		}
		if (!_confirming && _doneRect.Contains(pt))
		{
			return Part.Done;
		}
		if (_networkRect.Contains(pt))
		{
			return Part.Network;
		}
		if (_clipboardRect.Contains(pt))
		{
			return Part.Clipboard;
		}
		return Part.None;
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
		int num;
		switch (PartAt(p))
		{
		case Part.Close:
			num = 0;
			goto IL_0030;
		case Part.Done:
			num = 1;
			goto IL_0030;
		case Part.ConfirmClose:
			_confirming = false;
			Hide();
			return true;
		case Part.KeepOpen:
			_confirming = false;
			return true;
		case Part.Network:
			_openNetworkSettings();
			return true;
		case Part.Clipboard:
			{
				_toggleClipboard();
				return true;
			}
			IL_0030:
			if (_confirming)
			{
				if (num == 0)
				{
					goto case Part.ConfirmClose;
				}
				if (num == 1)
				{
					break;
				}
			}
			AskBeforeClosing();
			return true;
		}
		return false;
	}

	protected override nint ButtonCursor(POINT p)
	{
		if (PartAt(p) == Part.None)
		{
			return 0;
		}
		return Win32.LoadCursorW(0, 32649);
	}

	private void Fonts(float scale)
	{
		if (_title == null || !(Math.Abs(_textScale - scale) < 0.001f))
		{
			_title?.Dispose();
			_body?.Dispose();
			_small?.Dispose();
			_title = new ChatText(14.5f * scale);
			_body = new ChatText(13f * scale);
			_small = new ChatText(12f * scale);
			_textScale = scale;
		}
	}

	private static Row Paragraph(ChatText text, string words, SKColor color, bool bold, float width, float gapAfter, Part hit = Part.None)
	{
		var (runs, lines) = text.Wrap(from w in words.Split(' ')
			select (w: w, bold: bold, color: color), 0f, width);
		return new Row(text, runs, lines, Bullet: false, gapAfter, hit);
	}

	private static Row FileLine(ChatText text, string name, SKColor color, float width, float indent, float gapAfter)
	{
		List<PlacedRun> list = new List<PlacedRun>();
		float num = indent;
		foreach (ChatRun item in text.Fit(name, bold: false, width - indent))
		{
			list.Add(new PlacedRun(item, num, 0, color));
			num += item.Width;
		}
		return new Row(text, list, 1, Bullet: true, gapAfter, Part.None);
	}

	private List<Row> Rows(PhoneView view, float width, float s)
	{
		ChatText title = _title;
		ChatText body = _body;
		ChatText small = _small;
		SKColor color = Ink.WithAlpha(184);
		SKColor color2 = Ink.WithAlpha(140);
		List<ShelfItem> list = view.Shelf.Where((ShelfItem i) => !i.IsDirectory).ToList();
		List<Row> list2 = new List<Row> { Paragraph(title, Loc.T("Scan the code with your phone's camera."), Ink, bold: true, width, 10f * s) };
		if (!view.State.Receiving)
		{
			if (list.Count == 0)
			{
				list2.Add(Paragraph(body, Loc.T("The shelf is empty. Drop files on the island and your phone can download them from here."), color, bold: false, width, 6f * s));
				list2.Add(Paragraph(small, Loc.T("Your phone can still send photos, files and text to this PC."), color2, bold: false, width, 0f));
			}
			else
			{
				list2.Add(Paragraph(body, (list.Count == 1) ? Loc.T("Your phone gets the file on the shelf:") : Loc.T("Your phone gets the {0} files on the shelf:", list.Count), color, bold: false, width, 6f * s));
				int num = ((list.Count > 4) ? 3 : list.Count);
				for (int j = 0; j < num; j++)
				{
					list2.Add(FileLine(body, list[j].Name, Ink, width, 16f * s, 3f * s));
				}
				if (list.Count > num)
				{
					list2.Add(FileLine(body, Loc.T("and {0} more", list.Count - num), color, width, 16f * s, 3f * s));
				}
				list2.Add(Paragraph(small, Loc.T("Drop more on the island to add them. Your phone can send photos and text back too."), color2, bold: false, width, 0f));
			}
		}
		else
		{
			list2.Add(Paragraph(body, Loc.T("Send photos, files or text from your phone. Files land on the shelf, text on the clipboard."), color, bold: false, width, 6f * s));
			if (list.Count > 0)
			{
				list2.Add(Paragraph(small, (list.Count == 1) ? Loc.T("Your phone can also download the file on the shelf.") : Loc.T("Your phone can also download the {0} files on the shelf.", list.Count), color2, bold: false, width, 0f));
			}
		}
		list2[list2.Count - 1] = list2[list2.Count - 1]with
		{
			GapAfter = 12f * s
		};
		list2.Add(Paragraph(small, view.State.ClipboardOnPhone ? Loc.T("Your copied text is on the phone page too. Turn off") : Loc.T("Show your copied text on the phone too"), _accent, bold: false, width, 0f, Part.Clipboard));
		if (view.State.Status == "public")
		{
			list2[list2.Count - 1] = list2[list2.Count - 1]with
			{
				GapAfter = 12f * s
			};
			list2.Add(Paragraph(body, Loc.T("Windows blocks phones on a Public network."), Warning, bold: true, width, 2f * s));
			list2.Add(Paragraph(small, Loc.T("Set this network to Private in Wi-Fi settings."), _accent, bold: false, width, 0f, Part.Network));
		}
		int downloads = view.State.Downloads;
		int uploads = view.State.Uploads;
		if (downloads + uploads > 0)
		{
			list2[list2.Count - 1] = list2[list2.Count - 1]with
			{
				GapAfter = 12f * s
			};
			string words = string.Join(", ", new string[2]
			{
				(downloads > 0) ? Loc.T("{0} sent", downloads) : "",
				(uploads > 0) ? Loc.T("{0} received", uploads) : ""
			}.Where((string p) => p.Length > 0));
			list2.Add(Paragraph(small, words, _accent, bold: true, width, 0f));
		}
		return list2;
	}

	protected override void Paint(SKCanvas canvas)
	{
		float num = (float)base.Scale;
		float num2 = base.Window?.Width ?? 0;
		float num3 = base.Window?.Height ?? 0;
		Fonts(num);
		PhoneView phoneView = _source();
		canvas.Clear(SKColors.Transparent);
		SKRect sKRect = new SKRect(0f, 0f, num2, num3);
		PaintCard(canvas, sKRect, _radiusDip * num, _surface, _fill);
		_stroke.Color = Ink.WithAlpha(26);
		_stroke.StrokeWidth = 1f;
		canvas.DrawRoundRect(SKRect.Inflate(sKRect, -0.5f, -0.5f), _radiusDip * num, _stroke);
		float num4 = 16f * num;
		float num5 = 40f * num;
		DrawHeader(canvas, phoneView, num2, num5, num4, num);
		_doneRect = new SKRect(num4, num3 - num4 - 34f * num, num2 - num4, num3 - num4);
		if (!_confirming)
		{
			DrawDone(canvas, num);
		}
		float num6 = num2 - num4 * 2f;
		List<Row> list = Rows(phoneView, num6, num);
		float num7 = list.Sum((Row r) => r.Height);
		float num8 = Math.Min(Math.Max(_doneRect.Top - 14f * num - num5 - num7 - 16f * num, 110f * num), num6);
		SKRect box = SKRect.Create((num2 - num8) / 2f, num5, num8, num8);
		DrawCode(canvas, phoneView.State, box, num);
		canvas.Save();
		float num9 = _doneRect.Top - 6f * num;
		canvas.ClipRect(new SKRect(0f, box.Bottom, num2, num9));
		float num10 = box.Bottom + 16f * num;
		_networkRect = SKRect.Empty;
		_clipboardRect = SKRect.Empty;
		foreach (Row item in list)
		{
			DrawRow(canvas, item, num4, num10, num);
			SKRect sKRect2 = new SKRect(num4 - 4f * num, num10 - 2f * num, num2 - num4 + 4f * num, num10 + (float)item.Lines * item.Text.LineHeight + 2f * num);
			if (num10 + (float)item.Lines * item.Text.LineHeight <= num9)
			{
				if (item.Hit == Part.Network)
				{
					_networkRect = sKRect2;
				}
				else if (item.Hit == Part.Clipboard)
				{
					_clipboardRect = sKRect2;
				}
			}
			num10 += item.Height;
		}
		canvas.Restore();
		if (_confirming)
		{
			_networkRect = (_clipboardRect = SKRect.Empty);
			DrawConfirm(canvas, num2, num4, num);
		}
	}

	private void DrawHeader(SKCanvas canvas, PhoneView view, float w, float header, float pad, float s)
	{
		string text = (view.State.Receiving ? Loc.T("Receive from your phone") : Loc.T("Send to your phone"));
		ChatText title = _title;
		float num = 24f * s;
		_closeRect = SKRect.Create(w - 10f * s - num, (header - num) / 2f, num, num);
		float num2 = pad;
		float baseline = header / 2f + title.Size * 0.36f;
		_ink.Color = Ink;
		foreach (ChatRun item in title.Fit(text, bold: true, _closeRect.Left - pad - 8f * s))
		{
			title.Draw(canvas, item, num2, baseline, _ink);
			num2 += item.Width;
		}
		if (_hover == Part.Close)
		{
			_fill.Color = new SKColor(232, 59, 48);
			canvas.DrawOval(_closeRect, _fill);
			Lucide.Draw(canvas, LucideIcon.X, _closeRect.MidX, _closeRect.MidY, 14f * s, SKColors.White);
		}
		else
		{
			_stroke.Color = Ink.WithAlpha(46);
			_stroke.StrokeWidth = 1f;
			canvas.DrawOval(SKRect.Inflate(_closeRect, -0.5f, -0.5f), _stroke);
			Lucide.Draw(canvas, LucideIcon.X, _closeRect.MidX, _closeRect.MidY, 14f * s, Ink.WithAlpha(216));
		}
	}

	private void DrawCode(SKCanvas canvas, PhoneShareState state, SKRect box, float s)
	{
		_fill.Color = SKColors.White;
		canvas.DrawRoundRect(box, 12f * s, _fill);
		int num = state.Modules.Length;
		if (num == 0)
		{
			return;
		}
		float num2 = 10f * s;
		float num3 = MathF.Max(1f, MathF.Floor((box.Width - num2 * 2f) / (float)num));
		float num4 = MathF.Round(box.Left + (box.Width - num3 * (float)num) / 2f);
		float num5 = MathF.Round(box.Top + (box.Height - num3 * (float)num) / 2f);
		_fill.Color = SKColors.Black;
		_fill.IsAntialias = false;
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				if (state.Modules[i][j])
				{
					canvas.DrawRect(num4 + (float)j * num3, num5 + (float)i * num3, num3, num3, _fill);
				}
			}
		}
		_fill.IsAntialias = true;
		float num6 = box.Width * 0.12f;
		float num7 = -5f * s;
		SKRect sKRect = SKRect.Inflate(box, 0f - num7, 0f - num7);
		_stroke.Color = _accent;
		_stroke.StrokeWidth = 2.5f * s;
		_stroke.StrokeCap = SKStrokeCap.Round;
		(float, float, int, int)[] array = new(float, float, int, int)[4]
		{
			(sKRect.Left, sKRect.Top, 1, 1),
			(sKRect.Right, sKRect.Top, -1, 1),
			(sKRect.Left, sKRect.Bottom, 1, -1),
			(sKRect.Right, sKRect.Bottom, -1, -1)
		};
		for (int k = 0; k < array.Length; k++)
		{
			var (num8, num9, num10, num11) = array[k];
			canvas.DrawLine(num8, num9, num8 + (float)num10 * num6, num9, _stroke);
			canvas.DrawLine(num8, num9, num8, num9 + (float)num11 * num6, _stroke);
		}
		bool flag = _scan != null && state.Downloads == 0 && state.Uploads == 0 && num > 0;
		Volatile.Write(ref _scanShowing, flag);
		if (!flag)
		{
			return;
		}
		float num12 = (float)(_scanClock.Elapsed.TotalSeconds % 2.6 / 2.6);
		float num13 = box.Top + box.Height * (0.5f - 0.5f * MathF.Cos(num12 * (float)Math.PI * 2f));
		float num14 = 22f * s;
		using SKShader shader = SKShader.CreateLinearGradient(new SKPoint(0f, num13 - num14), new SKPoint(0f, num13 + num14), new SKColor[3]
		{
			_accent.WithAlpha(0),
			_accent.WithAlpha(85),
			_accent.WithAlpha(0)
		}, SKShaderTileMode.Clamp);
		using SKPaint paint = new SKPaint
		{
			Shader = shader
		};
		canvas.Save();
		canvas.ClipRoundRect(box, 12f * s, SKClipOperation.Intersect, antialias: true);
		canvas.DrawRect(new SKRect(box.Left, num13 - num14, box.Right, num13 + num14), paint);
		canvas.Restore();
	}

	private void DrawRow(SKCanvas canvas, Row row, float left, float top, float s)
	{
		ChatText text = row.Text;
		if (row.Bullet)
		{
			_fill.Color = _accent;
			float num = 4f * s;
			canvas.DrawRect(SKRect.Create(left + 3f * s, top + (text.LineHeight - num) / 2f, num, num), _fill);
		}
		foreach (PlacedRun run in row.Runs)
		{
			_ink.Color = ((row.Hit != 0 && _hover == row.Hit) ? run.Color.WithAlpha(byte.MaxValue) : run.Color);
			float baseline = top + (float)run.Line * text.LineHeight + (text.LineHeight - text.Size) / 2f + text.Ascent * 0.92f;
			text.Draw(canvas, run.Run, left + run.X, baseline, _ink);
		}
		if (row.Hit != 0 && _hover == row.Hit)
		{
			float num2 = (from r in row.Runs
				where r.Line == row.Lines - 1
				select r.X + r.Run.Width).DefaultIfEmpty(0f).Max();
			float num3 = top + (float)row.Lines * text.LineHeight - 3f * s;
			_stroke.Color = _accent;
			_stroke.StrokeWidth = 1f * s;
			canvas.DrawLine(left, num3, left + num2, num3, _stroke);
		}
	}

	public void AskBeforeClosing()
	{
		UiThread.Post(delegate
		{
			_confirming = true;
			Draw();
		});
	}

	private void DrawConfirm(SKCanvas canvas, float w, float pad, float s)
	{
		ChatText text = _body;
		ChatText small = _small;
		float num = 8f * s;
		float num2 = _doneRect.Top - small.Size * 1.5f - text.Size * 1.4f - num;
		_fill.Color = _surface.WithAlpha(byte.MaxValue);
		canvas.DrawRect(new SKRect(0f, num2 - 6f * s, w, _doneRect.Top - 4f * s), _fill);
		float num3 = num2 + text.Size;
		List<ChatRun> list = text.Fit(Loc.T("Close and disconnect your phone?"), bold: true, w - pad * 2f);
		float num4 = pad;
		_ink.Color = Ink;
		foreach (ChatRun item in list)
		{
			text.Draw(canvas, item, num4, num3, _ink);
			num4 += item.Width;
		}
		num3 += small.Size * 1.45f;
		num4 = pad;
		_ink.Color = Ink.WithAlpha(153);
		foreach (ChatRun item2 in small.Fit(Loc.T("Its page stops working on your phone."), bold: false, w - pad * 2f))
		{
			small.Draw(canvas, item2, num4, num3, _ink);
			num4 += item2.Width;
		}
		float num5 = 8f * s;
		float num6 = (_doneRect.Width - num5) / 2f;
		_keepRect = new SKRect(_doneRect.Left, _doneRect.Top, _doneRect.Left + num6, _doneRect.Bottom);
		_confirmRect = new SKRect(_keepRect.Right + num5, _doneRect.Top, _doneRect.Right, _doneRect.Bottom);
		_fill.Color = ((_hover == Part.KeepOpen) ? new SKColor(220, 217, 210) : Ink);
		canvas.DrawRoundRect(_keepRect, _keepRect.Height / 2f, _fill);
		Label(Loc.T("Keep open"), _keepRect, ButtonInk);
		_fill.Color = ((_hover == Part.ConfirmClose) ? CloseRed.WithAlpha(byte.MaxValue) : CloseRed.WithAlpha(216));
		canvas.DrawRoundRect(_confirmRect, _confirmRect.Height / 2f, _fill);
		Label(Loc.T("Close"), _confirmRect, SKColors.White);
		void Label(string label, SKRect rect, SKColor color)
		{
			List<ChatRun> list2 = text.Fit(label, bold: true, rect.Width - 12f * s);
			float num7 = rect.MidX - list2.Sum((ChatRun r) => r.Width) / 2f;
			float baseline = rect.MidY + text.Size * 0.36f;
			_ink.Color = color;
			foreach (ChatRun item3 in list2)
			{
				text.Draw(canvas, item3, num7, baseline, _ink);
				num7 += item3.Width;
			}
		}
	}

	private void DrawDone(SKCanvas canvas, float s)
	{
		bool flag = _hover == Part.Done;
		_fill.Color = (flag ? new SKColor(220, 217, 210) : Ink);
		canvas.DrawRoundRect(_doneRect, _doneRect.Height / 2f, _fill);
		ChatText body = _body;
		List<ChatRun> list = body.Fit(Loc.T("Done"), bold: true, _doneRect.Width - 16f * s);
		float num = _doneRect.MidX - list.Sum((ChatRun r) => r.Width) / 2f;
		float baseline = _doneRect.MidY + body.Size * 0.36f;
		_ink.Color = ButtonInk;
		foreach (ChatRun item in list)
		{
			body.Draw(canvas, item, num, baseline, _ink);
			num += item.Width;
		}
	}
}
