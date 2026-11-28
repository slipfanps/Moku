using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;

namespace Moku.Scene;

public static class DayLetters
{
	private const float T = 0.145f;

	private const float H = 0.172f;

	private const float Gap = 0.06f;

	private const float Slant = 0.17f;

	private const float Hi = 0.0725f;

	private const float Lo = 0.9275f;

	private const float Mid = 0.5f;

	private const float BowlRadius = 0.21375f;

	private static readonly Dictionary<char, (SKPath Path, float Width)> Known = new Dictionary<char, (SKPath, float)>();

	public static (SKPath Path, float Width) Letter(char letter)
	{
		lock (Known)
		{
			if (Known.TryGetValue(letter, out (SKPath, float) value))
			{
				return value;
			}
			using SKPath sKPath = new SKPath();
			List<SKPath> list = new List<SKPath>();
			float num = Build(letter, sKPath, list);
			using SKPaint sKPaint = new SKPaint
			{
				Style = SKPaintStyle.Stroke,
				StrokeWidth = 0.145f,
				StrokeCap = SKStrokeCap.Butt,
				StrokeJoin = SKStrokeJoin.Miter,
				StrokeMiter = 12f,
				IsAntialias = true
			};
			using SKPath sKPath2 = new SKPath();
			sKPaint.GetFillPath(sKPath, sKPath2);
			SKPath sKPath3 = sKPath2.Simplify() ?? new SKPath(sKPath2);
			foreach (SKPath item2 in list)
			{
				SKPath obj = sKPath3.Op(item2, SKPathOp.Union) ?? sKPath3;
				if (obj != sKPath3)
				{
					sKPath3.Dispose();
				}
				sKPath3 = obj;
				item2.Dispose();
			}
			using SKPath sKPath4 = new SKPath();
			sKPath4.AddRect(new SKRect(-1f, 0f, num + 1f, 1f));
			SKPath item = sKPath3.Op(sKPath4, SKPathOp.Intersect) ?? new SKPath();
			sKPath3.Dispose();
			return Known[letter] = (item, num);
		}
	}

	public static float Width(string word, float capHeight, float tracking)
	{
		return word.Sum((char c) => Letter(c).Width) * capHeight + tracking * (float)Math.Max(0, word.Length - 1);
	}

	public static void Draw(SKCanvas canvas, string word, float x, float baseline, float capHeight, float tracking, SKPaint paint)
	{
		for (int i = 0; i < word.Length; i++)
		{
			var (path, num) = Letter(word[i]);
			canvas.Save();
			canvas.Translate(x, baseline - capHeight);
			canvas.Scale(capHeight);
			canvas.DrawPath(path, paint);
			canvas.Restore();
			x += num * capHeight + tracking;
		}
	}

	public static void AddTo(SKPath into, string word, float x, float baseline, float capHeight, float tracking)
	{
		for (int i = 0; i < word.Length; i++)
		{
			var (other, num) = Letter(word[i]);
			into.AddPath(other, SKMatrix.CreateScaleTranslation(capHeight, capHeight, x, baseline - capHeight));
			x += num * capHeight + tracking;
		}
	}

	private static float Build(char letter, SKPath p, List<SKPath> pieces)
	{
		switch (letter)
		{
		case 'I':
			Stem(0.0725f);
			return 0.145f;
		case 'T':
			Poly(new float[8] { 0f, 0f, 0.88f, 0f, 0.71f, 0.145f, 0.17f, 0.145f });
			Line(0.44f, 0.0725f, 0.44f, 1.1f);
			return 0.88f;
		case 'H':
			Stem(0.8075f);
			Line(0.0725f, 0.4275f, 0.0725f, 1.1f);
			Line(0.0725f, 0.5f, 0.8075f, 0.5f);
			return 0.88f;
		case 'E':
			Line(0f, 0.0725f, 0.68f, 0.0725f);
			Line(0.03f, 0.5f, 0.68f, 0.5f);
			BarOutBottom(0f, 0.68f, 0.855f);
			return 0.68f;
		case 'F':
			BarOutTop(0f, 0.72f, 0f);
			Line(0f, 0.5f, 0.6048f, 0.5f);
			Line(0.0725f, 0.4275f, 0.0725f, 1.1f);
			return 0.72f;
		case 'O':
			p.AddCircle(0.5f, 0.5f, 0.4275f);
			return 1f;
		case 'D':
			BarOutTop(0f, 0.33999997f, 0f);
			BarOutBottom(0f, 0.33999997f, 0.855f);
			Arc(0.33999997f, 0.5f, 0.4275f, -90f, 180f, join: false);
			return 0.84f;
		case 'U':
			p.MoveTo(0.0725f, -0.1f);
			p.LineTo(0.0725f, 0.57f);
			Arc(0.43f, 0.57f, 0.35750002f, 180f, -180f, join: true);
			p.LineTo(0.7875f, 0.36f);
			return 0.86f;
		case 'S':
			p.MoveTo(0.51625f, 0.0725f);
			p.LineTo(0.29625002f, 0.0725f);
			Arc(0.29625002f, 0.29625002f, 0.22375001f, -90f, -180f, join: true);
			p.LineTo(87f / 160f, 0.48000002f);
			Arc(87f / 160f, 0.70375f, 0.22375001f, -90f, 180f, join: true);
			p.LineTo(0.32375f, 0.9275f);
			return 0.84f;
		case 'R':
			BarOutTop(0f, 0.58375f, 0f);
			Arc(0.58375f, 0.28625f, 0.21375f, -90f, 180f, join: false);
			p.LineTo(0.0725f, 0.5f);
			Line(0.0725f, 0.4275f, 0.0725f, 1.1f);
			Poly(new float[8] { 0.38f, 0.5f, 0.552f, 0.5f, 0.9f, 1f, 0.728f, 1f });
			return 0.9f;
		case 'A':
			Poly(new float[8] { 0f, 1f, 0.172f, 1f, 0.572f, 0f, 0.4f, 0f });
			Poly(new float[8] { 0.4f, 0f, 0.572f, 0f, 0.804f, 0.58f, 0.63199997f, 0.58f });
			Poly(new float[8] { 0.688f, 0.72f, 0.86f, 0.72f, 1f, 1f, 0.828f, 1f });
			return 1f;
		case 'Y':
			Poly(new float[8] { 0.808f, 0f, 0.98f, 0f, 0.39200002f, 1f, 0.22f, 1f });
			Poly(new float[8] { 0f, 0f, 0.172f, 0f, 0.472f, 0.5f, 0.3f, 0.5f });
			return 0.98f;
		case 'N':
			Stem(0.7875f);
			Poly(new float[8] { 0f, 0f, 0.25f, 0f, 0.7875f, 0.68f, 0.7875f, 1f });
			return 0.86f;
		case 'M':
			Stem(1.0875f);
			p.MoveTo(0.01461111f, -0.1f);
			p.LineTo(0.6f, 0.72f);
			p.LineTo(1.0875f, 0f);
			p.LineTo(1.1552083f, -0.1f);
			return 1.16f;
		case 'W':
			Poly(new float[8] { 0f, 0f, 0.172f, 0f, 0.672f, 1f, 0.5f, 1f });
			Poly(new float[8] { 0.54399997f, 0.3f, 0.716f, 0.3f, 1.066f, 1f, 0.894f, 1f });
			Poly(new float[8] { 1.3939999f, 0f, 1.566f, 0f, 1.066f, 1f, 0.894f, 1f });
			return 1.566f;
		default:
			return 0.5f;
		}
		void Arc(float cx, float cy, float r, float start, float sweep, bool join)
		{
			p.ArcTo(new SKRect(cx - r, cy - r, cx + r, cy + r), start, sweep, !join);
		}
		void BarOutBottom(float x0, float x1, float top)
		{
			Poly(new float[8]
			{
				x0 + 0.17f,
				top,
				x1,
				top,
				x1,
				top + 0.145f,
				x0,
				top + 0.145f
			});
		}
		void BarOutTop(float x0, float x1, float top)
		{
			Poly(new float[8]
			{
				x0,
				top,
				x1,
				top,
				x1,
				top + 0.145f,
				x0 + 0.17f,
				top + 0.145f
			});
		}
		void Line(float x0, float y0, float x1, float y1)
		{
			p.MoveTo(x0, y0);
			p.LineTo(x1, y1);
		}
		void Poly(params float[] xy)
		{
			SKPath sKPath = new SKPath();
			sKPath.MoveTo(xy[0], xy[1]);
			for (int i = 2; i < xy.Length; i += 2)
			{
				sKPath.LineTo(xy[i], xy[i + 1]);
			}
			sKPath.Close();
			pieces.Add(sKPath);
		}
		void Stem(float x)
		{
			Line(x, -0.1f, x, 1.1f);
		}
	}
}
