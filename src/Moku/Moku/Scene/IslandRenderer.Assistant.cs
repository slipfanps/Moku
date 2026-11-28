using System;
using System.Collections.Generic;
using Moku.Localization;
using Moku.Services.Assistant;
using SkiaSharp;

namespace Moku.Scene;

/// <summary>
/// Moku in the island (the animation spec, moku-anim-spec.md): five looks across waiting, hearing, thinking,
/// speaking, done and error, and the answer card. Shared rules: white is the user's voice, the accent is
/// Moku; the level is smoothed (fast up, slow down) and gated; motion runs on absolute time or dt, so
/// 60 and 165 Hz look alike; nothing is allocated per frame, no mask filters, SrcOver only. Every look has a
/// Reduce Motion variant in which thinking still visibly breathes.
/// </summary>
public sealed partial class IslandRenderer
{
	private const float BandHeight = 36f;

	private const float AnswerLineHeight = 18f;

	/// <summary>Lines the card grows to after «More» before it scrolls.</summary>
	private const int AnswerExpandedLines = 14;

	private enum AsBeat
	{
		Waiting,
		Hearing,
		Thinking,
		Speaking,
		Rest,
		Done,
		Error
	}

	private static readonly SKColor AsPaper = new SKColor(242, 242, 244);

	private static readonly SKColor AsErrorColor = new SKColor(byte.MaxValue, 69, 58);

	/// <summary>The logo pixel: Moku's colour when the theme accent is white.</summary>
	private static readonly SKColor AsLogoBlue = new SKColor(10, 132, byte.MaxValue);

	private float _asL;

	private float _asLp;

	private readonly float[] _asHist = new float[64];

	private int _asHistHead;

	private float _asHistAcc;

	private float _asTextAlpha;

	private string _asShownText = "";

	private float _asHover;

	private bool _asOutsideWanted;

	private AssistantView _asView = AssistantView.Off;

	private AsBeat _asBeat;

	private double _asBeatSince;

	private SKColor _asMoku = AsLogoBlue;

	// Satellite.
	private float _asSatX;

	private float _asSatV;

	private float _asSatScale = 1f;

	private float _asSatAlpha;

	private SKShader? _asHalo;

	private SKColor _asHaloColor;

	private float _asHaloRadius;

	// Matrix: 13 × 5 dots with phosphor decay.
	private readonly float[] _asDots = new float[65];

	private readonly float[] _asScope = new float[13];

	private int _asMatrixFrame = -1;

	private readonly SKPath _asGridPath = new SKPath();

	private float _asGridDot = -1f;

	// Horizon: one cached end ramp per colour.
	private SKShader? _asRamp;

	private SKColor _asRampColor;

	// String: the path is reused (Rewind), the tint gradient is cached per colour.
	private readonly SKPath _asStringPath = new SKPath();

	private SKShader? _asStringTint;

	private SKColor _asStringTintColor;

	private float _asStringA;

	// Answer card: wrapped once per text or width change, never cut at 600 chars.
	private string _asWrapText = "";

	private float _asWrapWidth;

	private readonly List<string> _asLines = new List<string>();

	private readonly List<int> _asLineStarts = new List<int>();

	private float _asScroll;

	private float _asScrollTarget;

	private double _asManualScrollAt = -100.0;

	// Transcript: ellipsized once per change.
	private string _asEllipsisSource = "";

	private float _asEllipsisWidth;

	private string _asEllipsized = "";

	private string _asThinkLabel = "";

	private int _asThinkSecond = -1;

	/// <summary>Looks whose transcript sits inside the band (the island does not grow for it).</summary>
	public static bool AssistantTranscriptInBand(string look)
	{
		if (!(look == "satellite") && !(look == "matrix"))
		{
			return look == "ring";
		}
		return true;
	}

	/// <summary>(lines shown, all lines) for the card, so the app can size the island before it draws.</summary>
	public (int Shown, int Total) AssistantAnswerLayout(string answer, float cardWidth, int collapsedLines, bool expanded, int maxLines)
	{
		if (answer.Length == 0)
		{
			return (Shown: 0, Total: 0);
		}
		AsWrap(answer, cardWidth - 40f);
		int count = _asLines.Count;
		int val = (expanded ? Math.Min(AnswerExpandedLines, maxLines) : Math.Min(collapsedLines, maxLines));
		return (Shown: Math.Max(1, Math.Min(count, val)), Total: count);
	}

	/// <summary>Card height for <paramref name="lines"/> lines, plus the «More» row when the text overflows.</summary>
	public static float AssistantCardHeight(int lines, bool moreRow = false)
	{
		return BandHeight + 2f + (float)lines * AnswerLineHeight + 12f + (moreRow ? 18f : 0f);
	}

	/// <summary>The wheel over an expanded card: scrolls by lines and pauses the voice's auto-scroll for 5 s.</summary>
	public void AssistantScroll(int delta)
	{
		_asScrollTarget -= (float)delta / 120f * 2f;
		_asManualScrollAt = AssistantHub.Now;
	}

	private static float InOutCubic(float p)
	{
		if (!(p < 0.5f))
		{
			return 1f - MathF.Pow(2f - 2f * p, 3f) / 2f;
		}
		return 4f * p * p * p;
	}

	private static float OutBack(float p)
	{
		float num = p - 1f;
		return 1f + 2.70158f * num * num * num + 1.70158f * num * num;
	}

	private static float InOutSine(float p)
	{
		return (1f - MathF.Cos(MathF.PI * p)) / 2f;
	}

	private static float InCubic(float p)
	{
		return p * p * p;
	}

	/// <summary>The breathing curve of the Mac sleep light: e^sin, normalised to 0…1.</summary>
	private static float Breath(double t, double period)
	{
		float num = MathF.Exp(MathF.Sin((float)(Math.PI * 2.0 * (t % period) / period)));
		return (num - 0.36787945f) / 2.3504024f;
	}

	private float AsEase(float current, float target, float rate)
	{
		float num = 1f - MathF.Exp((0f - rate) * Math.Clamp(_frameDt, 0f, 0.1f));
		return current + (target - current) * num;
	}

	private float AsHist(int ago)
	{
		return _asHist[(_asHistHead - ago) & 0x3F];
	}

	private SKColor AsMokuColor(AssistantView view)
	{
		SKColor accent = Accent;
		SKColor result = ((accent.Red > 225 && accent.Green > 225 && accent.Blue > 225) ? AsLogoBlue : accent);
		return view.LookColor switch
		{
			"white" => AsPaper,
			"provider" => view.Remote ? new SKColor(view.Tint).WithAlpha(byte.MaxValue) : result,
			_ => result,
		};
	}

	private byte AsDimAlpha => (byte)(Theme.Glass ? 36 : 23);

	private AsBeat AsResolveBeat(AssistantView view, double now, out double since)
	{
		switch (view.Phase)
		{
		case AssistantPhase.Thinking:
			since = now - view.PhaseAt;
			return AsBeat.Thinking;
		case AssistantPhase.Answering:
		case AssistantPhase.FollowUp:
			if (view.Error && view.ErrorAt > 0.0 && now - view.ErrorAt < 1.6)
			{
				since = now - view.ErrorAt;
				return AsBeat.Error;
			}
			if (view.DoneAt > 0.0 && now - view.DoneAt < 1.0 && !view.Speaking)
			{
				since = now - view.DoneAt;
				return AsBeat.Done;
			}
			since = now - view.PhaseAt;
			if (view.Phase == AssistantPhase.FollowUp)
			{
				return (_asLp > 0.04f) ? AsBeat.Hearing : AsBeat.Waiting;
			}
			if (view.Speaking || view.Streaming)
			{
				return AsBeat.Speaking;
			}
			return AsBeat.Rest;
		default:
			since = now - view.PhaseAt;
			return (_asLp > 0.04f) ? AsBeat.Hearing : AsBeat.Waiting;
		}
	}

	private bool DrawAssistantIfActive(SKCanvas canvas, SKRect island, SKPath shape, IslandModel model, double seconds)
	{
		_asOutsideWanted = false;
		if (model.Activity != LiveActivity.Assistant || model.Locked || model.Mode != IslandMode.Compact)
		{
			_asView = AssistantView.Off;
			return false;
		}
		AssistantView view = AssistantHub.View;
		AddHit(IslandHit.Assistant, island);
		if (!view.Active)
		{
			_asView = view;
			return true;
		}
		// Thinking must stay alive under Reduce Motion too (alpha only), so frames keep coming.
		Animating = true;
		if (!_asView.Active)
		{
			// Fresh start: the satellite slides out from behind the cap (from x = −s), or fades in under Reduce Motion.
			_asSatX = -0.61f * Math.Min(BandHeight, island.Height);
			_asSatV = 0f;
			_asSatS = 0f;
			_asSatSV = 0f;
			_asSatYV = 0f;
			_asSatAlpha = 0f;
			_asStringA = 0f;
			Array.Clear(_asDots);
			Array.Clear(_asScope);
		}
		_asView = view;
		float alpha = model.CompactContentAlpha;
		double now = AssistantHub.Now;
		float num = Math.Clamp(_frameDt, 0f, 0.1f);
		float num2 = Math.Clamp(AssistantHub.Level(), 0f, 1f);
		float num3 = ((num2 > _asL) ? 30f : 8f);
		_asL += (num2 - _asL) * (1f - MathF.Exp((0f - num3) * num));
		float num4 = ((view.Speaking && view.Phase == AssistantPhase.Answering) ? 0.03f : 0.12f);
		_asLp = MathF.Pow(Math.Clamp((_asL - num4) / (1f - num4), 0f, 1f), 0.7f);
		_asHistAcc += num;
		while (_asHistAcc >= 1f / 60f)
		{
			_asHistAcc -= 1f / 60f;
			_asHistHead = (_asHistHead + 1) & 0x3F;
			_asHist[_asHistHead] = _asLp;
		}
		_asBeat = AsResolveBeat(view, now, out _asBeatSince);
		_asMoku = AsMokuColor(view);
		float num5 = Math.Min(BandHeight, island.Height);
		SKRect band = new SKRect(island.Left, island.Top, island.Right, island.Top + num5);
		// On the answer card the hover actions (or «Retry») take the band's right end; the looks that live
		// there (matrix, string, the satellite inside the band) give way to them, eased with the hover.
		bool flag = (view.Phase == AssistantPhase.Answering || view.Phase == AssistantPhase.FollowUp) && view.Answer.Length > 0;
		float num6 = 0f;
		if (flag)
		{
			bool flag2 = Over(LayoutPointer, island);
			_asHover = (ReduceMotion ? (flag2 ? 1f : 0f) : AsEase(_asHover, flag2 ? 1f : 0f, 20f));
			num6 = AsActionsWidth(view) * Math.Max(_asHover, view.CanRetry ? 1f : 0f);
		}
		else
		{
			_asHover = 0f;
		}
		SKRect band2 = new SKRect(band.Left, band.Top, band.Right - num6, band.Bottom);
		SKRect textArea;
		switch (view.Look)
		{
		case "matrix":
			textArea = DrawAsMatrix(canvas, band2, now, alpha);
			break;
		case "ring":
			textArea = DrawAsRing(canvas, band, now, alpha);
			break;
		case "horizon":
			DrawAsHorizon(canvas, island, model.CornerRadius, now, alpha);
			textArea = SKRect.Empty;
			break;
		case "string":
			DrawAsString(canvas, band2, now, alpha);
			textArea = SKRect.Empty;
			break;
		default:
			textArea = DrawAsSatellite(canvas, band, band2, now, alpha);
			break;
		}
		DrawAsText(canvas, island, band, textArea, view, now, alpha);
		return true;
	}

	// ── Спутник ──────────────────────────────────────────────────────────────────────────────────────

	/// <summary>
	/// The island plus one accent pixel is the Moku logo; the pixel splits off the right cap like the iPhone's
	/// Dynamic Island and acts out every state. Drawn after the island's clip (<see cref="DrawAssistantOutside"/>)
	/// when the stage has room beside the island, otherwise inside the band 10 dip from the right.
	/// </summary>
	private SKRect DrawAsSatellite(SKCanvas canvas, SKRect band, SKRect inner, double now, float alpha)
	{
		float height = band.Height;
		float num = 0.61f * height;
		float num2 = 0.364f * num;
		bool flag = _asStageWidth - band.Right >= num2 + num + 4f && !Vertical;
		_asOutsideWanted = flag;
		_asSatBand = band;
		_asSatAlphaGlobal = alpha;
		if (!flag)
		{
			float s = 0.39f * height;
			float cx = inner.Right - 10f - s / 2f;
			DrawAsSatellitePixel(canvas, cx, band.MidY, s, now, alpha, inside: true);
			return new SKRect(band.Left + 16f, band.Top, cx - s / 2f - 10f, band.Bottom);
		}
		return new SKRect(band.Left + 16f, band.Top, band.Right - 16f, band.Bottom);
	}

	private SKRect _asSatBand;

	private float _asSatAlphaGlobal;

	/// <summary>The stage width seen by the last frame: the satellite goes outside only when it fits beside the island.</summary>
	private float _asStageWidth;

	/// <summary>Called by the frame after the island's clip is gone: the satellite pixel beside the right cap.</summary>
	private void DrawAssistantOutside(SKCanvas canvas, SKRect island, SKPath shape, float stageWidthDip)
	{
		_asStageWidth = stageWidthDip;
		if (!_asOutsideWanted)
		{
			return;
		}
		_asOutsideWanted = false;
		SKRect asSatBand = _asSatBand;
		// Beside the 36-dip pill the pixel is the logo's 22 dip, 8 dip out, centred on the band. Beside the open
		// answer card it shrinks to 12 dip, 6 dip out, centred on the first text line, so it reads as part of
		// the card rather than a separate button. Size, gap and height ride the same spring.
		AssistantView asView = _asView;
		bool flag = (asView.Phase == AssistantPhase.Answering || asView.Phase == AssistantPhase.FollowUp) && asView.Answer.Length > 0;
		float num = (flag ? 12f : (0.61f * asSatBand.Height));
		float num2 = (flag ? 6f : (0.364f * num));
		float num3 = ((_asBeat == AsBeat.Hearing && !flag) ? (num2 * (1f - 0.4f * _asLp)) : num2);
		float target = num3 + num / 2f;
		float target2 = (flag ? (asSatBand.Height + 13f - 4.5f) : (asSatBand.Height / 2f));
		if (_asSatS <= 0f)
		{
			_asSatS = num;
			_asSatY = target2;
		}
		if (ReduceMotion)
		{
			_asSatX = target;
			_asSatV = 0f;
			_asSatS = num;
			_asSatY = target2;
		}
		else
		{
			// Bouncy spring (stiffness 260, damping 15): the slide out from behind the cap, and the resize.
			float num4 = Math.Clamp(_frameDt, 0f, 0.05f);
			float num5 = 260f * (target - _asSatX) - 15f * _asSatV;
			_asSatV += num5 * num4;
			_asSatX += _asSatV * num4;
			float num6 = 260f * (num - _asSatS) - 15f * _asSatSV;
			_asSatSV += num6 * num4;
			_asSatS += _asSatSV * num4;
			float num7 = 260f * (target2 - _asSatY) - 15f * _asSatYV;
			_asSatYV += num7 * num4;
			_asSatY += _asSatYV * num4;
		}
		canvas.Save();
		canvas.ClipPath(shape, SKClipOperation.Difference, antialias: true);
		DrawAsSatellitePixel(canvas, asSatBand.Right + _asSatX, asSatBand.Top + _asSatY, Math.Max(2f, _asSatS), AssistantHub.Now, _asSatAlphaGlobal, inside: false);
		canvas.Restore();
	}

	private float _asSatS;

	private float _asSatSV;

	private float _asSatY;

	private float _asSatYV;

	private void DrawAsSatellitePixel(SKCanvas canvas, float cx, float cy, float s, double now, float alpha, bool inside)
	{
		AsBeat asBeat = _asBeat;
		double asBeatSince = _asBeatSince;
		SKColor sKColor = ((asBeat == AsBeat.Waiting || asBeat == AsBeat.Hearing) ? AsPaper : _asMoku);
		float num = 1f;
		float num2 = 1f;
		float num3 = 0f;
		float num4 = 0.2045f;
		float num5 = 0f;
		float num6 = 0f;
		float num7 = 0f;
		bool reduceMotion = ReduceMotion;
		switch (asBeat)
		{
		case AsBeat.Waiting:
			num2 = (reduceMotion ? 0.8f : (0.7f + 0.3f * Breath(now, 4.0)));
			break;
		case AsBeat.Hearing:
			if (reduceMotion)
			{
				num2 = 0.6f + 0.4f * _asLp;
			}
			else
			{
				num = 1f + 0.22f * _asLp;
			}
			num5 = 0.3f * _asLp;
			break;
		case AsBeat.Thinking:
			if (reduceMotion)
			{
				// Alpha between 1 and 0.45 on InOutSine over 1.6 s: still visibly thinking, nothing moves.
				num2 = 0.45f + 0.55f * InOutSine((float)Math.Abs(now % 1.6 / 0.8 - 1.0));
			}
			else
			{
				// A 300 ms flip, then a 500 ms rest; scale dips during each flip.
				double num8 = asBeatSince % 0.8;
				int num9 = (int)(asBeatSince / 0.8);
				float num10 = ((num8 < 0.3) ? InOutCubic((float)(num8 / 0.3)) : 1f);
				num3 = ((float)(num9 % 4) + num10) * 90f;
				num = 1f - 0.08f * ((num8 < 0.3) ? MathF.Sin(MathF.PI * (float)(num8 / 0.3)) : 0f);
			}
			break;
		case AsBeat.Speaking:
			if (reduceMotion)
			{
				num2 = 0.6f + 0.4f * _asLp;
			}
			else
			{
				num = 1f + 0.25f * _asLp;
			}
			num4 = 0.2045f + 0.15f * _asLp;
			num5 = 0.25f * _asLp;
			break;
		case AsBeat.Done:
			if (!reduceMotion && asBeatSince < 0.36)
			{
				float p = (float)(asBeatSince / 0.36);
				num7 = -3f * MathF.Sin(MathF.PI * Math.Clamp(OutBack(p), 0f, 1.2f) / 1.2f);
			}
			break;
		case AsBeat.Error:
		{
			float num11 = Math.Clamp((float)(asBeatSince / 0.12), 0f, 1f);
			sKColor = AsMix(_asMoku, AsErrorColor, num11);
			if (!reduceMotion && asBeatSince < 0.42)
			{
				float num12 = (float)(asBeatSince / 0.42);
				num6 = 5f * MathF.Sin(num12 * MathF.PI * 6f) * MathF.Pow(0.6f, num12 * 3f);
			}
			break;
		}
		}
		_asSatScale = AsEase(_asSatScale, num, 12f);
		float num13 = (reduceMotion ? 0f : Math.Min(Math.Abs(_asSatV) / 900f, 0.35f));
		if (inside)
		{
			num13 = 0f;
		}
		_asSatAlpha = (reduceMotion ? AsEase(_asSatAlpha, 1f, 1f / 0.15f * 3f) : 1f);
		float num14 = s * _asSatScale;
		float num15 = cx + num6;
		float num16 = cy + num7;
		if (num5 > 0.01f)
		{
			float num17 = 1.6f * num14;
			if (_asHalo == null || _asHaloColor != sKColor || MathF.Abs(_asHaloRadius - num17) > 0.5f)
			{
				_asHalo?.Dispose();
				_asHalo = SKShader.CreateRadialGradient(SKPoint.Empty, num17, new SKColor[2]
				{
					sKColor,
					sKColor.WithAlpha(0)
				}, null, SKShaderTileMode.Clamp);
				_asHaloColor = sKColor;
				_asHaloRadius = num17;
			}
			canvas.Save();
			canvas.Translate(num15, num16);
			_fill.Shader = _asHalo;
			_fill.Color = SKColors.White.WithAlpha((byte)(255f * alpha * num5));
			canvas.DrawCircle(0f, 0f, _asHaloRadius, _fill);
			_fill.Shader = null;
			canvas.Restore();
		}
		canvas.Save();
		canvas.Translate(num15, num16);
		if (num3 != 0f)
		{
			canvas.RotateDegrees(num3);
		}
		canvas.Scale(1f + num13, 1f - 0.5f * num13);
		_fill.Color = sKColor.WithAlpha((byte)(255f * alpha * num2 * _asSatAlpha));
		float num18 = num4 * num14;
		canvas.DrawRoundRect(SKRect.Create((0f - num14) / 2f, (0f - num14) / 2f, num14, num14), num18, num18, _fill);
		canvas.Restore();
	}

	// ── Матрица ──────────────────────────────────────────────────────────────────────────────────────

	private static readonly byte[] AsCheckGlyph = new byte[5] { 1, 2, 20, 8, 0 };

	private static readonly byte[] AsCrossGlyph = new byte[5] { 17, 10, 4, 10, 17 };

	/// <summary>
	/// A tiny LED panel (Nothing / TE): the unlit grid stays visible, motion steps at 15 fps and the light
	/// decays like phosphor. 13 × 5 dots, 14 dip from the right; the transcript sits to its left.
	/// </summary>
	private SKRect DrawAsMatrix(SKCanvas canvas, SKRect band, double now, float alpha)
	{
		float height = band.Height;
		float num = 0.075f * height;
		float num2 = 0.125f * height;
		float num3 = 12f * num2 + num;
		float num4 = 4f * num2 + num;
		float num5 = band.Right - 14f - num3;
		float num6 = band.MidY - num4 / 2f;
		int num7 = (int)Math.Floor(now * 15.0);
		bool reduceMotion = ReduceMotion;
		float num8 = Math.Clamp(_frameDt, 0f, 0.1f);
		float num9 = MathF.Exp((0f - num8) / 0.08f);
		for (int i = 0; i < 65; i++)
		{
			_asDots[i] *= num9;
		}
		AsBeat asBeat = _asBeat;
		SKColor sKColor = ((asBeat == AsBeat.Waiting || asBeat == AsBeat.Hearing) ? AsPaper : ((asBeat == AsBeat.Error) ? AsErrorColor : _asMoku));
		bool flag = num7 != _asMatrixFrame;
		if (flag)
		{
			_asMatrixFrame = num7;
		}
		switch (asBeat)
		{
		case AsBeat.Waiting:
		{
			uint caretBlinkTime = CaretBlink();
			if (now * 1000.0 % (double)(caretBlinkTime * 2) < (double)caretBlinkTime)
			{
				AsLight(6, 2, 1f);
			}
			break;
		}
		case AsBeat.Hearing:
			if (reduceMotion)
			{
				for (int l = 0; l < 13; l++)
				{
					AsLight(l, 2, _asLp);
				}
			}
			else
			{
				if (flag)
				{
					Array.Copy(_asScope, 1, _asScope, 0, 12);
					_asScope[12] = _asLp;
				}
				for (int m = 0; m < 13; m++)
				{
					int num11 = (int)MathF.Round(2.5f * _asScope[m]);
					AsLight(m, 2, (_asScope[m] > 0.02f) ? 1f : 0.35f);
					for (int n = 1; n <= Math.Min(2, num11); n++)
					{
						AsLight(m, 2 - n, 1f);
						AsLight(m, 2 + n, 1f);
					}
				}
			}
			break;
		case AsBeat.Thinking:
			if (reduceMotion)
			{
				float level = 0.2f + 0.25f * InOutSine((float)Math.Abs(now % 2.4 / 1.2 - 1.0));
				for (int num12 = 0; num12 < 65; num12++)
				{
					_asDots[num12] = Math.Max(_asDots[num12], level);
				}
			}
			else if (flag)
			{
				// Diagonal sweep: head −3 → 15, then rest 7 frames (26-frame loop, 1.73 s).
				int num13 = num7 % 26 - 3;
				if (num13 <= 15)
				{
					for (int num14 = 0; num14 < 13; num14++)
					{
						for (int num15 = 0; num15 < 5; num15++)
						{
							int num16 = num14 - (num15 - 2);
							if (num16 == num13)
							{
								AsLight(num14, num15, 1f);
							}
							else if (num16 == num13 - 1)
							{
								AsLight(num14, num15, 0.65f);
							}
						}
					}
				}
			}
			break;
		case AsBeat.Speaking:
			if (reduceMotion)
			{
				for (int num17 = 0; num17 < 13; num17++)
				{
					AsLight(num17, 2, _asLp);
				}
			}
			else
			{
				for (int num18 = 0; num18 < 13; num18++)
				{
					float num19 = 0.75f + 0.25f * AsHash(num18, num7 / 3);
					int num20 = (int)MathF.Round(2.5f * _asLp * MathF.Pow(Math.Max(0f, 1f - (float)Math.Abs(num18 - 6) / 7f), 0.8f) * num19);
					AsLight(num18, 2, 0.65f);
					for (int num21 = 1; num21 <= Math.Min(2, num20); num21++)
					{
						AsLight(num18, 2 - num21, 1f);
						AsLight(num18, 2 + num21, 1f);
					}
				}
			}
			break;
		case AsBeat.Done:
			if (_asBeatSince < 0.6)
			{
				AsGlyph(AsCheckGlyph, 4);
			}
			break;
		case AsBeat.Error:
		{
			double asBeatSince = _asBeatSince;
			bool flag2 = asBeatSince < 0.6 && asBeatSince % 0.3 < 0.18;
			if (flag2 || (asBeatSince >= 0.6 && asBeatSince < 1.2))
			{
				AsGlyph(AsCrossGlyph, 4);
			}
			break;
		}
		case AsBeat.Rest:
			AsLight(6, 2, 0.65f);
			break;
		}
		float num22 = 0.25f * num;
		// The unlit grid is one cached path at the origin (rebuilt only when the dot size changes).
		if (MathF.Abs(_asGridDot - num) > 0.01f)
		{
			_asGridDot = num;
			_asGridPath.Rewind();
			for (int num23 = 0; num23 < 5; num23++)
			{
				for (int num24 = 0; num24 < 13; num24++)
				{
					_asGridPath.AddRoundRect(SKRect.Create((float)num24 * num2, (float)num23 * num2, num, num), num22, num22);
				}
			}
		}
		canvas.Save();
		canvas.Translate(num5, num6);
		_fill.Color = AsPaper.WithAlpha((byte)((float)(int)AsDimAlpha * alpha));
		canvas.DrawPath(_asGridPath, _fill);
		if (asBeat == AsBeat.Thinking && reduceMotion)
		{
			// Every dot breathes at one level: one fill of the cached grid instead of 65 dots.
			_fill.Color = sKColor.WithAlpha((byte)(255f * alpha * Math.Min(1f, _asDots[0])));
			canvas.DrawPath(_asGridPath, _fill);
			canvas.Restore();
			return new SKRect(band.Left + 16f, band.Top, num5 - 10f, band.Bottom);
		}
		canvas.Restore();
		for (int num25 = 0; num25 < 5; num25++)
		{
			for (int num26 = 0; num26 < 13; num26++)
			{
				float num27 = _asDots[num25 * 13 + num26];
				if (num27 > 0.02f)
				{
					_fill.Color = sKColor.WithAlpha((byte)(255f * alpha * Math.Min(1f, num27)));
					canvas.DrawRoundRect(SKRect.Create(num5 + (float)num26 * num2, num6 + (float)num25 * num2, num, num), num22, num22, _fill);
				}
			}
		}
		return new SKRect(band.Left + 16f, band.Top, num5 - 10f, band.Bottom);
	}

	private void AsLight(int c, int r, float level)
	{
		if (c >= 0 && c < 13 && r >= 0 && r < 5)
		{
			int num = r * 13 + c;
			_asDots[num] = Math.Max(_asDots[num], level);
		}
	}

	private void AsGlyph(byte[] rows, int firstColumn)
	{
		for (int i = 0; i < 5; i++)
		{
			for (int j = 0; j < 5; j++)
			{
				if ((rows[i] & (16 >> j)) != 0)
				{
					AsLight(firstColumn + j, i, 1f);
				}
			}
		}
	}

	private static float AsHash(int c, int n)
	{
		float num = MathF.Sin((float)c * 12.9898f + (float)n * 78.233f) * 43758.547f;
		return num - MathF.Floor(num);
	}

	private static uint _caretBlink;

	private static uint CaretBlink()
	{
		if (_caretBlink == 0)
		{
			uint num = 0u;
			try
			{
				num = NativeCaret.GetCaretBlinkTime();
			}
			catch (Exception)
			{
			}
			_caretBlink = ((num == 0 || num > 5000) ? 530u : num);
		}
		return _caretBlink;
	}

	private static class NativeCaret
	{
		[System.Runtime.InteropServices.DllImport("user32.dll")]
		public static extern uint GetCaretBlinkTime();
	}

	// ── Кольцо ───────────────────────────────────────────────────────────────────────────────────────

	private static readonly float[] AsRingTrail = new float[8] { 1f, 0.78f, 0.6f, 0.46f, 0.36f, 0.3f, 0.27f, 0.25f };

	/// <summary>
	/// Apple's activity indicator rebuilt from eight logo pixels, the calmest look: centred at band.Left + H/2
	/// (where the provider dot was), the transcript to its right.
	/// </summary>
	private SKRect DrawAsRing(SKCanvas canvas, SKRect band, double now, float alpha)
	{
		float height = band.Height;
		float num = 0.083f * height;
		float num2 = 0.19f * height;
		float num3 = band.Left + 0.5f * height;
		float midY = band.MidY;
		AsBeat asBeat = _asBeat;
		bool reduceMotion = ReduceMotion;
		int num4 = -1;
		float num5 = 1f;
		float num6 = 0f;
		SKColor sKColor = AsPaper;
		switch (asBeat)
		{
		case AsBeat.Done:
		case AsBeat.Error:
		{
			// Collapse into one pixel (220 ms), hold, then fade (done) or blink twice (error). The blinks are
			// 0.36 s apart, under 3 a second (WCAG 2.3.1), and Reduce Motion keeps the pixel steady.
			float num7 = Math.Clamp((float)(_asBeatSince / 0.22), 0f, 1f);
			float num8 = 1f - InCubic(num7);
			SKColor sKColor2 = ((asBeat == AsBeat.Error) ? AsErrorColor : _asMoku);
			float num9 = 1f;
			if (asBeat == AsBeat.Done && _asBeatSince > 0.72)
			{
				num9 = Math.Clamp(1f - (float)((_asBeatSince - 0.72) / 0.2), 0f, 1f);
			}
			if (asBeat == AsBeat.Error && !reduceMotion && _asBeatSince > 0.22 && _asBeatSince < 0.94 && (_asBeatSince - 0.22) % 0.36 > 0.22)
			{
				num9 = 0.2f;
			}
			if (num8 > 0.01f)
			{
				for (int i = 0; i < 8; i++)
				{
					AsRingPixel(canvas, num3, midY, num2 * num8, i, num, AsPaper.WithAlpha((byte)(255f * alpha * 0.5f * num8)));
				}
			}
			float num10 = 6f * (0.5f + 0.5f * num7);
			_fill.Color = sKColor2.WithAlpha((byte)(255f * alpha * num9));
			canvas.DrawRoundRect(SKRect.Create(num3 - num10 / 2f, midY - num10 / 2f, num10, num10), num10 * 0.2045f, num10 * 0.2045f, _fill);
			return new SKRect(band.Left + height + 2f, band.Top, band.Right - 16f, band.Bottom);
		}
		case AsBeat.Waiting:
			num6 = (reduceMotion ? 0f : (0.5f * (Breath(now, 4.0) - 0.5f)));
			num5 = 0.35f;
			break;
		case AsBeat.Thinking:
			num4 = (int)(now / (reduceMotion ? 0.2 : 0.12)) % 8;
			sKColor = _asMoku;
			break;
		case AsBeat.Speaking:
		case AsBeat.Rest:
			num4 = 0;
			sKColor = _asMoku;
			break;
		}
		for (int j = 0; j < 8; j++)
		{
			float num11 = num2 + num6;
			float num12 = num5;
			SKColor sKColor3 = AsPaper;
			switch (asBeat)
			{
			case AsBeat.Hearing:
				num11 = (reduceMotion ? num2 : (num2 * (1f + 0.45f * AsHist(2 * j))));
				num12 = 0.45f + 0.55f * _asLp;
				break;
			case AsBeat.Thinking:
			{
				int num13 = (num4 - j + 8) % 8;
				num12 = AsRingTrail[num13];
				if (num13 == 0)
				{
					sKColor3 = sKColor;
				}
				break;
			}
			case AsBeat.Speaking:
				num11 = (reduceMotion ? num2 : (num2 * (1f + 0.35f * _asLp)));
				num12 = (reduceMotion ? (0.45f + 0.55f * _asLp) : 0.9f);
				if (j == 0)
				{
					sKColor3 = sKColor;
					num12 = 1f;
				}
				break;
			case AsBeat.Rest:
				num12 = ((j == 0) ? 1f : 0.35f);
				if (j == 0)
				{
					sKColor3 = sKColor;
				}
				break;
			}
			AsRingPixel(canvas, num3, midY, num11, j, num, sKColor3.WithAlpha((byte)(255f * alpha * Math.Clamp(num12, 0f, 1f))));
		}
		return new SKRect(band.Left + height + 2f, band.Top, band.Right - 16f, band.Bottom);
	}

	private void AsRingPixel(SKCanvas canvas, float cx, float cy, float radius, int index, float size, SKColor color)
	{
		float num = (float)index * 45f;
		canvas.Save();
		canvas.Translate(cx, cy);
		canvas.RotateDegrees(num);
		_fill.Color = color;
		canvas.DrawRoundRect(SKRect.Create((0f - size) / 2f, 0f - radius - size / 2f, size, size), size * 0.25f, size * 0.25f, _fill);
		canvas.Restore();
	}

	// ── Горизонт ─────────────────────────────────────────────────────────────────────────────────────

	/// <summary>
	/// One line of light along the island's inner lower lip, like light under a door: a sharp head and a soft
	/// tail, one colour. In the answer card it rides the card's bottom lip. The transcript stays below the band.
	/// </summary>
	private void DrawAsHorizon(SKCanvas canvas, SKRect island, float radius, double now, float alpha)
	{
		float num = Math.Min(radius, island.Height / 2f);
		float num2 = island.Left + num;
		float num3 = island.Right - num;
		float num4 = num3 - num2;
		float y = island.Bottom - 3f;
		float midX = island.MidX;
		AsBeat asBeat = _asBeat;
		bool reduceMotion = ReduceMotion;
		SKColor color = ((asBeat == AsBeat.Waiting || asBeat == AsBeat.Hearing) ? AsPaper : ((asBeat == AsBeat.Error) ? AsErrorColor : _asMoku));
		switch (asBeat)
		{
		case AsBeat.Waiting:
			if (_asView.Phase == AssistantPhase.FollowUp && _asView.FollowUntil > now)
			{
				// The follow-up countdown is the line itself (it shares the bottom lip with the card's bar).
				float num17 = Math.Clamp((float)((_asView.FollowUntil - now) / 5.0), 0f, 1f);
				float num18 = Math.Max(24f, num4 * num17);
				AsHorizonSegment(canvas, midX - num18 / 2f, midX + num18 / 2f, y, color, alpha * 0.55f, 0.3f);
				break;
			}
			AsHorizonSegment(canvas, midX - 12f, midX + 12f, y, color, alpha * (reduceMotion ? 0.6f : (0.35f + 0.45f * Breath(now, 4.0))), 1f);
			break;
		case AsBeat.Hearing:
		{
			float num7 = (reduceMotion ? (0.6f * num4) : (24f + (num4 - 24f) * _asLp));
			AsHorizonSegment(canvas, midX - num7 / 2f, midX + num7 / 2f, y, color, alpha * (0.55f + 0.45f * _asLp), _asLp);
			break;
		}
		case AsBeat.Thinking:
			if (reduceMotion)
			{
				AsHorizonSegment(canvas, num2, num3, y, color, alpha * (0.25f + 0.35f * InOutSine((float)Math.Abs(now % 1.6 / 0.8 - 1.0))), 0.5f);
				break;
			}
			// Two mirrored segments travel out from the centre (InOutSine, 1.6 s), fading over the last 15 %.
			for (int i = 0; i < 2; i++)
			{
				float num5 = (float)((now + (double)i * 0.8) % 1.6 / 1.6);
				float num6 = InOutSine(num5);
				float num8 = 0.22f * num4;
				float num9 = ((num5 > 0.85f) ? (1f - (num5 - 0.85f) / 0.15f) : Math.Min(1f, num5 / 0.08f));
				float num10 = midX + num6 * (num4 / 2f);
				AsHorizonComet(canvas, num10, num10 - num8, y, color, alpha * num9);
				float num11 = midX - num6 * (num4 / 2f);
				AsHorizonComet(canvas, num11, num11 + num8, y, color, alpha * num9);
			}
			break;
		case AsBeat.Speaking:
		{
			float num12 = (reduceMotion ? 0.6f : (0.3f + 0.7f * _asLp)) * num4;
			AsHorizonSegment(canvas, midX - num12 / 2f, midX + num12 / 2f, y, color, alpha * (reduceMotion ? (0.55f + 0.45f * _asLp) : 1f), _asLp);
			break;
		}
		case AsBeat.Rest:
			AsHorizonSegment(canvas, midX - 0.15f * num4, midX + 0.15f * num4, y, color, alpha * 0.45f, 0f);
			break;
		case AsBeat.Done:
		case AsBeat.Error:
		{
			float num13 = 1f;
			double asBeatSince = _asBeatSince;
			if (asBeat == AsBeat.Error && asBeatSince < 0.32)
			{
				num13 = 1f - 0.8f * (float)(asBeatSince % 0.16 / 0.16);
			}
			double num14 = ((asBeat == AsBeat.Error) ? 0.32 : 0.0);
			float num15 = Math.Clamp((float)((asBeatSince - num14) / 0.26), 0f, 1f);
			float num16 = (1f - InCubic(num15)) * 0.5f * num4;
			if (num16 > 1f)
			{
				AsHorizonSegment(canvas, midX - num16, midX + num16, y, color, alpha * num13, 0.5f);
			}
			break;
		}
		}
	}

	private void AsHorizonSegment(SKCanvas canvas, float x0, float x1, float y, SKColor color, float alpha, float bloom)
	{
		if (x1 - x0 < 1f || alpha < 0.01f)
		{
			return;
		}
		AsHorizonStroke(canvas, x0, x1, y, color, alpha * 0.07f * bloom, 10f);
		AsHorizonStroke(canvas, x0, x1, y, color, alpha * 0.18f * Math.Max(0.4f, bloom), 5f);
		AsHorizonStroke(canvas, x0, x1, y, color, alpha, 1.25f);
	}

	/// <summary>A head with a linear tail: the head end is sharp, the tail fades over its whole length.</summary>
	private void AsHorizonComet(SKCanvas canvas, float head, float tail, float y, SKColor color, float alpha)
	{
		if (alpha < 0.01f)
		{
			return;
		}
		float num = Math.Abs(head - tail);
		float num2 = Math.Sign(head - tail);
		EnsureRamp(color);
		canvas.Save();
		canvas.Translate(tail, y);
		canvas.Scale(num2 * num / 20f, 1f);
		_stroke.Shader = _asRamp;
		_stroke.StrokeCap = SKStrokeCap.Butt;
		_stroke.StrokeWidth = 5f;
		_stroke.Color = SKColors.White.WithAlpha((byte)(255f * alpha * 0.18f));
		canvas.DrawLine(0f, 0f, 20f, 0f, _stroke);
		_stroke.StrokeWidth = 1.25f;
		_stroke.Color = SKColors.White.WithAlpha((byte)(255f * alpha));
		canvas.DrawLine(0f, 0f, 20f, 0f, _stroke);
		_stroke.Shader = null;
		canvas.Restore();
		_fill.Color = color.WithAlpha((byte)(255f * alpha));
		canvas.DrawCircle(head, y, 1f, _fill);
	}

	/// <summary>One stroke with both ends faded over a fixed 20 dip (one cached ramp, translated and mirrored).</summary>
	private void AsHorizonStroke(SKCanvas canvas, float x0, float x1, float y, SKColor color, float alpha, float width)
	{
		if (alpha < 0.004f)
		{
			return;
		}
		EnsureRamp(color);
		float num = Math.Min(20f, (x1 - x0) / 2f);
		float num2 = num / 20f;
		_stroke.StrokeWidth = width;
		_stroke.StrokeCap = SKStrokeCap.Butt;
		_stroke.Color = SKColors.White.WithAlpha((byte)(255f * Math.Min(1f, alpha)));
		_stroke.Shader = _asRamp;
		canvas.Save();
		canvas.Translate(x0, y);
		canvas.Scale(num2, 1f);
		canvas.DrawLine(0f, 0f, 20f, 0f, _stroke);
		canvas.Restore();
		canvas.Save();
		canvas.Translate(x1, y);
		canvas.Scale(0f - num2, 1f);
		canvas.DrawLine(0f, 0f, 20f, 0f, _stroke);
		canvas.Restore();
		_stroke.Shader = null;
		if (x1 - x0 > 2f * num)
		{
			_stroke.Color = color.WithAlpha((byte)(255f * Math.Min(1f, alpha)));
			canvas.DrawLine(x0 + num, y, x1 - num, y, _stroke);
		}
		_stroke.StrokeCap = SKStrokeCap.Round;
	}

	private void EnsureRamp(SKColor color)
	{
		if (_asRamp == null || _asRampColor != color)
		{
			_asRamp?.Dispose();
			_asRamp = SKShader.CreateLinearGradient(new SKPoint(0f, 0f), new SKPoint(20f, 0f), new SKColor[2]
			{
				color.WithAlpha(0),
				color.WithAlpha(byte.MaxValue)
			}, null, SKShaderTileMode.Clamp);
			_asRampColor = color;
		}
	}

	// ── Струна ───────────────────────────────────────────────────────────────────────────────────────

	/// <summary>
	/// A taut string pinned between the centres of the end caps that vibrates with the voice: the classic Siri
	/// wave reduced to one line. The envelope keeps the pins still; two thin ghosts follow the main stroke.
	/// </summary>
	private void DrawAsString(SKCanvas canvas, SKRect band, double now, float alpha)
	{
		float height = band.Height;
		float num = band.Left + 0.5f * height;
		float num2 = band.Right - 0.5f * height;
		float midY = band.MidY;
		AsBeat asBeat = _asBeat;
		bool reduceMotion = ReduceMotion;
		float num3 = 0.32f * height;
		float target;
		float num4;
		float num5;
		float num6;
		switch (asBeat)
		{
		case AsBeat.Hearing:
			target = 0.6f + 0.3f * height * _asLp;
			num4 = 2.2f;
			num5 = 0.9f;
			num6 = 0f;
			break;
		case AsBeat.Speaking:
			target = 0.6f + 0.26f * height * _asLp;
			num4 = 1.6f;
			num5 = 1.2f;
			num6 = 0.4f + 0.6f * _asLp;
			break;
		case AsBeat.Thinking:
			target = 0f;
			num4 = 0f;
			num5 = 1f;
			num6 = 0.6f;
			break;
		case AsBeat.Done:
		case AsBeat.Rest:
			target = 0f;
			num4 = 1.5f;
			num5 = 2f;
			num6 = 0.3f;
			break;
		case AsBeat.Error:
			target = 0f;
			num4 = 1.5f;
			num5 = 2f;
			num6 = 0f;
			break;
		default:
			target = 0.6f;
			num4 = 1.5f;
			num5 = 2f;
			num6 = 0f;
			break;
		}
		_asStringA = AsEase(_asStringA, Math.Min(target, num3), 12f);
		float num7 = (float)(reduceMotion ? 0.0 : (now / (double)num5));
		float num8 = ((asBeat == AsBeat.Done || asBeat == AsBeat.Rest) ? 0.4f : 0.95f);
		if (asBeat == AsBeat.Thinking && reduceMotion)
		{
			num8 = 0.4f + 0.5f * InOutSine((float)Math.Abs(now % 1.6 / 0.8 - 1.0));
		}
		SKColor sKColor = ((asBeat == AsBeat.Error) ? AsErrorColor : AsPaper);
		// Ghosts first, then the main stroke and its tint.
		if (asBeat != AsBeat.Thinking && asBeat != AsBeat.Error)
		{
			AsStringPath(num, num2, midY, (0f - 0.6f) * _asStringA, num4 * 1.3f, num7, reduceMotion);
			AsStroke(canvas, _asStringPath, sKColor, alpha * 0.25f, 0.75f);
			AsStringPath(num, num2, midY, 0.35f * _asStringA, num4 * 0.8f, num7, reduceMotion);
			AsStroke(canvas, _asStringPath, sKColor, alpha * 0.12f, 0.75f);
		}
		if (asBeat == AsBeat.Thinking && !reduceMotion)
		{
			AsStringHum(num, num2, midY, now);
		}
		else if (asBeat == AsBeat.Error)
		{
			AsStringDent(num, num2, midY, 6f * MathF.Exp((float)((0.0 - _asBeatSince) / 0.15)));
		}
		else
		{
			AsStringPath(num, num2, midY, _asStringA, num4, num7, reduceMotion);
		}
		AsStroke(canvas, _asStringPath, sKColor, alpha * num8, 1.5f);
		if (num6 > 0.01f)
		{
			if (_asStringTint == null || _asStringTintColor != _asMoku)
			{
				_asStringTint?.Dispose();
				_asStringTint = SKShader.CreateLinearGradient(new SKPoint(-180f, 0f), new SKPoint(180f, 0f), new SKColor[3] { AsPaper, _asMoku, AsPaper }, null, SKShaderTileMode.Clamp);
				_asStringTintColor = _asMoku;
			}
			canvas.Save();
			canvas.Translate(band.MidX, 0f);
			_asStringPath.Offset(0f - band.MidX, 0f);
			_stroke.Shader = _asStringTint;
			AsStroke(canvas, _asStringPath, SKColors.White, alpha * num6, 1.5f);
			_stroke.Shader = null;
			canvas.Restore();
		}
	}

	private static float AsEnvelope(float u)
	{
		float num = 4f * u - 2f;
		float num2 = 4f / (4f + num * num * num * num);
		return num2 * num2 * num2 * num2;
	}

	private void AsStringPath(float x0, float x1, float y, float amplitude, float frequency, float phase, bool reduceMotion)
	{
		_asStringPath.Rewind();
		for (int i = 0; i < 64; i++)
		{
			float num = (float)i / 63f;
			float num2 = (reduceMotion ? (amplitude * AsEnvelope(num) * MathF.Sin(MathF.PI * num)) : (amplitude * AsEnvelope(num) * MathF.Sin(MathF.PI * 2f * (frequency * num - phase))));
			float x2 = x0 + (x1 - x0) * num;
			if (i == 0)
			{
				_asStringPath.MoveTo(x2, y + num2);
			}
			else
			{
				_asStringPath.LineTo(x2, y + num2);
			}
		}
	}

	private void AsStringHum(float x0, float x1, float y, double now)
	{
		_asStringPath.Rewind();
		float num = MathF.Cos((float)(Math.PI * 2.0 * now / 1.2));
		float num2 = MathF.Cos((float)(Math.PI * 2.0 * now / 0.8));
		for (int i = 0; i < 64; i++)
		{
			float num3 = (float)i / 63f;
			float num4 = AsEnvelope(num3) * (2.2f * MathF.Sin(MathF.PI * 2f * num3) * num + 1.4f * MathF.Sin(MathF.PI * 3f * num3) * num2);
			float x2 = x0 + (x1 - x0) * num3;
			if (i == 0)
			{
				_asStringPath.MoveTo(x2, y + num4);
			}
			else
			{
				_asStringPath.LineTo(x2, y + num4);
			}
		}
	}

	private void AsStringDent(float x0, float x1, float y, float depth)
	{
		_asStringPath.Rewind();
		float num = (x0 + x1) / 2f;
		_asStringPath.MoveTo(x0, y);
		_asStringPath.LineTo(num - 6f, y);
		_asStringPath.LineTo(num, y + depth);
		_asStringPath.LineTo(num + 6f, y);
		_asStringPath.LineTo(x1, y);
	}

	private void AsStroke(SKCanvas canvas, SKPath path, SKColor color, float alpha, float width)
	{
		_stroke.StrokeWidth = width;
		_stroke.StrokeCap = SKStrokeCap.Round;
		_stroke.StrokeJoin = SKStrokeJoin.Round;
		_stroke.Color = color.WithAlpha((byte)(255f * Math.Clamp(alpha, 0f, 1f)));
		canvas.DrawPath(path, _stroke);
	}

	private static SKColor AsMix(SKColor a, SKColor b, float k)
	{
		return new SKColor((byte)((float)(int)a.Red + (float)(b.Red - a.Red) * k), (byte)((float)(int)a.Green + (float)(b.Green - a.Green) * k), (byte)((float)(int)a.Blue + (float)(b.Blue - a.Blue) * k));
	}

	// ── Text, the answer card and its actions ────────────────────────────────────────────────────────

	/// <summary>Greedy word wrap of the whole answer (no 600-char cap), with each line's start in the text.</summary>
	private void AsWrap(string text, float width)
	{
		if (text == _asWrapText && MathF.Abs(width - _asWrapWidth) < 0.5f)
		{
			return;
		}
		_asWrapText = text;
		_asWrapWidth = width;
		_asLines.Clear();
		_asLineStarts.Clear();
		int num = 0;
		while (num < text.Length)
		{
			int num2 = text.IndexOf('\n', num);
			int num3 = ((num2 < 0) ? text.Length : num2);
			int num4 = num;
			while (num4 < num3)
			{
				while (num4 < num3 && text[num4] == ' ')
				{
					num4++;
				}
				if (num4 >= num3)
				{
					break;
				}
				int num5 = num4;
				int num6 = num4;
				int num7 = num4;
				while (num7 < num3)
				{
					int num8 = text.IndexOf(' ', num7, num3 - num7);
					int num9 = ((num8 < 0) ? num3 : num8);
					if (_subtitleFont.MeasureText(text.AsSpan(num4, num9 - num4)) > width && num6 > num4)
					{
						break;
					}
					num6 = num9;
					num7 = num9 + 1;
					if (num8 < 0)
					{
						break;
					}
				}
				if (num6 == num4)
				{
					// One word wider than the card: cut it where it fits.
					int i;
					for (i = num4 + 1; i < num3 && _subtitleFont.MeasureText(text.AsSpan(num4, i - num4 + 1)) <= width; i++)
					{
					}
					num6 = i;
				}
				_asLines.Add(text.Substring(num5, num6 - num5).TrimEnd());
				_asLineStarts.Add(num5);
				num4 = num6;
			}
			num = num3 + 1;
		}
		if (_asLines.Count == 0)
		{
			_asLines.Add("");
			_asLineStarts.Add(0);
		}
	}

	private string AsEllipsize(string text, float width)
	{
		if (text == _asEllipsisSource && MathF.Abs(width - _asEllipsisWidth) < 0.5f)
		{
			return _asEllipsized;
		}
		_asEllipsisSource = text;
		_asEllipsisWidth = width;
		string text2 = text;
		if (_subtitleFont.MeasureText(text2) > width)
		{
			// Keep the end of what was heard (the newest words), cut at the front.
			int num = 0;
			int num2 = text2.Length - 1;
			while (num < num2)
			{
				int num3 = (num + num2) / 2;
				if (_subtitleFont.MeasureText("…" + text2.Substring(num3)) > width)
				{
					num = num3 + 1;
				}
				else
				{
					num2 = num3;
				}
			}
			text2 = "…" + text2.Substring(num).TrimStart();
		}
		_asEllipsized = text2;
		return text2;
	}

	private void DrawAsText(SKCanvas canvas, SKRect island, SKRect band, SKRect textArea, AssistantView view, double now, float alpha)
	{
		bool flag = (view.Phase == AssistantPhase.Answering || view.Phase == AssistantPhase.FollowUp) && view.Answer.Length > 0;
		string text = (flag ? view.Answer : ((view.Phase == AssistantPhase.Listening || view.Phase == AssistantPhase.Thinking) ? view.Transcript : ""));
		if (view.Phase == AssistantPhase.Thinking && now - view.PhaseAt > 8.0)
		{
			// Long thinking: say who is thinking and for how long, at an unchanged loop speed.
			int num = (int)(now - view.PhaseAt);
			if (num != _asThinkSecond)
			{
				_asThinkSecond = num;
				string text2 = LlmProviders.Find(view.Provider)?.Name ?? "";
				_asThinkLabel = ((text2.Length > 0) ? Loc.T("{0} · {1} s", text2, num) : Loc.T("Thinking · {0} s", num));
			}
			text = _asThinkLabel;
		}
		if (text != _asShownText)
		{
			if (text.Length == 0 || _asShownText.Length == 0 || !text.StartsWith(_asShownText.Substring(0, Math.Min(_asShownText.Length, 4)), StringComparison.Ordinal))
			{
				_asTextAlpha = 0f;
			}
			_asShownText = text;
		}
		if (flag)
		{
			DrawAsCard(canvas, island, band, view, now, alpha);
		}
		else if (text.Length != 0)
		{
			_asTextAlpha = (ReduceMotion ? 1f : AsEase(_asTextAlpha, 1f, 10f));
			float num2 = alpha * _asTextAlpha;
			_text.Color = ((view.Phase == AssistantPhase.Thinking) ? Secondary(190, num2) : AsPaper.WithAlpha((byte)(240f * num2)));
			if (!textArea.IsEmpty && textArea.Width > 24f)
			{
				string text3 = AsEllipsize(text, textArea.Width);
				Text(canvas, text3, textArea.Left, band.MidY + 4.5f, SKTextAlign.Left, _subtitleFont, _text);
			}
			else if (island.Height >= band.Height + 10f)
			{
				string text4 = AsEllipsize(text, island.Width - 36f);
				Text(canvas, text4, island.MidX, band.Bottom + 11f, SKTextAlign.Center, _subtitleFont, _text);
			}
		}
	}

	private string _asRevealText = "";

	private float _asReveal;

	private double _asRevealAt;

	/// <summary>
	/// How much of the answer is shown: it types in at a calm 40 characters a second (faster when far behind,
	/// so a long answer never lags its voice), instead of landing in one frame. A streamed answer keeps its
	/// place as it grows. Errors and Reduce Motion show the whole text at once.
	/// </summary>
	private float AsRevealed(AssistantView view, double now)
	{
		string answer = view.Answer;
		float dt = (float)Math.Clamp(now - _asRevealAt, 0.0, 0.1);
		_asRevealAt = now;
		if ((object)answer != _asRevealText)
		{
			if (_asRevealText.Length == 0 || !answer.StartsWith(_asRevealText, StringComparison.Ordinal))
			{
				_asReveal = 0f;
			}
			_asRevealText = answer;
		}
		if (ReduceMotion || view.Error)
		{
			_asReveal = answer.Length;
		}
		float behind = (float)answer.Length - _asReveal;
		if (behind > 0f)
		{
			_asReveal = Math.Min(answer.Length, _asReveal + (40f + Math.Max(0f, behind - 120f) * 1.5f) * dt);
		}
		return _asReveal;
	}

	private void DrawAsCard(SKCanvas canvas, SKRect island, SKRect band, AssistantView view, double now, float alpha)
	{
		_asTextAlpha = (ReduceMotion ? 1f : AsEase(_asTextAlpha, 1f, 10f));
		float num = alpha * _asTextAlpha;
		int revealed = (int)AsRevealed(view, now);
		AsWrap(view.Answer, island.Width - 40f);
		int count = _asLines.Count;
		float num2 = band.Bottom + 13f;
		float num3 = island.Bottom - 8f;
		int num4 = Math.Max(1, (int)((num3 - (num2 - 13f)) / AnswerLineHeight));
		bool flag2 = count > num4;
		bool flag3 = flag2 && !view.Expanded;
		if (flag3)
		{
			num4 = Math.Max(1, (int)((num3 - 18f - (num2 - 13f)) / AnswerLineHeight));
		}
		float num5 = Math.Max(0f, count - num4);
		if (view.Expanded && flag2)
		{
			if (view.SpokenAt >= 0 && now - _asManualScrollAt > 5.0)
			{
				// Keep the sentence being read in the top third.
				int num6 = 0;
				for (int i = 0; i < _asLineStarts.Count && _asLineStarts[i] <= view.SpokenAt; i++)
				{
					num6 = i;
				}
				_asScrollTarget = (float)num6 - (float)num4 / 3f;
			}
			_asScrollTarget = Math.Clamp(_asScrollTarget, 0f, num5);
			_asScroll = (ReduceMotion ? _asScrollTarget : AsEase(_asScroll, _asScrollTarget, 14f));
		}
		else
		{
			_asScroll = (_asScrollTarget = 0f);
		}
		SKColor sKColor = (view.Error ? AsErrorColor : AsPaper);
		canvas.Save();
		canvas.ClipRect(new SKRect(island.Left, band.Bottom, island.Right, flag3 ? (num3 - 14f) : (island.Bottom - 4f)));
		int num8 = (int)MathF.Floor(_asScroll);
		float num9 = (_asScroll - (float)num8) * AnswerLineHeight;
		// Collapsed: exactly the lines that fit (the last one faded). Scrolling: one more, clipped.
		int num21 = (flag3 ? (num8 + num4 - 1) : (num8 + num4));
		for (int j = num8; j < count && j <= num21; j++)
		{
			int lineStart = _asLineStarts[j];
			if (lineStart >= revealed && j > 0)
			{
				break;
			}
			float num10 = num2 + (float)(j - num8) * AnswerLineHeight - num9;
			float num11 = 1f;
			if (flag3 && j == num8 + num4 - 1)
			{
				num11 = 0.4f;
			}
			_text.Color = sKColor.WithAlpha((byte)(255f * num * num11));
			string line = _asLines[j];
			// The line still typing in: only its revealed part (a substring only while the text types).
			if (lineStart + line.Length > revealed)
			{
				line = line.Substring(0, Math.Clamp(revealed - lineStart, 0, line.Length));
			}
			Text(canvas, line, island.Left + 20f, num10, SKTextAlign.Left, _subtitleFont, _text);
		}
		canvas.Restore();
		AddHit(IslandHit.AssistantText, new SKRect(island.Left, band.Bottom, island.Right, island.Bottom));
		if (flag3)
		{
			string text = Loc.T("More");
			float num12 = Measure(_subtitleFont, text) + 18f;
			SKRect sKRect = SKRect.Create(island.Right - 16f - num12, num3 - 17f, num12, 18f);
			float num13 = HoverK(IslandHit.AssistantMore, Over(LayoutPointer, sKRect));
			_fill.Color = AsPaper.WithAlpha((byte)(255f * num * (0.1f + 0.08f * num13)));
			canvas.DrawRoundRect(sKRect, 9f, 9f, _fill);
			_text.Color = AsPaper.WithAlpha((byte)(230f * num));
			Text(canvas, text, sKRect.MidX, sKRect.MidY + 4f, SKTextAlign.Center, _subtitleFont, _text);
			// The pill is 18 dip; its target is 24 (WCAG 2.5.8), still inside the card.
			AddHit(IslandHit.AssistantMore, SKRect.Inflate(sKRect, 0f, 3f));
		}
		else if (view.Expanded && flag2)
		{
			// A thin scroll position mark on the right edge.
			float num14 = num3 - (band.Bottom + 4f);
			float num15 = Math.Max(14f, num14 * (float)num4 / (float)count);
			float num16 = band.Bottom + 4f + (num14 - num15) * ((num5 > 0f) ? (_asScroll / num5) : 0f);
			_fill.Color = AsPaper.WithAlpha((byte)(60f * num));
			canvas.DrawRoundRect(SKRect.Create(island.Right - 6f, num16, 2.5f, num15), 1.25f, 1.25f, _fill);
		}
		if (view.Phase == AssistantPhase.FollowUp && view.FollowUntil > now && view.Look != "horizon")
		{
			// The follow-up countdown along the card's bottom edge, in the user's colour (Moku is listening).
			float num17 = Math.Clamp((float)((view.FollowUntil - now) / 5.0), 0f, 1f);
			float num18 = (island.Width - 48f) * num17;
			_fill.Color = AsPaper.WithAlpha((byte)(80f * alpha));
			canvas.DrawRoundRect(SKRect.Create(island.MidX - num18 / 2f, island.Bottom - 4f, num18, 2f), 1f, 1f, _fill);
		}
		DrawAsActions(canvas, band, view, alpha * Math.Max(_asHover, view.CanRetry ? 1f : 0f));
	}

	/// <summary>How much of the band's right end the actions take (the looks there give way).</summary>
	private float AsActionsWidth(AssistantView view)
	{
		if (view.CanRetry)
		{
			return 12f + 24f + 4f + Measure(_subtitleFont, Loc.T("Retry")) + 20f + 10f;
		}
		return 92f;
	}

	/// <summary>Hover actions in the band: Copy, Read again and Close (an AI error gets Retry instead of the first two).</summary>
	private void DrawAsActions(SKCanvas canvas, SKRect band, AssistantView view, float alpha)
	{
		if (alpha < 0.02f)
		{
			return;
		}
		float num = band.Right - 12f;
		float midY = band.MidY;
		float num2 = 24f;
		num -= num2;
		AsActionButton(canvas, SKRect.Create(num, midY - num2 / 2f, num2, num2), IslandHit.AssistantClose, alpha);
		if (view.CanRetry)
		{
			string text = Loc.T("Retry");
			float num3 = Measure(_subtitleFont, text) + 20f;
			num -= num3 + 4f;
			SKRect sKRect = SKRect.Create(num, midY - 11f, num3, 22f);
			float num4 = HoverK(IslandHit.AssistantRetry, Over(LayoutPointer, sKRect));
			_fill.Color = AsPaper.WithAlpha((byte)(255f * alpha * (0.12f + 0.1f * num4)));
			canvas.DrawRoundRect(sKRect, 11f, 11f, _fill);
			_text.Color = AsPaper.WithAlpha((byte)(240f * alpha));
			Text(canvas, text, sKRect.MidX, midY + 4.5f, SKTextAlign.Center, _subtitleFont, _text);
			AddHit(IslandHit.AssistantRetry, SKRect.Inflate(sKRect, 0f, 1f));
			return;
		}
		num -= num2 + 4f;
		AsActionButton(canvas, SKRect.Create(num, midY - num2 / 2f, num2, num2), IslandHit.AssistantRepeat, alpha);
		num -= num2 + 4f;
		AsActionButton(canvas, SKRect.Create(num, midY - num2 / 2f, num2, num2), IslandHit.AssistantCopy, alpha);
	}

	private void AsActionButton(SKCanvas canvas, SKRect rect, IslandHit hit, float alpha)
	{
		float num = HoverK(hit, Over(LayoutPointer, rect));
		if (num > 0.01f)
		{
			_fill.Color = AsPaper.WithAlpha((byte)(255f * alpha * 0.12f * num));
			canvas.DrawRoundRect(rect, 7f, 7f, _fill);
		}
		SKColor color = AsPaper.WithAlpha((byte)(255f * alpha * (0.7f + 0.3f * num)));
		switch (hit)
		{
		case IslandHit.AssistantClose:
			AsGlyphClose(canvas, rect, color);
			break;
		case IslandHit.AssistantRepeat:
			AsGlyphRepeat(canvas, rect, color);
			break;
		default:
			AsGlyphCopy(canvas, rect, color);
			break;
		}
		AddHit(hit, rect);
	}

	private void AsGlyphClose(SKCanvas canvas, SKRect r, SKColor color)
	{
		_stroke.StrokeWidth = 1.5f;
		_stroke.StrokeCap = SKStrokeCap.Round;
		_stroke.Color = color;
		float num = 4.5f;
		canvas.DrawLine(r.MidX - num, r.MidY - num, r.MidX + num, r.MidY + num, _stroke);
		canvas.DrawLine(r.MidX + num, r.MidY - num, r.MidX - num, r.MidY + num, _stroke);
	}

	private void AsGlyphCopy(SKCanvas canvas, SKRect r, SKColor color)
	{
		_stroke.StrokeWidth = 1.4f;
		_stroke.Color = color;
		canvas.DrawRoundRect(SKRect.Create(r.MidX - 3f, r.MidY - 5.5f, 8.5f, 9.5f), 2f, 2f, _stroke);
		canvas.DrawRoundRect(SKRect.Create(r.MidX - 6f, r.MidY - 3f, 8.5f, 9.5f), 2f, 2f, _stroke);
	}

	private void AsGlyphRepeat(SKCanvas canvas, SKRect r, SKColor color)
	{
		_stroke.StrokeWidth = 1.5f;
		_stroke.StrokeCap = SKStrokeCap.Round;
		_stroke.Color = color;
		SKRect oval = SKRect.Create(r.MidX - 5.5f, r.MidY - 5.5f, 11f, 11f);
		canvas.DrawArc(oval, -60f, 300f, useCenter: false, _stroke);
		float num = r.MidX + 5.5f * MathF.Cos(-MathF.PI / 3f);
		float num2 = r.MidY + 5.5f * MathF.Sin(-MathF.PI / 3f);
		canvas.DrawLine(num, num2, num - 3.5f, num2 - 0.5f, _stroke);
		canvas.DrawLine(num, num2, num + 0.5f, num2 + 3.5f, _stroke);
	}
}
