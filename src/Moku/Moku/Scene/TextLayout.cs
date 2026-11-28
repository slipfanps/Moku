using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using HarfBuzzSharp;
using Moku.Core.Text;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace Moku.Scene;

internal static class TextLayout
{
	[CompilerGenerated]
	private sealed class _003CPieces_003Ed__2 : IEnumerable<(string Text, SKFont Font, bool RightToLeft)>, IEnumerable, IEnumerator<(string Text, SKFont Font, bool RightToLeft)>, IEnumerator, IDisposable
	{
		private int _003C_003E1__state;

		private (string Text, SKFont Font, bool RightToLeft) _003C_003E2__current;

		private int _003C_003El__initialThreadId;

		private string text;

		public string _003C_003E3__text;

		private SKFont font;

		public SKFont _003C_003E3__font;

		private Func<int, SKFont, SKFont?> fallback;

		public Func<int, SKFont, SKFont?> _003C_003E3__fallback;

		private IEnumerator<BidiRun> _003C_003E7__wrap1;

		private BidiRun _003Crun_003E5__3;

		private List<(string Text, SKFont Font)>.Enumerator _003C_003E7__wrap3;

		(string Text, SKFont Font, bool RightToLeft) IEnumerator<(string Text, SKFont Font, bool RightToLeft)>.Current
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
		public _003CPieces_003Ed__2(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
			_003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
		}

		[DebuggerHidden]
		void IDisposable.Dispose()
		{
			int num = _003C_003E1__state;
			if ((uint)(num - -4) <= 1u || num == 1)
			{
				try
				{
					if (num == -4 || num == 1)
					{
						try
						{
						}
						finally
						{
							_003C_003Em__Finally2();
						}
					}
				}
				finally
				{
					_003C_003Em__Finally1();
				}
			}
			_003C_003E7__wrap1 = null;
			_003C_003E7__wrap3 = default(List<(string, SKFont)>.Enumerator);
			_003C_003E1__state = -2;
		}

		private bool MoveNext()
		{
			try
			{
				int num = _003C_003E1__state;
				if (num != 0)
				{
					if (num != 1)
					{
						return false;
					}
					_003C_003E1__state = -4;
					goto IL_00f4;
				}
				_003C_003E1__state = -1;
				_003C_003E7__wrap1 = Bidi.VisualRuns(text).GetEnumerator();
				_003C_003E1__state = -3;
				goto IL_0113;
				IL_00f4:
				if (_003C_003E7__wrap3.MoveNext())
				{
					(string Text, SKFont Font) current = _003C_003E7__wrap3.Current;
					string item = current.Text;
					SKFont item2 = current.Font;
					_003C_003E2__current = (Text: item, Font: item2, RightToLeft: _003Crun_003E5__3.RightToLeft);
					_003C_003E1__state = 1;
					return true;
				}
				_003C_003Em__Finally2();
				_003C_003E7__wrap3 = default(List<(string, SKFont)>.Enumerator);
				goto IL_0113;
				IL_0113:
				if (_003C_003E7__wrap1.MoveNext())
				{
					_003Crun_003E5__3 = _003C_003E7__wrap1.Current;
					List<(string, SKFont)> list = FontRuns(text.Substring(_003Crun_003E5__3.Start, _003Crun_003E5__3.Length), font, fallback);
					if (_003Crun_003E5__3.RightToLeft)
					{
						list.Reverse();
					}
					_003C_003E7__wrap3 = list.GetEnumerator();
					_003C_003E1__state = -4;
					goto IL_00f4;
				}
				_003C_003Em__Finally1();
				_003C_003E7__wrap1 = null;
				return false;
			}
			catch
			{
				//try-fault
				((IDisposable)this).Dispose();
				throw;
			}
		}

		bool IEnumerator.MoveNext()
		{
			//ILSpy generated this explicit interface implementation from .override directive in MoveNext
			return this.MoveNext();
		}

		private void _003C_003Em__Finally1()
		{
			_003C_003E1__state = -1;
			if (_003C_003E7__wrap1 != null)
			{
				_003C_003E7__wrap1.Dispose();
			}
		}

		private void _003C_003Em__Finally2()
		{
			_003C_003E1__state = -3;
			((IDisposable)_003C_003E7__wrap3/*cast due to .constrained prefix*/).Dispose();
		}

		[DebuggerHidden]
		void IEnumerator.Reset()
		{
			throw new NotSupportedException();
		}

		[DebuggerHidden]
		IEnumerator<(string Text, SKFont Font, bool RightToLeft)> IEnumerable<(string Text, SKFont Font, bool RightToLeft)>.GetEnumerator()
		{
			_003CPieces_003Ed__2 _003CPieces_003Ed__;
			if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
			{
				_003C_003E1__state = 0;
				_003CPieces_003Ed__ = this;
			}
			else
			{
				_003CPieces_003Ed__ = new _003CPieces_003Ed__2(0);
			}
			_003CPieces_003Ed__.text = _003C_003E3__text;
			_003CPieces_003Ed__.font = _003C_003E3__font;
			_003CPieces_003Ed__.fallback = _003C_003E3__fallback;
			return _003CPieces_003Ed__;
		}

		[DebuggerHidden]
		IEnumerator IEnumerable.GetEnumerator()
		{
			return ((IEnumerable<(string, SKFont, bool)>)this).GetEnumerator();
		}
	}

	public static (SKTextBlob? Blob, float Width) Build(string text, SKFont font, Func<int, SKFont, SKFont?> fallback, Func<SKTypeface, SKShaper> shaperFor)
	{
		using SKTextBlobBuilder sKTextBlobBuilder = new SKTextBlobBuilder();
		float num = 0f;
		foreach (var item4 in Pieces(text, font, fallback))
		{
			string item = item4.Text;
			SKFont item2 = item4.Font;
			bool item3 = item4.RightToLeft;
			SKShaper.Result result = Shape(shaperFor(item2.Typeface), item, item2, item3);
			if (result.Codepoints.Length != 0)
			{
				SKPositionedRunBuffer sKPositionedRunBuffer = sKTextBlobBuilder.AllocatePositionedRun(item2, result.Codepoints.Length, null);
				Span<ushort> glyphs = sKPositionedRunBuffer.Glyphs;
				Span<SKPoint> positions = sKPositionedRunBuffer.Positions;
				for (int i = 0; i < result.Codepoints.Length; i++)
				{
					glyphs[i] = (ushort)result.Codepoints[i];
					positions[i] = new SKPoint(num + result.Points[i].X, result.Points[i].Y);
				}
				num += result.Width;
			}
		}
		return (Blob: sKTextBlobBuilder.Build(), Width: num);
	}

	public static float Measure(string text, SKFont font, Func<int, SKFont, SKFont?> fallback, Func<SKTypeface, SKShaper> shaperFor)
	{
		return Pieces(text, font, fallback).Sum<(string, SKFont, bool)>(((string Text, SKFont Font, bool RightToLeft) p) => Shape(shaperFor(p.Font.Typeface), p.Text, p.Font, p.RightToLeft).Width);
	}

	[IteratorStateMachine(typeof(_003CPieces_003Ed__2))]
	private static IEnumerable<(string Text, SKFont Font, bool RightToLeft)> Pieces(string text, SKFont font, Func<int, SKFont, SKFont?> fallback)
	{
		//yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
		return new _003CPieces_003Ed__2(-2)
		{
			_003C_003E3__text = text,
			_003C_003E3__font = font,
			_003C_003E3__fallback = fallback
		};
	}

	public static List<(string Text, SKFont Font)> FontRuns(string text, SKFont font, Func<int, SKFont, SKFont?> fallback)
	{
		List<(string, SKFont)> list = new List<(string, SKFont)>();
		StringBuilder stringBuilder = new StringBuilder();
		SKFont sKFont = null;
		foreach (Rune item in text.EnumerateRunes())
		{
			SKFont sKFont2 = ((sKFont != null && IsJoiner(item)) ? sKFont : ((item.Value <= 127 || font.Typeface.ContainsGlyph(item.Value)) ? font : fallback(item.Value, font)));
			if (sKFont2 != null)
			{
				if (sKFont != null && sKFont2 != sKFont)
				{
					list.Add((stringBuilder.ToString(), sKFont));
					stringBuilder.Clear();
				}
				sKFont = sKFont2;
				stringBuilder.Append(item.ToString());
			}
		}
		if (sKFont != null && stringBuilder.Length > 0)
		{
			list.Add((stringBuilder.ToString(), sKFont));
		}
		return list;
	}

	public static bool IsJoiner(Rune rune)
	{
		int value = rune.Value;
		if (value >= 917536)
		{
			if (value <= 917631)
			{
				goto IL_0046;
			}
		}
		else if (value >= 127995)
		{
			if (value <= 127999)
			{
				goto IL_0046;
			}
		}
		else if (value == 8205 || value == 8419 || (uint)(value - 65038) <= 1u)
		{
			goto IL_0046;
		}
		bool flag = false;
		goto IL_004c;
		IL_004c:
		bool flag2 = flag;
		if (!flag2)
		{
			UnicodeCategory unicodeCategory = Rune.GetUnicodeCategory(rune);
			bool flag3 = (uint)(unicodeCategory - 5) <= 2u;
			flag2 = flag3;
		}
		return flag2;
		IL_0046:
		flag = true;
		goto IL_004c;
	}

	private static SKShaper.Result Shape(SKShaper shaper, string text, SKFont font, bool rightToLeft)
	{
		using HarfBuzzSharp.Buffer buffer = new HarfBuzzSharp.Buffer();
		buffer.AddUtf16(text);
		buffer.GuessSegmentProperties();
		buffer.Direction = (rightToLeft ? Direction.RightToLeft : Direction.LeftToRight);
		return shaper.Shape(buffer, font);
	}
}
