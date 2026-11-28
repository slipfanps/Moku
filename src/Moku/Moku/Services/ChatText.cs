using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Moku.Scene;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace Moku.Services;

internal sealed class ChatText : IDisposable
{
	[CompilerGenerated]
	private sealed class _003CCut_003Ed__28 : IEnumerable<(bool NewLine, List<ChatRun> Runs)>, IEnumerable, IEnumerator<(bool NewLine, List<ChatRun> Runs)>, IEnumerator, IDisposable
	{
		private int _003C_003E1__state;

		private (bool NewLine, List<ChatRun> Runs) _003C_003E2__current;

		private int _003C_003El__initialThreadId;

		private float firstRoom;

		public float _003C_003E3__firstRoom;

		public ChatText _003C_003E4__this;

		private string word;

		public string _003C_003E3__word;

		private bool bold;

		public bool _003C_003E3__bold;

		private float width;

		public float _003C_003E3__width;

		private List<string> _003Crunes_003E5__2;

		private int _003Cend_003E5__3;

		(bool NewLine, List<ChatRun> Runs) IEnumerator<(bool NewLine, List<ChatRun> Runs)>.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		object IEnumerator.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		[DebuggerHidden]
		public _003CCut_003Ed__28(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
			_003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
		}

		[DebuggerHidden]
		void IDisposable.Dispose()
		{
			_003Crunes_003E5__2 = null;
			_003C_003E1__state = -2;
		}

		private bool MoveNext()
		{
			int num = _003C_003E1__state;
			ChatText chatText = _003C_003E4__this;
			float num3;
			int num2;
			bool flag;
			switch (num)
			{
			default:
				return false;
			case 0:
				_003C_003E1__state = -1;
				num3 = Math.Max(firstRoom, chatText.Size);
				num2 = 0;
				flag = true;
				_003Crunes_003E5__2 = (from r in word.EnumerateRunes()
					select r.ToString()).ToList();
				break;
			case 1:
				_003C_003E1__state = -1;
				flag = false;
				num2 = _003Cend_003E5__3;
				num3 = width;
				break;
			}
			if (num2 < _003Crunes_003E5__2.Count)
			{
				_003Cend_003E5__3 = num2 + 1;
				while (_003Cend_003E5__3 < _003Crunes_003E5__2.Count && chatText.Shape(string.Concat(_003Crunes_003E5__2.Skip(num2).Take(_003Cend_003E5__3 + 1 - num2)), bold).Sum((ChatRun r) => r.Width) <= num3)
				{
					_003Cend_003E5__3++;
				}
				_003C_003E2__current = (NewLine: !flag, Runs: chatText.Shape(string.Concat(_003Crunes_003E5__2.Skip(num2).Take(_003Cend_003E5__3 - num2)), bold));
				_003C_003E1__state = 1;
				return true;
			}
			return false;
		}

		bool IEnumerator.MoveNext()
		{
			//ILSpy generated this explicit interface implementation from .override directive in MoveNext
			return this.MoveNext();
		}

		[DebuggerHidden]
		void IEnumerator.Reset()
		{
			throw new NotSupportedException();
		}

		[DebuggerHidden]
		IEnumerator<(bool NewLine, List<ChatRun> Runs)> IEnumerable<(bool NewLine, List<ChatRun> Runs)>.GetEnumerator()
		{
			_003CCut_003Ed__28 _003CCut_003Ed__;
			if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
			{
				_003C_003E1__state = 0;
				_003CCut_003Ed__ = this;
			}
			else
			{
				_003CCut_003Ed__ = new _003CCut_003Ed__28(0)
				{
					_003C_003E4__this = _003C_003E4__this
				};
			}
			_003CCut_003Ed__.word = _003C_003E3__word;
			_003CCut_003Ed__.bold = _003C_003E3__bold;
			_003CCut_003Ed__.firstRoom = _003C_003E3__firstRoom;
			_003CCut_003Ed__.width = _003C_003E3__width;
			return _003CCut_003Ed__;
		}

		[DebuggerHidden]
		IEnumerator IEnumerable.GetEnumerator()
		{
			return ((IEnumerable<(bool, List<ChatRun>)>)this).GetEnumerator();
		}
	}

	private readonly SKTypeface _regular;

	private readonly SKTypeface _bold;

	private readonly Dictionary<(int Codepoint, bool Bold), SKTypeface?> _fallback = new Dictionary<(int, bool), SKTypeface>();

	private readonly Dictionary<SKTypeface, SKShaper> _shapers = new Dictionary<SKTypeface, SKShaper>();

	private readonly Dictionary<SKTypeface, SKFont> _fonts = new Dictionary<SKTypeface, SKFont>();

	private readonly List<SKTypeface> _owned = new List<SKTypeface>();

	private readonly Dictionary<(string Word, bool Bold), List<ChatRun>> _words = new Dictionary<(string, bool), List<ChatRun>>();

	private const int MaxCachedWords = 5000;

	private const string SystemFamily = "Segoe UI";

	public float Size { get; }

	public float LineHeight => Size * 1.36f;

	public float Ascent { get; }

	public ChatText(float size)
	{
		Size = size;
		// Inter, the island's one face; other scripts fall back per character.
		_regular = BrandFonts.Inter(SKFontStyleWeight.Normal) ?? SystemFace(SKFontStyleWeight.Normal) ?? SKTypeface.Default;
		_bold = BrandFonts.Inter(SKFontStyleWeight.SemiBold) ?? SystemFace(SKFontStyleWeight.SemiBold) ?? _regular;
		Ascent = 0f - FontFor(_regular).Metrics.Ascent;
	}

	private SKTypeface? SystemFace(SKFontStyleWeight weight)
	{
		SKTypeface sKTypeface = SKTypeface.FromFamilyName("Segoe UI", weight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
		if (sKTypeface == null)
		{
			return null;
		}
		return Own(sKTypeface);
	}

	private SKTypeface Own(SKTypeface typeface)
	{
		if (!_owned.Contains(typeface))
		{
			_owned.Add(typeface);
		}
		return typeface;
	}

	private SKFont FontFor(SKTypeface typeface)
	{
		if (_fonts.TryGetValue(typeface, out SKFont value))
		{
			return value;
		}
		value = new SKFont(typeface, Size)
		{
			Subpixel = true,
			Edging = SKFontEdging.Antialias
		};
		_fonts[typeface] = value;
		return value;
	}

	private SKTypeface? TypefaceFor(int codepoint, bool bold)
	{
		SKTypeface sKTypeface = (bold ? _bold : _regular);
		if (sKTypeface.ContainsGlyph(codepoint))
		{
			return sKTypeface;
		}
		if (_fallback.TryGetValue((codepoint, bold), out SKTypeface value))
		{
			return value;
		}
		SKTypeface sKTypeface2 = SKFontManager.Default.MatchCharacter("Segoe UI", bold ? SKFontStyleWeight.SemiBold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright, null, codepoint);
		if (sKTypeface2 != null && sKTypeface2.ContainsGlyph(codepoint))
		{
			value = Own(sKTypeface2);
		}
		else
		{
			sKTypeface2?.Dispose();
			value = null;
		}
		_fallback[(codepoint, bold)] = value;
		return value;
	}

	private static bool Joins(Rune rune, Rune previous)
	{
		int value = rune.Value;
		if (previous.Value == 8205)
		{
			return true;
		}
		if ((value == 8205 || value == 8419 || (uint)(value - 65038) <= 1u) ? true : false)
		{
			return true;
		}
		if (value >= 127995 && value <= 127999)
		{
			return true;
		}
		if (value >= 917536 && value <= 917631)
		{
			return true;
		}
		UnicodeCategory unicodeCategory = Rune.GetUnicodeCategory(rune);
		if ((uint)(unicodeCategory - 5) <= 2u)
		{
			return true;
		}
		return false;
	}

	private List<ChatRun> Word(string word, bool bold)
	{
		if (_words.TryGetValue((word, bold), out List<ChatRun> value))
		{
			return value;
		}
		if (_words.Count >= 5000)
		{
			_words.Clear();
		}
		value = Shape(word, bold);
		_words[(word, bold)] = value;
		return value;
	}

	private List<ChatRun> Shape(string text, bool bold)
	{
		List<ChatRun> list = new List<ChatRun>();
		if (text.Length == 0)
		{
			return list;
		}
		StringBuilder stringBuilder = new StringBuilder();
		SKTypeface sKTypeface = null;
		Rune previous = default(Rune);
		foreach (Rune item in text.EnumerateRunes())
		{
			SKTypeface sKTypeface2 = ((sKTypeface != null && Joins(item, previous)) ? sKTypeface : TypefaceFor(item.Value, bold));
			if (sKTypeface2 != null)
			{
				if (sKTypeface != null && sKTypeface2 != sKTypeface)
				{
					list.Add(ShapeRun(stringBuilder.ToString(), sKTypeface));
					stringBuilder.Clear();
				}
				sKTypeface = sKTypeface2;
				stringBuilder.Append(item.ToString());
				previous = item;
			}
		}
		if (sKTypeface != null && stringBuilder.Length > 0)
		{
			list.Add(ShapeRun(stringBuilder.ToString(), sKTypeface));
		}
		return list;
	}

	private ChatRun ShapeRun(string text, SKTypeface typeface)
	{
		if (!_shapers.TryGetValue(typeface, out SKShaper value))
		{
			value = new SKShaper(typeface);
			_shapers[typeface] = value;
		}
		SKFont font = FontFor(typeface);
		SKShaper.Result result = value.Shape(text, font);
		ushort[] array = new ushort[result.Codepoints.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = (ushort)result.Codepoints[i];
		}
		return new ChatRun(font, array, result.Points, result.Width);
	}

	public float SpaceWidth(bool bold)
	{
		return FontFor(bold ? _bold : _regular).MeasureText(" ");
	}

	public (List<PlacedRun> Runs, int Lines) Wrap(IEnumerable<(string Text, bool Bold, SKColor Color)> words, float firstLineStart, float width)
	{
		List<PlacedRun> list = new List<PlacedRun>();
		float num = firstLineStart;
		int num2 = 0;
		foreach (var (text, bold, color) in words)
		{
			if (text.Length == 0)
			{
				continue;
			}
			List<ChatRun> list2 = Word(text, bold);
			float num3 = list2.Sum((ChatRun r) => r.Width);
			float num4 = SpaceWidth(bold);
			if (num > 0f && num + num3 > width)
			{
				num2++;
				num = 0f;
			}
			if (num3 > width)
			{
				foreach (var item in Cut(text, bold, width - num, width))
				{
					if (item.NewLine)
					{
						num2++;
						num = 0f;
					}
					foreach (ChatRun item2 in item.Runs)
					{
						list.Add(new PlacedRun(item2, num, num2, color));
						num += item2.Width;
					}
				}
				num += num4;
				continue;
			}
			foreach (ChatRun item3 in list2)
			{
				list.Add(new PlacedRun(item3, num, num2, color));
				num += item3.Width;
			}
			num += num4;
		}
		return (Runs: list, Lines: num2 + 1);
	}

	[IteratorStateMachine(typeof(_003CCut_003Ed__28))]
	private IEnumerable<(bool NewLine, List<ChatRun> Runs)> Cut(string word, bool bold, float firstRoom, float width)
	{
		//yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
		return new _003CCut_003Ed__28(-2)
		{
			_003C_003E4__this = this,
			_003C_003E3__word = word,
			_003C_003E3__bold = bold,
			_003C_003E3__firstRoom = firstRoom,
			_003C_003E3__width = width
		};
	}

	public List<ChatRun> Fit(string text, bool bold, float width)
	{
		List<ChatRun> list = Shape(text, bold);
		if (list.Sum((ChatRun r) => r.Width) <= width)
		{
			return list;
		}
		List<string> list2 = (from r in text.EnumerateRunes()
			select r.ToString()).ToList();
		int num = 0;
		int num2 = list2.Count;
		while (num < num2)
		{
			int num3 = (num + num2 + 1) / 2;
			if (Shape(string.Concat(list2.Take(num3)).TrimEnd() + "…", bold).Sum((ChatRun r) => r.Width) <= width)
			{
				num = num3;
			}
			else
			{
				num2 = num3 - 1;
			}
		}
		return Shape(string.Concat(list2.Take(num)).TrimEnd() + "…", bold);
	}

	public void Draw(SKCanvas canvas, ChatRun run, float x, float baseline, SKPaint paint)
	{
		if (run.Glyphs.Length == 0)
		{
			return;
		}
		using SKTextBlobBuilder sKTextBlobBuilder = new SKTextBlobBuilder();
		SKPositionedRunBuffer sKPositionedRunBuffer = sKTextBlobBuilder.AllocatePositionedRun(run.Font, run.Glyphs.Length, null);
		Span<ushort> glyphs = sKPositionedRunBuffer.Glyphs;
		Span<SKPoint> positions = sKPositionedRunBuffer.Positions;
		for (int i = 0; i < run.Glyphs.Length; i++)
		{
			glyphs[i] = run.Glyphs[i];
			positions[i] = new SKPoint(x + run.Points[i].X, baseline + run.Points[i].Y);
		}
		using SKTextBlob sKTextBlob = sKTextBlobBuilder.Build();
		if (sKTextBlob != null)
		{
			canvas.DrawText(sKTextBlob, 0f, 0f, paint);
		}
	}

	public void Dispose()
	{
		_words.Clear();
		foreach (SKShaper value in _shapers.Values)
		{
			value.Dispose();
		}
		foreach (SKFont value2 in _fonts.Values)
		{
			value2.Dispose();
		}
		foreach (SKTypeface item in _owned)
		{
			item.Dispose();
		}
		_shapers.Clear();
		_fonts.Clear();
		_owned.Clear();
	}
}
