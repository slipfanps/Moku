using System;
using System.Buffers;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using Moku.Core.Accessibility;
using Moku.Core.Activities;
using Moku.Core.Agents;
using Moku.Core.Deck;
using Moku.Core.Diagnostics;
using Moku.Core.Input;
using Moku.Core.Integrations;
using Moku.Core.Media;
using Moku.Core.Motion;
using Moku.Core.Rules;
using Moku.Core.Text;
using Moku.Core.Widgets;
using Moku.Localization;
using Moku.Rendering;
using Moku.Services;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace Moku.Scene;

public sealed partial class IslandRenderer : IDisposable
{
	private sealed class ClipDisplay(string text)
	{
		public string Text { get; } = text;

		public string? LinkPath { get; set; }
	}

	private readonly record struct AmbienceField(float Left, float Top, float Width, float Span, float Bottom, float Time)
	{
		public float Travel(float seed, float speed)
		{
			return (seed * Span + Time * speed) % Span;
		}

		public float Across(float seed, float drift)
		{
			return Left + ((seed * Width + drift) % (Width + 20f) + Width + 20f) % (Width + 20f) - 10f;
		}

		public bool Hidden(float y)
		{
			if (!(y > Bottom + 10f))
			{
				return y < Top - 14f;
			}
			return true;
		}
	}

	private struct Spark
	{
		public float X;

		public float Y;

		public float Vx;

		public float Vy;

		public float Life;
	}

	private readonly record struct BarFrame(SKCanvas Canvas, float Left, float Width, float Cy, float Progress, float Head, SKColor Color, float Seconds, float Hover, float HoverX, float Alpha)
	{
		public float Right => Left + Width;
	}

	private readonly record struct OpenNotice(IReadOnlyList<string> Title, IReadOnlyList<string> Body, float Height);

	private sealed record PetSprites(string[] StepA, string[] StepB, string[] Sit, string[] Blink, string[] Sleep);

	private readonly record struct TextShape(SKTextBlob? Blob, float Width);

	[CompilerGenerated]
	private sealed class _003CCaptureActionRects_003Ed__106 : IEnumerable<SKRect>, IEnumerable, IEnumerator<SKRect>, IEnumerator, IDisposable
	{
		private int _003C_003E1__state;

		private SKRect _003C_003E2__current;

		private int _003C_003El__initialThreadId;

		private bool large;

		public bool _003C_003E3__large;

		private SKRect card;

		public SKRect _003C_003E3__card;

		private SKSize _003Csize_003E5__2;

		private float _003Cgap_003E5__3;

		private float _003Cx_003E5__4;

		private int _003Ci_003E5__5;

		SKRect IEnumerator<SKRect>.Current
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
		public _003CCaptureActionRects_003Ed__106(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
			_003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
		}

		[DebuggerHidden]
		void IDisposable.Dispose()
		{
			_003C_003E1__state = -2;
		}

		private bool MoveNext()
		{
			switch (_003C_003E1__state)
			{
			default:
				return false;
			case 0:
				_003C_003E1__state = -1;
				_003Csize_003E5__2 = (large ? new SKSize(58f, 44f) : new SKSize(MathF.Min(24f, (card.Width - 8f) / 3f), MathF.Min(24f, card.Height - 6f)));
				_003Cgap_003E5__3 = (large ? 6f : 3f);
				_003Cx_003E5__4 = card.MidX - (_003Csize_003E5__2.Width * 3f + _003Cgap_003E5__3 * 2f) / 2f;
				_003Ci_003E5__5 = 0;
				break;
			case 1:
				_003C_003E1__state = -1;
				_003Ci_003E5__5++;
				break;
			}
			if (_003Ci_003E5__5 < 3)
			{
				_003C_003E2__current = SKRect.Create(_003Cx_003E5__4 + (float)_003Ci_003E5__5 * (_003Csize_003E5__2.Width + _003Cgap_003E5__3), card.MidY - _003Csize_003E5__2.Height / 2f, _003Csize_003E5__2.Width, _003Csize_003E5__2.Height);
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
		IEnumerator<SKRect> IEnumerable<SKRect>.GetEnumerator()
		{
			_003CCaptureActionRects_003Ed__106 _003CCaptureActionRects_003Ed__;
			if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
			{
				_003C_003E1__state = 0;
				_003CCaptureActionRects_003Ed__ = this;
			}
			else
			{
				_003CCaptureActionRects_003Ed__ = new _003CCaptureActionRects_003Ed__106(0);
			}
			_003CCaptureActionRects_003Ed__.card = _003C_003E3__card;
			_003CCaptureActionRects_003Ed__.large = _003C_003E3__large;
			return _003CCaptureActionRects_003Ed__;
		}

		[DebuggerHidden]
		IEnumerator IEnumerable.GetEnumerator()
		{
			return ((IEnumerable<SKRect>)this).GetEnumerator();
		}
	}

	[CompilerGenerated]
	private sealed class _003CLetters_003Ed__383 : IEnumerable<string>, IEnumerable, IEnumerator<string>, IEnumerator, IDisposable
	{
		private int _003C_003E1__state;

		private string _003C_003E2__current;

		private int _003C_003El__initialThreadId;

		private string text;

		public string _003C_003E3__text;

		private TextElementEnumerator _003Cletters_003E5__2;

		string IEnumerator<string>.Current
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
		public _003CLetters_003Ed__383(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
			_003C_003El__initialThreadId = Environment.CurrentManagedThreadId;
		}

		[DebuggerHidden]
		void IDisposable.Dispose()
		{
			_003Cletters_003E5__2 = null;
			_003C_003E1__state = -2;
		}

		private bool MoveNext()
		{
			switch (_003C_003E1__state)
			{
			default:
				return false;
			case 0:
				_003C_003E1__state = -1;
				_003Cletters_003E5__2 = StringInfo.GetTextElementEnumerator(text);
				break;
			case 1:
				_003C_003E1__state = -1;
				break;
			}
			if (_003Cletters_003E5__2.MoveNext())
			{
				_003C_003E2__current = _003Cletters_003E5__2.GetTextElement();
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
		IEnumerator<string> IEnumerable<string>.GetEnumerator()
		{
			_003CLetters_003Ed__383 _003CLetters_003Ed__;
			if (_003C_003E1__state == -2 && _003C_003El__initialThreadId == Environment.CurrentManagedThreadId)
			{
				_003C_003E1__state = 0;
				_003CLetters_003Ed__ = this;
			}
			else
			{
				_003CLetters_003Ed__ = new _003CLetters_003Ed__383(0);
			}
			_003CLetters_003Ed__.text = _003C_003E3__text;
			return _003CLetters_003Ed__;
		}

		[DebuggerHidden]
		IEnumerator IEnumerable.GetEnumerator()
		{
			return ((IEnumerable<string>)this).GetEnumerator();
		}
	}

	private static readonly SKColor CallGreen = new SKColor(52, 199, 89);

	private static readonly SKColor MutedRed = new SKColor(byte.MaxValue, 69, 58);

	private static readonly SKColor PrivacyAmber = new SKColor(byte.MaxValue, 159, 10);

	private SKImage? _cameraImage;

	private long _cameraVersion = -1L;

	private const float PrivacyChipInset = 22f;

	private static readonly SKColor AgentAmber = new SKColor(byte.MaxValue, 179, 64);

	private static readonly SKColor WorkingCyan = new SKColor(100, 210, byte.MaxValue);

	private static readonly SKColor ClaudeClay = new SKColor(217, 119, 87);

	private static readonly SKColor CodexGreen = new SKColor(16, 163, 127);

	private static readonly SKColor HermesViolet = new SKColor(191, 90, 242);

	private static readonly SKColor AntigravityBlue = new SKColor(66, 133, 244);

	private static readonly SKColor[] CustomTints = new SKColor[6]
	{
		new SKColor(90, 200, 250),
		new SKColor(byte.MaxValue, 159, 10),
		new SKColor(48, 209, 88),
		new SKColor(byte.MaxValue, 55, 95),
		new SKColor(byte.MaxValue, 214, 10),
		new SKColor(100, 210, byte.MaxValue)
	};

	private const double WaitingPulseSeconds = 10.0;

	private readonly Dictionary<(float Width, float Height, float Radius), (SKPath Path, SKPathMeasure Measure)> _rings = new Dictionary<(float, float, float), (SKPath, SKPathMeasure)>();

	private readonly SKPathBuilder _ringSegment = new SKPathBuilder();

	private readonly Dictionary<(string Text, SKFont Font, int Width, int MaxLines), string[]> _wrappedLines = new Dictionary<(string, SKFont, int, int), string[]>();

	private float _micShown;

	private float _speakerShown;

	private const float DeviceRowHeight = 22f;

	private const float CaptureHeader = 24f;

	private const float CaptureFooter = 38f;

	private const float CarouselCardWidth = 212f;

	private const int GridColumns = 4;

	private const float GridGap = 6f;

	private static readonly (LucideIcon Icon, string Label, IslandHit Hit)[] CaptureActions = new(LucideIcon, string, IslandHit)[3]
	{
		(LucideIcon.Copy, "Copy", IslandHit.CaptureCopy),
		(LucideIcon.Folder, "Folder", IslandHit.CaptureFolder),
		(LucideIcon.ExternalLink, "Open", IslandHit.CaptureOpen)
	};

	private const float ChipHeight = 22f;

	private const float ChipGap = 4f;

	private const float ChipWordPadding = 18f;

	private static readonly SKColor FilesTint = new SKColor(byte.MaxValue, 159, 10);

	private static readonly SKColor ImageTint = new SKColor(48, 209, 88);

	private static readonly SKColor SnippetTint = new SKColor(99, 230, 190);

	private readonly List<int> _clipShown = new List<int>();

	private readonly int[] _clipCounts = new int[ClipFilters.Order.Count];

	private readonly Dictionary<string, ShelfItem> _clipFiles = new Dictionary<string, ShelfItem>();

	private ClipFilter _clipFilterShown;

	private readonly ConditionalWeakTable<ClipboardEntry, ClipDisplay> _clipDisplay = new ConditionalWeakTable<ClipboardEntry, ClipDisplay>();

	private readonly ConditionalWeakTable<Snippet, string> _snippetText = new ConditionalWeakTable<Snippet, string>();

	private ClipboardEntry[] _clipCountedFor = Array.Empty<ClipboardEntry>();

	private const float ClipRowHeight = 36f;

	private const float ClipRowGap = 6f;

	private const float ClipColumnGap = 8f;

	private const float ClipBadge = 24f;

	private const float SliderThumb = 7f;

	private static readonly SKColor NightAmber = new SKColor(byte.MaxValue, 159, 10);

	private static readonly SKColor FocusViolet = new SKColor(191, 90, 242);

	private static readonly SKColor SwitchBlue = new SKColor(10, 132, byte.MaxValue);

	private static readonly HashSet<IslandHit> TallSliders = new HashSet<IslandHit>
	{
		IslandHit.BrightnessSlider,
		IslandHit.VolumeSlider
	};

	private float _powerThumb = -1f;

	public static readonly SKColor Paper = new SKColor(239, 237, 232);

	public static readonly SKColor Ink = new SKColor(12, 12, 14);

	private static readonly SKColor TextPrimary = Paper;

	private static readonly SKColor TextSecondary = Paper.WithAlpha(153);

	private static readonly SKColor TrackColor = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 51);

	private static readonly SKColor StripBlack = new SKColor(11, 11, 12);

	private static readonly SKSamplingOptions ArtSampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);

	private readonly IslandMetrics _m;

	private readonly SKPaint _fill = new SKPaint
	{
		IsAntialias = true
	};

	private readonly SKPaint _highlight;

	private readonly SKPaint _text = new SKPaint
	{
		IsAntialias = true
	};

	private readonly SKPaint _stroke = new SKPaint
	{
		IsAntialias = true,
		Style = SKPaintStyle.Stroke,
		StrokeCap = SKStrokeCap.Round,
		StrokeJoin = SKStrokeJoin.Round
	};

	private readonly SKPaint _imagePaint = new SKPaint();

	private readonly SKPaint _blurPaint = new SKPaint
	{
		IsAntialias = true
	};

	private readonly Dictionary<int, SKMaskFilter> _blurs = new Dictionary<int, SKMaskFilter>();

	private readonly List<(Hit Hit, SKRect Rect)> _hits = new List<(Hit, SKRect)>();

	private double _frameSeconds;

	private float _zoom = 1f;

	private SKPoint _zoomAnchor;

	private bool _clearSurface;

	private float _roundness = 1f;

	private readonly HashSet<(string Part, Type Error)> _drawFailures = new HashSet<(string, Type)>();

	private SKPath? _shapePath;

	private SKPath? _outlinePath;

	private (SKRect Rect, float Radius, float Flare, IslandSide Side) _shapeFor;

	private (SKRect Rect, float Radius, float Flare, IslandSide Side) _outlineFor;

	private readonly SKPaint _sheen = new SKPaint
	{
		IsAntialias = true
	};

	private SKShader? _sheenShader;

	private (SKRect Rect, IslandSide Side) _sheenFor;

	private readonly SKPaint _dstInPaint = new SKPaint
	{
		BlendMode = SKBlendMode.DstIn
	};

	private SKPathEffect? _dash3_3;

	private SKPathEffect? _dash4_4;

	private SKPathEffect? _dash5_4;

	private SKPathEffect? _dash6_5;

	private static readonly float[] Dash3_3Intervals = new float[2] { 3f, 3f };

	private static readonly float[] Dash4_4Intervals = new float[2] { 4f, 4f };

	private static readonly float[] Dash5_4Intervals = new float[2] { 5f, 4f };

	private static readonly float[] Dash6_5Intervals = new float[2] { 6f, 5f };

	private static readonly float[] BokehStops = new float[3] { 0f, 0.65f, 1f };

	private static readonly float[] CometStops = new float[3] { 0f, 0.75f, 1f };

	private static readonly float[] TickerFadeStops = new float[4] { 0f, 0.08f, 0.92f, 1f };

	private static readonly (float Degrees, float Offset, int Alpha)[] ClipEmptyCards = new (float, float, int)[3]
	{
		(-9f, -18f, 38),
		(9f, 18f, 38),
		(0f, 0f, 72)
	};

	private readonly SKColor[] _colors2 = new SKColor[2];

	private readonly SKColor[] _colors3 = new SKColor[3];

	private readonly SKColor[] _colors4 = new SKColor[4];

	private readonly SKColor[] _colors5 = new SKColor[5];

	private readonly float[] _stops4 = new float[4];

	private readonly float[] _stops5 = new float[5];

	private readonly Dictionary<(SKColor Tint, byte Alpha), SKShader> _workingFootShaders = new Dictionary<(SKColor, byte), SKShader>();

	private readonly Dictionary<(SKColor BaseColor, byte Alpha), SKShader> _bokehShaders = new Dictionary<(SKColor, byte), SKShader>();

	private SKShader? _cometShader;

	private (float Left, float Head, SKColor Color, float Alpha) _cometFor;

	private SKShader? _marqueeShader;

	private (float Left, float Width, byte FadeAlpha) _marqueeFor;

	private SKShader? _tickerShader;

	private (float Left, float Right) _tickerFor;

	private SKShader? _sparkShader;

	private (float Top, float Bottom, SKColor Color, float Alpha) _sparkFor;

	private SKPathEffect Dash3_3 => _dash3_3 ?? (_dash3_3 = SKPathEffect.CreateDash(Dash3_3Intervals, 0f));

	private SKPathEffect Dash4_4 => _dash4_4 ?? (_dash4_4 = SKPathEffect.CreateDash(Dash4_4Intervals, 0f));

	private SKPathEffect Dash5_4 => _dash5_4 ?? (_dash5_4 = SKPathEffect.CreateDash(Dash5_4Intervals, 0f));

	private SKPathEffect Dash6_5 => _dash6_5 ?? (_dash6_5 = SKPathEffect.CreateDash(Dash6_5Intervals, 0f));

	private const float VisualizerWidth = 24f;

	private readonly CardPanel[] _tabPanels = new CardPanel[IslandModel.PanelOrder.Length];

	private readonly CardPanel[] _tabsShown = new CardPanel[IslandModel.PanelOrder.Length];

	private float _tabsLeft;

	// Folded, the tab row shows this many tabs (always including the open one) and a "more" button.
	public const int FoldedTabs = 4;

	private static readonly SKPath Heart = MakeHeart();

	private const float SparkleSeconds = 1.8f;

	private double _sparkleAt = double.NegativeInfinity;

	private bool _sparkling;

	private const float DayClockCap = 43f;

	private const float DayClockDayBottom = 44f;

	private const float DayClockLineSize = 18.666666f;

	private const float DayClockDayTracking = 19f;

	private const float DayClockDateTop = 75f;

	private const float DayClockTimeTop = 120f;

	private const float DayClockPad = 10f;

	private SKFont? _dayClockLine;

	private SKFont? _dayClockTileLine;

	private float _dayClockFontsFor = -1f;

	private SKSurface? _dayClockSurface;

	private (float Size, float Width) _dayClockWidth;

	private static readonly byte[] ScreenTimeShades = new byte[3] { 230, 153, 92 };

	private const float DeckCodeSize = 164f;

	private const float DeckCodeQuiet = 8f;

	private const float DeckPillWithIcon = 38f;

	private const float DeckRowHeight = 26f;

	private const int DeckRowsShown = 3;

	private readonly Dictionary<(IslandHit Kind, int Index), float> _hoverK = new Dictionary<(IslandHit, int), float>();

	private readonly Dictionary<(IslandHit Kind, int Index), float> _pressK = new Dictionary<(IslandHit, int), float>();

	private double _lastFrameSeconds = double.NaN;

	private float _frameDt;

	private CardPanel _feelPanel;

	private static readonly SKColor BluetoothBlue = new SKColor(10, 132, byte.MaxValue);

	private static readonly SKColor ChargeGreen = new SKColor(48, 209, 88);

	private static readonly SKColor WarnAmber = new SKColor(byte.MaxValue, 159, 10);

	private static readonly SKColor DangerRed = new SKColor(byte.MaxValue, 69, 58);

	private static readonly SKColor BatteryYellow = new SKColor(byte.MaxValue, 214, 10);

	private static readonly Lazy<SKImage?> Logo = new Lazy<SKImage>(LoadLogo);

	private NotificationItem? _noticeDrawn;

	private int _noticeDrawnIndex;

	private float _noticeSlide;

	private const float NoticeSlideDistance = 18f;

	private const int StackDotsMax = 5;

	private readonly ConditionalWeakTable<SKImage, StrongBox<SKColor>> _iconTints = new ConditionalWeakTable<SKImage, StrongBox<SKColor>>();

	private const int TodoRows = 2;

	private bool _offscreen;

	private const int BatteryRows = 3;

	private static readonly SKSamplingOptions TileSampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None);

	private readonly SKImage?[] _photoFitted = new SKImage[2];

	private readonly (SKImage? Source, int Width, int Height)[] _photoFittedFor = new(SKImage, int, int)[2];

	private readonly Dictionary<(int Width, int Height, SKPixelGeometry Stripes), SKSurface> _tileSurfaces = new Dictionary<(int, int, SKPixelGeometry), SKSurface>();

	private const float MetaLeft = 112f;

	private const float MetaTop = 44f;

	private const float ControlsRight = 18f;

	private const float ControlsTop = 46f;

	private const float ControlSmall = 36f;

	private const float ControlBig = 48f;

	private const float ControlGap = 4f;

	private const float CornerButton = 24f;

	private const float CornerButtonTop = 7f;

	private const float CornerButtonRight = 14f;

	private const float FlipDepth = 260f;

	private const double FlipOut = 0.18;

	private const double FlipIn = 0.26;

	private const double SwapOut = 0.2;

	private const double SwapIn = 0.32;

	private int _skipDirection = 1;

	private double _skipAt = double.NegativeInfinity;

	private readonly Dictionary<IslandHit, double> _kicks = new Dictionary<IslandHit, double>();

	private float _morph;

	private float _playK = 1f;

	private float _bgK = 1f;

	private double _marqueeClock;

	private double _ambientClock;

	private string _trackApp = "";

	private string _trackTitle = "";

	private string _trackArtist = "";

	private bool _hasTrack;

	private string _oldTitle = "";

	private string _oldArtist = "";

	private double _swapAt = double.NegativeInfinity;

	private int _swapDirection = 1;

	private SKImage? _lookArt;

	private MusicLook? _look;

	private Task<MusicLook>? _lookBuilding;

	private SKColor _tintText = Paper.WithAlpha(153);

	private SKColor _tintStrong = SKColors.White;

	private bool _tintSet;

	private string _measuredTitle = "";

	private float _measuredWidth;

	private readonly SKPaint _shade = new SKPaint();

	private SKShader? _shadeAcross;

	private SKShader? _shadeUp;

	private SKRect _shadesFor;

	private readonly Lazy<SKPath> SkipBackPath = new Lazy<SKPath>(() => SKPath.ParseSvgPathData("M11 12 20 5.5v13zM2.5 12 11 5.5v13z"));

	private readonly Lazy<SKPath> SkipNextPath = new Lazy<SKPath>(() => SKPath.ParseSvgPathData("M13 12 4 5.5v13zM21.5 12 13 5.5v13z"));

	private static readonly SKPoint[][] PauseShape = new SKPoint[2][]
	{
		new SKPoint[4]
		{
			new SKPoint(6f, 4.5f),
			new SKPoint(10.5f, 4.5f),
			new SKPoint(10.5f, 19.5f),
			new SKPoint(6f, 19.5f)
		},
		new SKPoint[4]
		{
			new SKPoint(13.5f, 4.5f),
			new SKPoint(18f, 4.5f),
			new SKPoint(18f, 19.5f),
			new SKPoint(13.5f, 19.5f)
		}
	};

	private static readonly SKPoint[][] PlayShape = new SKPoint[2][]
	{
		new SKPoint[4]
		{
			new SKPoint(6.5f, 3.8f),
			new SKPoint(13f, 7.9f),
			new SKPoint(13f, 16.1f),
			new SKPoint(6.5f, 20.2f)
		},
		new SKPoint[4]
		{
			new SKPoint(13f, 7.9f),
			new SKPoint(20f, 12f),
			new SKPoint(20f, 12f),
			new SKPoint(13f, 16.1f)
		}
	};

	private static readonly (float X, float Y)[] Dots = new(float, float)[4]
	{
		(13.5f, 6.5f),
		(17.5f, 10.5f),
		(8.5f, 7.5f),
		(6.5f, 12.5f)
	};

	private const float BarInset = 22f;

	private const float BarCentre = 126f;

	private const float TimesBaseline = 153f;

	private readonly List<Spark> _sparks = new List<Spark>();

	private float _sparkDue;

	private string _shapeKey = "";

	private float[] _shape = Array.Empty<float>();

	private const float NoticeRow = 44f;

	private const float NoticeGap = 7f;

	private const int NoticeTitleLines = 2;

	private const int NoticeBodyLines = 6;

	private const float NoticeTitleStep = 16f;

	private const float NoticeLineStep = 15f;

	private const float NoticeFooter = 20f;

	private const float NoticeThumbMin = 18f;

	private const float NoticeTextLeft = 46f;

	private const float NoticeTextRight = 10f;

	private double _noticesShownAt = double.NegativeInfinity;

	private DateTimeOffset _noticesSeen = DateTimeOffset.MinValue;

	private DateTimeOffset _noticesSeenBefore = DateTimeOffset.MinValue;

	private float _noticeOffset = float.NaN;

	private readonly Dictionary<NoticeEntry, float> _noticeHeights = new Dictionary<NoticeEntry, float>(ReferenceEqualityComparer.Instance);

	private readonly List<NoticeEntry> _noticeCards = new List<NoticeEntry>();

	private readonly List<float> _noticePeeks = new List<float>();

	private readonly HashSet<NoticeEntry> _noticeCut = new HashSet<NoticeEntry>(ReferenceEqualityComparer.Instance);

	private float _noticeWidth;

	private SKRect _noticeTrack;

	private static readonly SKColor[] AppColours = new SKColor[8]
	{
		new SKColor(10, 132, byte.MaxValue),
		new SKColor(48, 209, 88),
		new SKColor(byte.MaxValue, 159, 10),
		new SKColor(191, 90, 242),
		new SKColor(byte.MaxValue, 55, 95),
		new SKColor(100, 210, byte.MaxValue),
		new SKColor(byte.MaxValue, 214, 10),
		new SKColor(94, 92, 230)
	};

	private const float PanelInset = 16f;

	private const float PanelTop = 28f;

	private const float FooterHeight = 22f;

	private static readonly SKColor TileColor = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 20);

	private static readonly SKColor ChipColor = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 31);

	private const string StripDash = "–";

	private readonly StripTemperatureRoom StripTemperatures = new StripTemperatureRoom();

	private StatsSnapshot _stripLastReading = StatsSnapshot.Empty;

	private static readonly DateTimeOffset ClockMorning = new DateTimeOffset(2000, 1, 1, 11, 58, 0, TimeSpan.Zero);

	private static readonly DateTimeOffset ClockEvening = new DateTimeOffset(2000, 1, 1, 23, 58, 0, TimeSpan.Zero);

	private static readonly SKImageFilter StripShadow = SKImageFilter.CreateDropShadow(0f, 0f, 3f, 3f, SKColors.Black.WithAlpha(176), SKImageFilter.CreateDropShadow(0f, 0.5f, 0.9f, 0.9f, SKColors.Black.WithAlpha(byte.MaxValue)));

	private const float PetPixel = 2f;

	private const int PetColumns = 14;

	private const int PetRows = 10;

	private static readonly PetSprites Cat = new PetSprites(new string[10] { ".........#...#", ".........##.##", ".........#####", "#........#.#.#", "#........#####", ".#..##########", "..############", "..###########.", "..#.#.....#.#.", "..#.#.....#.#." }, new string[10] { ".........#...#", ".........##.##", ".........#####", "#........#.#.#", "#........#####", ".#..##########", "..############", "..###########.", "...#.#...#.#..", "...#.#...#.#.." }, new string[10] { "........#...#.", "........##.##.", "........#####.", "........#.#.#.", "........#####.", ".......######.", "......#######.", ".....########.", ".#..#########.", ".############." }, new string[10] { "........#...#.", "........##.##.", "........#####.", "........#####.", "........#####.", ".......######.", "......#######.", ".....########.", ".#..#########.", ".############." }, new string[10] { "..............", "..............", "..............", "..............", "..............", "..........#..#", ".....#########", "...########..#", "..############", "##############" });

	private static readonly PetSprites Dog = new PetSprites(new string[10] { ".........###..", "#.......#####.", "#......##.####", ".#.....#.#####", ".#.....######.", "..##########..", "..##########..", "..##########..", "..#.#....#.#..", "..#.#....#.#.." }, new string[10] { "#........###..", "#.......#####.", ".#.....##.####", ".#.....#.#####", ".#.....######.", "..##########..", "..##########..", "..##########..", "...#.#..#.#...", "...#.#..#.#..." }, new string[10] { "........###...", ".......#####..", "......##.####.", "......#.#####.", ".......#####..", ".......#####..", ".#....######..", "..#..#######..", "...#########..", "..##########.." }, new string[10] { "........###...", ".......#####..", "......#######.", "......#.#####.", ".......#####..", ".......#####..", ".#....######..", "..#..#######..", "...#########..", "..##########.." }, new string[10] { "..............", "..............", "..............", "..............", "..............", "..........###.", "...####..##.##", "..############", ".#############", "##############" });

	private static readonly PetSprites Bunny = new PetSprites(new string[10] { "........#.#...", "........#.#...", "........#.#...", ".......####...", ".......#.###..", "...#######....", "..#########...", ".##########...", "..#########...", "...##...##...." }, new string[10] { ".........#.#..", ".........#.#..", "........####..", "........#.###.", "....######....", "..#########...", ".##########...", "...######.....", "..##.....#....", ".#............" }, new string[10] { "........#.#...", "........#.#...", "........#.#...", ".......####...", ".......#.###..", "......#####...", ".....######...", "....#######...", "...########...", "..#########..." }, new string[10] { "........#.#...", "........#.#...", "........#.#...", ".......####...", ".......#####..", "......#####...", ".....######...", "....#######...", "...########...", "..#########..." }, new string[10] { "..............", "..............", "..............", "..............", "..............", "..#####.......", "....########..", "...#########..", "..##########..", ".###########.." });

	private static readonly int[] HopHeights = new int[4] { 0, 1, 2, 1 };

	public static readonly IReadOnlyList<int> ReminderPresets = new global::_003C_003Ez__ReadOnlyArray<int>(new int[3] { 15, 60, -1 });

	private const float DialRadius = 21f;

	private const float ShelfTileWidth = 64f;

	private const float ShelfTileGap = 12f;

	private const float ClipCardWidth = 112f;

	private const float ClipCardGap = 10f;

	private const float StripHeaderHeight = 22f;

	private readonly Dictionary<(long Ticks, int Length), ClipKind> _clipKinds = new Dictionary<(long, int), ClipKind>();

	private readonly Dictionary<(string Text, int Width, int Lines, SKFont Font), string[]> _wrapped = new Dictionary<(string, int, int, SKFont), string[]>();

	private readonly List<(SKRect Rect, int Index)> _shelfRemoves = new List<(SKRect, int)>();

	private float _shelfOffset = float.NaN;

	private float _clipOffset = float.NaN;

	private SKFont _titleFont;

	private SKFont _subtitleFont;

	private SKFont _clockFont;

	private SKFont _bigFont;

	private SKShaper? _shaper;

	private bool _shaped;

	private readonly Dictionary<(int Codepoint, string Family, int Weight), SKTypeface?> _fallbackFaces = new Dictionary<(int, string, int), SKTypeface>();

	private readonly Dictionary<(string Family, int Weight, float Size), SKFont> _fallbackFonts = new Dictionary<(string, int, float), SKFont>();

	private readonly Dictionary<SKTypeface, SKShaper> _fallbackShapers = new Dictionary<SKTypeface, SKShaper>();

	private readonly Dictionary<(string Text, SKTypeface Face), bool> _covered = new Dictionary<(string, SKTypeface), bool>();

	private SKFont _monoFont;

	private SKFont _bigMonoFont;

	private SKFont _valueMonoFont;

	// The "mono" fonts above are Inter with tabular figures (numbers that do not jump as they change);
	// a real monospace face is kept for code only.
	private SKFont _codeFont;

	// Notification pop-up: a 13-dip semibold title over 12-dip body lines.
	private SKFont _noticeTitleFont;

	private SKFont _noticeBodyFont;

	private readonly HashSet<SKFont> _tabular = new HashSet<SKFont>(ReferenceEqualityComparer.Instance);

	private readonly Dictionary<SKFont, float> _figureWidths = new Dictionary<SKFont, float>(ReferenceEqualityComparer.Instance);

	private const int MaxTextShapes = 768;

	private readonly Dictionary<(string Text, SKFont Font), TextShape> _textShapes = new Dictionary<(string, SKFont), TextShape>();

	private const int MaxEllipsizeChars = 240;

	private readonly Dictionary<(string Text, SKFont Font, int Width), string> _ellipsized = new Dictionary<(string, SKFont, int), string>();

	private static readonly SKColor Up = new SKColor(52, 199, 89);

	private static readonly SKColor Down = new SKColor(byte.MaxValue, 69, 58);

	private static readonly SKColor TileGood = new SKColor(76, 217, 100);

	private static readonly SKColor TileWarn = new SKColor(byte.MaxValue, 184, 46);

	private static readonly SKColor TileBad = new SKColor(byte.MaxValue, 90, 90);

	private readonly Dictionary<string, (string Before, string Now, double At)> _tileValues = new Dictionary<string, (string, string, double)>();

	private const float TileRollSeconds = 0.35f;

	private const float TrialInset = 18f;

	private const float TrialButtonHeight = 26f;

	private const float TrialButtonPadding = 14f;

	private const float TrialButtonGap = 8f;

	private static readonly SKColor YouTubeRed = new SKColor(byte.MaxValue, 0, 51);

	private static readonly SKColor SpotifyGreen = new SKColor(30, 215, 96);

	private const int LogoFillsTile = 48;

	private static readonly Lazy<SKPath> SpotifyLogo = new Lazy<SKPath>(() => ParseLogo("M12 0C5.4 0 0 5.4 0 12s5.4 12 12 12 12-5.4 12-12S18.66 0 12 0zm5.521 17.34c-.24.359-.66.48-1.021.24-2.82-1.74-6.36-2.101-10.561-1.141-.418.122-.779-.179-.899-.539-.12-.421.18-.78.54-.9 4.56-1.021 8.52-.6 11.64 1.32.42.18.479.659.301 1.02zm1.44-3.3c-.301.42-.841.6-1.262.3-3.239-1.98-8.159-2.58-11.939-1.38-.479.12-1.02-.12-1.14-.6-.12-.48.12-1.021.6-1.141C9.6 9.9 15 10.561 18.72 12.84c.361.181.54.78.241 1.2zm.12-3.36C15.24 8.4 8.82 8.16 5.16 9.301c-.6.179-1.2-.181-1.38-.721-.18-.601.18-1.2.72-1.381 4.26-1.26 11.28-1.02 15.721 1.621.539.3.719 1.02.419 1.56-.299.421-1.02.599-1.559.3z"));

	private static readonly Lazy<SKPath> YouTubeLogo = new Lazy<SKPath>(() => ParseLogo("M23.498 6.186a3.016 3.016 0 0 0-2.122-2.136C19.505 3.545 12 3.545 12 3.545s-7.505 0-9.377.505A3.017 3.017 0 0 0 .502 6.186C0 8.07 0 12 0 12s0 3.93.502 5.814a3.016 3.016 0 0 0 2.122 2.136c1.871.505 9.376.505 9.376.505s7.505 0 9.377-.505a3.015 3.015 0 0 0 2.122-2.136C24 15.930 24 12 24 12s0-3.930-.502-5.814zM9.545 15.568V8.432L15.818 12l-6.273 3.568z"));

	private static readonly Lazy<SKPath> YouTubeMusicLogo = new Lazy<SKPath>(() => ParseLogo("M12 0C5.376 0 0 5.376 0 12s5.376 12 12 12 12-5.376 12-12S18.624 0 12 0zm0 19.104c-3.924 0-7.104-3.18-7.104-7.104S8.076 4.896 12 4.896s7.104 3.18 7.104 7.104-3.18 7.104-7.104 7.104zm0-13.332c-3.432 0-6.228 2.796-6.228 6.228S8.568 18.228 12 18.228s6.228-2.796 6.228-6.228S15.432 5.772 12 5.772zM9.684 15.54V8.46L15.816 12l-6.132 3.54z"));

	private const float WidgetRadius = 16f;

	private static readonly SKColor EventBlue = new SKColor(10, 132, byte.MaxValue);

	private static readonly SKColor GpuViolet = new SKColor(191, 90, 242);

	private const int StatSamples = 40;

	private readonly float[][] _statHistory = new float[3][]
	{
		new float[40],
		new float[40],
		new float[40]
	};

	private int _statCount;

	private double _statSampledAt = double.NegativeInfinity;

	private int _focusDone = -1;

	private double _confettiAt = double.NegativeInfinity;

	private SKRect _confettiFrom;

	private const float ConfettiSeconds = 1.3f;

	private float _tickerScroll;

	private double _widgetsShownAt = double.NegativeInfinity;

	private double _widgetsLastDrawn = double.NegativeInfinity;

	private const double SkyMovesSeconds = 12.0;

	private const int CurrencyRows = 3;

	private const int SiteRows = 3;

	private const int NoteLines = 3;

	public bool ShareEnabled { get; set; }

	public int AgentRowCount { get; private set; }

	public int AgentRowsShown { get; private set; } = 3;

	public float CaptureGridMax { get; private set; }

	public float CaptureGridRow { get; private set; } = 60f;

	public bool ChatLive { get; set; }

	public int ClipboardCount { get; private set; }

	public bool ClipboardList { get; set; }

	public bool HighContrast { get; set; }

	public bool ReduceMotion { get; set; }

	public bool RoundedBars { get; set; }

	public bool NetworkInBits { get; set; }

	public bool TemperatureInFahrenheit { get; set; }

	public bool StripBars { get; set; }

	public bool ChatDrawerOpen { get; set; }

	public Theme Theme { get; set; } = Moku.Scene.Theme.Resolve("black", "white");

	public BluetoothDeviceInfo? HeadsetBadge { get; set; }

	public bool LyricsOpen { get; set; }

	public bool LyricsAvailable { get; set; }

	private SKColor Accent => Theme.Accent;

	public float OpenScale { get; set; } = 1f;

	public IslandSide Side { get; set; }

	public float StagePadding => _m.StagePadding;

	public float SideCentreY { get; set; }

	public float StageHeightDip { get; set; }

	private bool Vertical => Side != IslandSide.Top;

	public bool SolidOverGame { get; set; }

	/// <summary>Resource saver: 0 draws the glass, 1 a flat opaque fill of the theme's tint; in between the fill fades over the glass.</summary>
	public float FlatGlass { get; set; }

	public StripBackground StripBackdrop { get; set; }

	public bool DeckLive { get; set; }

	public SKPoint? Pointer { get; set; }

	public Hit PressedHit { get; set; } = Hit.None;

	public bool Animating { get; private set; }

	public bool LiveFrames { get; private set; }

	private SKPoint? LayoutPointer
	{
		get
		{
			SKPoint? pointer = Pointer;
			if (pointer.HasValue)
			{
				SKPoint valueOrDefault = pointer.GetValueOrDefault();
				return Unzoom(valueOrDefault.X, valueOrDefault.Y);
			}
			return null;
		}
	}

	public GlassBackdrop? GlassBackdrop { get; set; }

	public bool SolidUnderText
	{
		get
		{
			if (!_clearSurface)
			{
				if (Theme.Pill.Alpha != byte.MaxValue)
				{
					if (Theme.Glass)
					{
						if ((object)GlassBackdrop == null)
						{
							return SolidOverGame || FlatGlass >= 0.999f;
						}
						return true;
					}
					return false;
				}
				return true;
			}
			return false;
		}
	}

	public SKPointI StageOnScreen { get; set; }

	public GlassBackdrop? TileBackdrop { get; set; }

	public SKPointI TileOnScreen { get; set; }

	public bool AlbumBackground { get; set; } = true;

	public string ProgressBar { get; set; } = "wave";

	public SKImage? SourceIcon { get; set; }

	public MusicVolume MusicVolume { get; set; }

	private SKColor BarTint
	{
		get
		{
			// With Plain the strong tint glides to the accent (see the music update), so the change fades.
			if (!(_look?.Tint).HasValue)
			{
				return Accent;
			}
			return _tintStrong;
		}
	}

	public (float Content, float Viewport) NoticeExtent { get; private set; }

	public (float Content, float Viewport) MixerExtent { get; private set; }

	private SKRect _mixerTrack;

	private float _mixerOffset = float.NaN;

	private readonly Dictionary<string, float> _mixerPeaks = new Dictionary<string, float>(StringComparer.Ordinal);

	private readonly HashSet<string> _liveMixerKeys = new HashSet<string>(StringComparer.Ordinal);

	private static readonly string[] PercentStrings = Enumerable.Range(0, 101).Select(static i => $"{i}%").ToArray();

	private static readonly string[] UpperAsciiChars = Enumerable.Range(0, 128).Select(static i => ((char)i).ToString()).ToArray();

	private const float MixerRowHeight = 40f;

	private const float MixerRowGap = 6f;

	private const float MixerRowStep = MixerRowHeight + MixerRowGap;

	public float OverlayNeededWidth { get; private set; }

	public StripPlan OverlayPlan { get; private set; }

	public string ReminderDetail { get; set; } = "";

	public int ClipboardShown { get; private set; } = 3;

	public int ShelfShown { get; private set; } = 4;

	public string TrialPrice { get; set; } = "";

	public bool LockedNotFromStore { get; set; }

	private void DrawCallPill(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		CallState call = panels.Call;
		float num = island.Left + 20f;
		float midY = island.MidY;
		DrawMicGlyph(canvas, num, midY, 9f, call.Muted, alpha);
		AddHit(IslandHit.MicToggle, SKRect.Create(island.Left, island.Top, 40f, island.Height));
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, CallSession.Format(call.Elapsed), num + 16f, midY + 5f, SKTextAlign.Left, _subtitleFont, _text);
		_text.Color = (call.Muted ? MutedRed : CallGreen).WithAlpha((byte)(204f * alpha));
		string text = (call.Muted ? Loc.T("muted") : Loc.T("live"));
		Text(canvas, text, island.Right - 14f, midY + 4f, SKTextAlign.Right, _clockFont, _text);
		if (call.Meeting.Length > 0)
		{
			float num2 = Measure(_clockFont, text);
			float num3 = num + 16f + Measure(_subtitleFont, CallSession.Format(call.Elapsed)) + 10f;
			float num4 = island.Right - 14f - num2 - 10f;
			_text.Color = Secondary(153, alpha);
			Text(canvas, Ellipsize(call.Meeting, _clockFont, num4 - num3), num3, midY + 4f, SKTextAlign.Left, _clockFont, _text);
		}
	}

	private void DrawRecordingPill(SKCanvas canvas, SKRect island, float alpha, PanelContent panels, double seconds)
	{
		ObsState obs = panels.Obs;
		float num = island.Left + 20f;
		float midY = island.MidY;
		bool streaming = obs.Streaming;
		double num2 = (streaming ? obs.StreamingSince : obs.RecordingSince);
		float num3 = (ReduceMotion ? 1f : (0.7f + 0.3f * (float)Math.Abs(Math.Sin(seconds * Math.PI))));
		_fill.Color = MutedRed.WithAlpha((byte)(255f * alpha * num3));
		canvas.DrawCircle(num, midY, 5f, _fill);
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		string text = (streaming ? "LIVE" : "REC");
		Text(canvas, text, num + 12f, midY + 5f, SKTextAlign.Left, _subtitleFont, _text);
		string text2 = CallSession.Format(TimeSpan.FromSeconds(Math.Max(0.0, seconds - num2)));
		float num4 = Measure(_subtitleFont, text);
		Text(canvas, text2, num + 12f + num4 + 8f, midY + 5f, SKTextAlign.Left, _subtitleFont, _text);
		if (obs.Scene.Length > 0)
		{
			float num5 = num + 12f + num4 + 8f + Measure(_subtitleFont, text2) + 10f;
			_text.Color = Secondary(153, alpha);
			Text(canvas, Ellipsize(obs.Scene, _clockFont, island.Right - 14f - num5), island.Right - 14f, midY + 4f, SKTextAlign.Right, _clockFont, _text);
		}
	}

	private void DrawDownloadPill(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		if (panels.Downloads.Count != 0)
		{
			DownloadProgress downloadProgress = panels.Downloads[0];
			float num = island.Left + 20f;
			float midY = island.MidY;
			DrawDownloadGlyph(canvas, num, midY, 8f, alpha);
			string text = (downloadProgress.IsStalled ? Loc.T("stalled") : Rate(downloadProgress.BytesPerSecond, inBits: false));
			_text.Color = Secondary(153, alpha);
			float num2 = Measure(_clockFont, text);
			Text(canvas, text, island.Right - 14f, midY + 4f, SKTextAlign.Right, _clockFont, _text);
			string text2 = ((panels.Downloads.Count > 1) ? Loc.T("{0} files", panels.Downloads.Count) : downloadProgress.Name);
			float num3 = num + 14f;
			_text.Color = Paper.WithAlpha((byte)(255f * alpha));
			Text(canvas, Ellipsize(text2, _subtitleFont, island.Right - 22f - num2 - num3), num3, midY + 5f, SKTextAlign.Left, _subtitleFont, _text);
		}
	}

	private void DrawDownloadGlyph(SKCanvas canvas, float cx, float cy, float r, float alpha)
	{
		Lucide.Draw(canvas, LucideIcon.Download, cx, cy, r * 2.1f, Accent.WithAlpha((byte)(240f * alpha)));
	}

	private void DrawMicGlyph(SKCanvas canvas, float cx, float cy, float r, bool muted, float alpha)
	{
		Lucide.Draw(canvas, muted ? LucideIcon.MicOff : LucideIcon.Mic, cx, cy, r * 2.1f, (muted ? MutedRed : CallGreen).WithAlpha((byte)(240f * alpha)));
	}

	// The sensor indicator is Moku's logo pixel: a 6-dip rounded square 5 dip off the pill's left side
	// (below it on a side island), steady, in macOS colours: camera green, screen purple, mic orange.
	private static readonly SKColor SensorCamera = new SKColor(48, 209, 88);

	private static readonly SKColor SensorScreen = new SKColor(191, 90, 242);

	private static readonly SKColor SensorMic = new SKColor(byte.MaxValue, 159, 10);

	private float _privacyK;

	private bool _privacyAppearing;

	private SKColor _privacyTint = SensorMic;

	private bool _privacyTipShown;

	private static SKColor SensorTint(PrivacySnapshot privacy)
	{
		if (!privacy.Camera)
		{
			if (!privacy.Screen)
			{
				return SensorMic;
			}
			return SensorScreen;
		}
		return SensorCamera;
	}

	private void DrawPrivacyPixel(SKCanvas canvas, SKRect island, IslandModel model, PanelContent panels)
	{
		PrivacySnapshot privacy = panels.Privacy;
		// The pixel lives while a sensor is in use; opening the card or a pop-up only fades it.
		bool flag = privacy.Any;
		bool beside = model.Mode == IslandMode.Idle || model.Mode == IslandMode.Compact || model.Mode == IslandMode.Expanded || model.Mode == IslandMode.Hud;
		if (flag)
		{
			_privacyTint = SensorTint(privacy);
		}
		if (flag != _privacyAppearing)
		{
			_privacyAppearing = flag;
		}
		float k = _privacyK;
		float target = (flag ? 1f : 0f);
		if (_offscreen)
		{
			k = target;
		}
		else if (k != target)
		{
			// About 220 ms in, 180 ms out.
			k = (flag ? MathF.Min(1f, k + _frameDt / 0.22f) : MathF.Max(0f, k - _frameDt / 0.18f));
			Animating = true;
		}
		_privacyK = k;
		float fade = (beside ? ((1f - model.ExpandProgress) * (1f - model.HudProgress)) : 0f);
		if (k <= 0.001f || fade <= 0.01f)
		{
			return;
		}
		float alpha;
		float scale;
		if (_privacyAppearing)
		{
			// A soft spring on the way in (scale from nothing with a slight settle), fade only with Reduce Motion.
			alpha = k * k * (3f - 2f * k);
			float t = k - 1f;
			scale = (ReduceMotion ? 1f : (1f + 2.2f * t * t * t + 1.2f * t * t));
		}
		else
		{
			alpha = k;
			scale = 1f;
		}
		alpha *= fade;
		SKRect pixel = PrivacyPixelRect(island);
		float size = 6f * Math.Clamp(scale, 0f, 1.15f);
		_fill.Color = _privacyTint.WithAlpha((byte)(255f * alpha));
		// Not by colour alone (WCAG 1.4.1): the camera keeps the logo's rounded square, the microphone is a
		// round dot (as macOS's), and screen sharing a small landscape screen.
		if (_privacyTint == SensorMic)
		{
			canvas.DrawCircle(pixel.MidX, pixel.MidY, size / 2f, _fill);
		}
		else if (_privacyTint == SensorScreen)
		{
			SKRect wide = SKRect.Create(pixel.MidX - size * 0.62f, pixel.MidY - size * 0.4f, size * 1.24f, size * 0.8f);
			canvas.DrawRoundRect(wide, 1.2f * size / 6f, _fill);
		}
		else
		{
			SKRect shape = SKRect.Create(pixel.MidX - size / 2f, pixel.MidY - size / 2f, size, size);
			canvas.DrawRoundRect(shape, 1.6f * size / 6f, _fill);
		}
		if (!flag || model.Mode == IslandMode.Expanded || fade < 0.5f)
		{
			_privacyTipShown = false;
			return;
		}
		// A 24 dip target round the 6 dip pixel (WCAG 2.5.8).
		SKRect hit = SKRect.Inflate(pixel, 9f, 9f);
		AddHit(IslandHit.PrivacyDot, hit);
		string line = PrivacyLine(privacy, panels.PrivacyApps ?? Array.Empty<SensorUse>());
		line = Ellipsize(line, _clockFont, 320f);
		float width = Measure(_clockFont, line) + 20f;
		float left = (Vertical ? (pixel.MidX - width / 2f) : (pixel.Left - 4f));
		SKRect tipAt = SKRect.Create(left, MathF.Max(pixel.Bottom + 8f, island.Bottom + 6f), width, 22f);
		// The capsule can be hovered itself (WCAG 1.4.13): once shown it stays while the pointer is on the
		// pixel, on the capsule, or on the gap between them.
		SKRect stay = new SKRect(MathF.Min(hit.Left, tipAt.Left), hit.Top, MathF.Max(hit.Right, tipAt.Right), tipAt.Bottom);
		bool over = Over(LayoutPointer, hit) || (_privacyTipShown && Over(LayoutPointer, stay));
		if (_privacyTipShown)
		{
			AddHit(IslandHit.PrivacyDot, tipAt);
		}
		float hover = HoverK(IslandHit.PrivacyDot, over, 1);
		_privacyTipShown = over;
		if (hover > 0.01f)
		{
			// Hovering the pixel names who is using what, in a small capsule under it.
			SKRect tip = SKRect.Create(left, tipAt.Top - 3f * (1f - hover), width, 22f);
			byte a = (byte)(255f * hover * fade);
			_fill.Color = new SKColor(28, 28, 30, a);
			canvas.DrawRoundRect(tip, 11f, _fill);
			_stroke.StrokeWidth = 1f;
			_stroke.Color = SKColors.White.WithAlpha((byte)(30f * hover * fade));
			canvas.DrawRoundRect(SKRect.Inflate(tip, -0.5f, -0.5f), 10.5f, _stroke);
			_text.Color = Paper.WithAlpha(a);
			Text(canvas, line, tip.Left + 10f, tip.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
		}
	}

	internal SKRect PrivacyPixelRect(SKRect island)
	{
		if (Vertical)
		{
			return SKRect.Create(island.MidX - 3f, island.Bottom + 5f, 6f, 6f);
		}
		return SKRect.Create(island.Left - 5f - 6f, island.MidY - 3f, 6f, 6f);
	}

	// "Telegram · microphone", "Zoom · camera and microphone": who uses what, in one line.
	private static string PrivacyLine(PrivacySnapshot privacy, IReadOnlyList<SensorUse> apps)
	{
		List<(string App, bool Camera, bool Screen, bool Mic)> list = new List<(string, bool, bool, bool)>();
		foreach (var (sensor, names) in SensorApps.BySensor(apps, SensorAppNames.Name))
		{
			foreach (string name in names)
			{
				int num = list.FindIndex(((string App, bool Camera, bool Screen, bool Mic) e) => string.Equals(e.App, name, StringComparison.CurrentCultureIgnoreCase));
				if (num < 0)
				{
					list.Add((name, false, false, false));
					num = list.Count - 1;
				}
				var entry = list[num];
				list[num] = (entry.App, entry.Camera || sensor == Sensor.Camera, entry.Screen || sensor == Sensor.Screen, entry.Mic || sensor == Sensor.Microphone);
			}
		}
		if (list.Count == 0)
		{
			return Loc.T(privacy.Label);
		}
		List<string> parts = new List<string>(list.Count);
		foreach (var item in list)
		{
			List<string> words = new List<string>(3);
			if (item.Camera)
			{
				words.Add(Loc.T("camera"));
			}
			if (item.Screen)
			{
				words.Add(Loc.T("screen sharing"));
			}
			if (item.Mic)
			{
				words.Add(Loc.T("microphone"));
			}
			string text = words.Count switch
			{
				1 => words[0],
				2 => Loc.T("{0} and {1}", words[0], words[1]),
				_ => Loc.T("{0}, {1} and {2}", words[0], words[1], words[2]),
			};
			parts.Add(item.App + " · " + text);
		}
		return string.Join(", ", parts);
	}

	private static string PrivacyApps(PrivacySnapshot privacy, IReadOnlyList<SensorUse> apps)
	{
		List<string> names = new List<string>();
		foreach (var item in SensorApps.BySensor(apps, SensorAppNames.Name))
		{
			foreach (string name in item.Apps)
			{
				if (!names.Contains(name, StringComparer.CurrentCultureIgnoreCase))
				{
					names.Add(name);
				}
			}
		}
		if (names.Count != 0)
		{
			return string.Join(", ", names);
		}
		return Loc.T(privacy.Label);
	}

	// Tiny authored sensor glyphs (capsules and rounded rects, 1.5-dip stroke) in the island's icon style.
	private void DrawSensorGlyph(SKCanvas canvas, Sensor sensor, float cx, float cy, SKColor color)
	{
		_stroke.StrokeWidth = 1.5f;
		_stroke.Color = color;
		_stroke.StrokeCap = SKStrokeCap.Round;
		switch (sensor)
		{
		case Sensor.Camera:
			canvas.DrawRoundRect(SKRect.Create(cx - 6f, cy - 3.75f, 8.5f, 7.5f), 2f, _stroke);
			canvas.DrawRoundRect(SKRect.Create(cx + 3.75f, cy - 2.25f, 2.25f, 4.5f), 1.1f, _stroke);
			break;
		case Sensor.Screen:
			canvas.DrawRoundRect(SKRect.Create(cx - 6f, cy - 5f, 12f, 8f), 1.8f, _stroke);
			canvas.DrawLine(cx - 2f, cy + 5.5f, cx + 2f, cy + 5.5f, _stroke);
			break;
		default:
			canvas.DrawRoundRect(SKRect.Create(cx - 2.25f, cy - 6f, 4.5f, 7.5f), 2.25f, _stroke);
			canvas.DrawArc(SKRect.Create(cx - 4.5f, cy - 4.5f, 9f, 8f), 20f, 140f, useCenter: false, _stroke);
			canvas.DrawLine(cx, cy + 3.5f, cx, cy + 6f, _stroke);
			break;
		}
		_stroke.StrokeCap = SKStrokeCap.Butt;
	}

	// The open card says it in one quiet line at the left of the tab row, led by the sensor glyphs.
	private void DrawPrivacyChip(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		PrivacySnapshot privacy = panels.Privacy;
		if (!privacy.Any || alpha < 0.01f)
		{
			return;
		}
		float cy = island.Top + _m.TabsTop + _m.TabSize / 2f;
		float left = island.Left + 20f;
		float right = _tabsLeft - 10f;
		if (right - left < 16f)
		{
			return;
		}
		float x = left;
		Sensor[] order = new Sensor[3]
		{
			Sensor.Camera,
			Sensor.Screen,
			Sensor.Microphone
		};
		foreach (Sensor sensor in order)
		{
			bool on = sensor switch
			{
				Sensor.Camera => privacy.Camera,
				Sensor.Screen => privacy.Screen,
				_ => privacy.Microphone,
			};
			if (on && x + 12f <= right)
			{
				SKColor tint = sensor switch
				{
					Sensor.Camera => SensorCamera,
					Sensor.Screen => SensorScreen,
					_ => SensorMic,
				};
				DrawSensorGlyph(canvas, sensor, x + 6f, cy, tint.WithAlpha((byte)(255f * alpha)));
				x += 16f;
			}
		}
		string line = PrivacyLine(privacy, panels.PrivacyApps ?? Array.Empty<SensorUse>());
		float room = right - x - 2f;
		if (Measure(_clockFont, line) > room)
		{
			// Short of room the glyphs say what, the words say who.
			line = PrivacyApps(privacy, panels.PrivacyApps ?? Array.Empty<SensorUse>());
		}
		if (room > 30f)
		{
			_text.Color = Secondary(176, alpha);
			Text(canvas, Ellipsize(line, _clockFont, room), x + 2f, cy + 4f, SKTextAlign.Left, _clockFont, _text);
		}
		SKRect rect = new SKRect(left - 6f, island.Top, right, island.Top + _m.TabsTop + _m.TabSize + 8f);
		AddHit(IslandHit.PrivacyDot, rect);
		float num3 = HoverK(IslandHit.PrivacyDot, Over(LayoutPointer, rect));
		if (!(num3 <= 0.003f))
		{
			DrawPrivacyHover(canvas, island, left, cy + 16f, alpha * num3, privacy, panels.PrivacyApps ?? Array.Empty<SensorUse>());
		}
	}

	private void DrawPrivacyHover(SKCanvas canvas, SKRect island, float dotX, float top, float alpha, PrivacySnapshot privacy, IReadOnlyList<SensorUse> apps)
	{
		List<string> list = new List<string>(3);
		foreach (var item3 in SensorApps.BySensor(apps, SensorAppNames.Name))
		{
			Sensor item = item3.Sensor;
			IReadOnlyList<string> item2 = item3.Apps;
			string text = item switch
			{
				Sensor.Screen => Loc.T("Screen capture"), 
				Sensor.Camera => Loc.T("Camera"), 
				_ => Loc.T("Microphone"), 
			};
			list.Add(Loc.T("{0}: {1}", text, string.Join(", ", item2)));
		}
		if (list.Count == 0)
		{
			list.Add(Loc.T(privacy.Label));
		}
		float num = island.Width - 2f * (dotX - island.Left - 8f);
		float num2 = 0f;
		for (int i = 0; i < list.Count; i++)
		{
			list[i] = Ellipsize(list[i], _clockFont, num - 20f);
			num2 = MathF.Max(num2, Measure(_clockFont, list[i]));
		}
		SKRect rect = SKRect.Create(dotX - 8f, top, num2 + 20f, (float)list.Count * 16f + 14f - 4f);
		_fill.Color = new SKColor(22, 22, 24).WithAlpha((byte)(242f * alpha));
		canvas.DrawRoundRect(rect, Round(9f), _fill);
		_stroke.StrokeWidth = 1f;
		_stroke.Color = SKColors.White.WithAlpha((byte)(36f * alpha));
		canvas.DrawRoundRect(SKRect.Inflate(rect, -0.5f, -0.5f), Round(8.5f), _stroke);
		_text.Color = Paper.WithAlpha((byte)(240f * alpha));
		for (int j = 0; j < list.Count; j++)
		{
			Text(canvas, list[j], rect.Left + 10f, rect.Top + 7f + 9f + (float)j * 16f, SKTextAlign.Left, _clockFont, _text);
		}
	}

	private void DrawCameraCaption(SKCanvas canvas, SKRect frame, float alpha, string message)
	{
		// Up to two centred lines rather than a cut-off word.
		_text.Color = Secondary(153, alpha);
		string[] lines = Wrap(message, _clockFont, frame.Width - 16f, 2);
		float baseline = frame.MidY + 4f - (float)(lines.Length - 1) * 7f;
		for (int i = 0; i < lines.Length; i++)
		{
			Text(canvas, lines[i], frame.MidX, baseline + (float)i * 14f, SKTextAlign.Center, _clockFont, _text);
		}
	}

	private SKImage? ResolveCameraImage(CameraFrame? frame)
	{
		if ((object)frame == null)
		{
			_cameraImage?.Dispose();
			_cameraImage = null;
			_cameraVersion = -1L;
			return null;
		}
		if (frame.Version == _cameraVersion)
		{
			return _cameraImage;
		}
		SKImage sKImage = SKImage.FromPixelCopy(new SKImageInfo(frame.Width, frame.Height, SKColorType.Bgra8888, SKAlphaType.Opaque), frame.Pixels, frame.Stride);
		if (sKImage == null)
		{
			return _cameraImage;
		}
		_cameraImage?.Dispose();
		_cameraImage = sKImage;
		_cameraVersion = frame.Version;
		return _cameraImage;
	}

	internal static string AgentName(AgentKind agent)
	{
		return agent switch
		{
			AgentKind.Claude => "Claude Code", 
			AgentKind.Codex => "Codex", 
			AgentKind.Antigravity => "Antigravity", 
			AgentKind.Custom => Loc.T("Custom agent"), 
			_ => "Hermes", 
		};
	}

	internal static string AgentName(AgentSession session)
	{
		if (session.Label.Length <= 0)
		{
			return AgentName(session.Agent);
		}
		return session.Label;
	}

	private static string AgentStateText(AgentSession session)
	{
		return session.State switch
		{
			AgentState.Working => (session.Detail.Length > 0) ? AgentDetail(session.Detail) : Loc.T("Working"),
			AgentState.Waiting => (session.Detail.Length > 0) ? AgentDetail(session.Detail) : Loc.T("Needs you"),
			AgentState.Done => Loc.T("Done"),
			AgentState.Error => (session.Detail.Length > 0) ? AgentDetail(session.Detail) : Loc.T("Stopped with an error"),
			AgentState.Unknown => Loc.T("No word for a while"),
			_ => Loc.T("Ready"),
		};
	}

	// The agent hooks describe each step in fixed English phrases ("Allow Bash?", "Editing app.cs");
	// shown in the island's language, with the tool or file name kept as is.
	internal static string AgentDetail(string detail)
	{
		switch (detail)
		{
		case "Editing files":
			return Loc.T("Editing files");
		case "Reading files":
			return Loc.T("Reading files");
		case "Running a command":
			return Loc.T("Running a command");
		case "Searching the code":
			return Loc.T("Searching the code");
		case "Looking on the web":
			return Loc.T("Looking on the web");
		case "Handing work to a subagent":
			return Loc.T("Handing work to a subagent");
		case "Planning":
			return Loc.T("Planning");
		case "Working":
			return Loc.T("Working");
		case "Wants your permission":
			return Loc.T("Wants your permission");
		}
		if (detail.StartsWith("Allow ", StringComparison.Ordinal) && detail.EndsWith('?') && detail.Length > 7)
		{
			return Loc.T("Allow {0}?", detail.Substring(6, detail.Length - 7));
		}
		if (detail.StartsWith("Editing ", StringComparison.Ordinal))
		{
			return Loc.T("Editing {0}", detail.Substring(8));
		}
		if (detail.StartsWith("Reading ", StringComparison.Ordinal))
		{
			return Loc.T("Reading {0}", detail.Substring(8));
		}
		if (detail.StartsWith("Using ", StringComparison.Ordinal))
		{
			return Loc.T("Using {0}", detail.Substring(6));
		}
		return detail;
	}

	private SKColor AgentColor(AgentState state, float alpha)
	{
		return state switch
		{
			AgentState.Working => WorkingCyan.WithAlpha((byte)(255f * alpha)), 
			AgentState.Waiting => AgentAmber.WithAlpha((byte)(255f * alpha)), 
			AgentState.Error => MutedRed.WithAlpha((byte)(255f * alpha)), 
			AgentState.Done => CallGreen.WithAlpha((byte)(255f * alpha)), 
			_ => Paper.WithAlpha((byte)(102f * alpha)), 
		};
	}

	private void DrawAgentPill(SKCanvas canvas, SKRect island, float alpha, PanelContent panels, double seconds)
	{
		AgentsPanelState agents = panels.Agents;
		AgentSession lead = agents.Lead;
		if ((object)lead == null)
		{
			return;
		}
		float midY = island.MidY;
		float num = island.Left + 20f;
		DrawAgentAvatar(canvas, SKRect.Create(num - 8f, midY - 8f, 16f, 16f), lead, finished: false, alpha, badge: false, agents.Now, stepped: true);
		float num2 = island.Right - 14f;
		string text = AgentClock(agents.Now - lead.Since);
		_text.Color = Secondary(153, alpha);
		Text(canvas, text, num2, midY + 4f, SKTextAlign.Right, _monoFont, _text);
		num2 -= Measure(_monoFont, text) + 8f;
		int num3 = 0;
		foreach (AgentSession item in agents.Ordered)
		{
			bool flag = (object)item == lead;
			if (!flag)
			{
				AgentState state = item.State;
				bool flag2 = (((uint)(state - 1) <= 1u || state == AgentState.Error) ? true : false);
				flag = !flag2;
			}
			if (!flag && ++num3 <= 4)
			{
				_fill.Color = AgentColor(item.State, alpha);
				canvas.DrawCircle(num2 - 3f, midY, 3f, _fill);
				num2 -= 9f;
			}
		}
		if (num3 > 4)
		{
			string text2 = "+" + (num3 - 4);
			_text.Color = Secondary(128, alpha);
			Text(canvas, text2, num2, midY + 4f, SKTextAlign.Right, _monoFont, _text);
			num2 -= Measure(_monoFont, text2) + 4f;
		}
		if (num3 > 0)
		{
			num2 -= 4f;
		}
		float num4 = num + 17f;
		string text3 = ((lead.Project.Length > 0) ? lead.Project : AgentName(lead));
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		string text4 = Ellipsize(text3, _clockFont, MathF.Min(110f, num2 - num4));
		Text(canvas, text4, num4, midY + 4f, SKTextAlign.Left, _clockFont, _text);
		num4 += Measure(_clockFont, text4) + 7f;
		if (num2 - num4 > 24f)
		{
			_text.Color = ((lead.State == AgentState.Waiting) ? AgentAmber.WithAlpha((byte)(255f * alpha)) : Secondary(166, alpha));
			Text(canvas, Ellipsize(AgentStateText(lead), _clockFont, num2 - num4), num4, midY + 4f, SKTextAlign.Left, _clockFont, _text);
		}
		AddHit(IslandHit.AgentPill, island);
	}

	private void DrawAgentsPanel(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		SKRect area = new SKRect(island.Left + 16f, island.Top + 28f, island.Right - 16f, island.Bottom - 12f);
		AgentsPanelState agents = panels.Agents;
		AgentRowCount = 0;
		AgentSession open = agents.Open;
		if ((object)open != null)
		{
			DrawAgentSession(canvas, island, area, open, agents, alpha);
			return;
		}
		IReadOnlyList<AgentSession> ordered = agents.Ordered;
		AgentRowCount = ordered.Count;
		if (ordered.Count == 0)
		{
			FitTo(island, island.Top + 114f);
			DrawAgentsEmpty(canvas, area, agents.Connected, alpha);
			return;
		}
		// The card ends 16 dip under the last row instead of leaving an empty band.
		// Past the usual height it fits whole rows (the rest scroll), so no half-empty band either.
		int fitRows = Math.Min(ordered.Count, Math.Max(1, (int)((_m.AgentsHeight - 16f - 28f - 22f + 5f) / 47f)));
		FitTo(island, area.Top + 22f + (float)fitRows * 47f - 5f);
		SKPoint? layoutPointer = LayoutPointer;
		float num = area.Top + 8f;
		float num2 = DrawAgentTally(canvas, area.Left, num, ordered, agents, alpha);
		float num3 = area.Right;
		if (ordered.Any(delegate(AgentSession s)
		{
			AgentState state = s.State;
			return (state == AgentState.Listening || (uint)(state - 3) <= 1u) ? true : false;
		}))
		{
			num3 = DrawHeaderWord(canvas, area.Right, num, Loc.T("Clear"), IslandHit.AgentsClear, alpha, layoutPointer);
		}
		float num4 = area.Top + 22f;
		int num6 = (AgentRowsShown = Math.Max(1, (int)((area.Bottom - num4 + 5f) / 47f)));
		int num7 = Math.Clamp(agents.Scroll, 0, Math.Max(0, ordered.Count - num6));
		int num8 = Math.Min(num6, ordered.Count - num7);
		string text = Loc.T("{0}–{1} of {2}", num7 + 1, num7 + num8, ordered.Count);
		if (ordered.Count > num6 && num2 + 8f + Measure(_clockFont, text) < num3 - 6f)
		{
			_text.Color = Secondary(128, alpha);
			Text(canvas, text, num2 + 8f, num + 4f, SKTextAlign.Left, _clockFont, _text);
		}
		for (int i = 0; i < num8; i++)
		{
			AgentSession agentSession = ordered[num7 + i];
			bool finished = agentSession.State == AgentState.Done || (agentSession.State == AgentState.Listening && agents.IsUnseen(agentSession));
			DrawAgentRow(canvas, SKRect.Create(area.Left, num4 + (float)i * 47f, area.Width, 42f), agentSession, agents.NameOf(agentSession), finished, num7 + i, alpha, agents.Now);
		}
	}

	private void DrawAgentsEmpty(SKCanvas canvas, SKRect area, bool connected, float alpha)
	{
		float num = area.MidY - 18f;
		AgentKind[] array = new AgentKind[4]
		{
			AgentKind.Claude,
			AgentKind.Codex,
			AgentKind.Antigravity,
			AgentKind.Hermes
		};
		for (int i = 0; i < array.Length; i++)
		{
			SKRect rect = SKRect.Create(area.MidX - 14f - (float)(array.Length - 1) * 18f + (float)i * 36f, num - 14f, 28f, 28f);
			SKColor sKColor = AgentTint(array[i]);
			_fill.Color = sKColor.WithAlpha((byte)(36f * alpha));
			canvas.DrawRoundRect(rect, Round(8.5f), _fill);
			DrawAgentMark(canvas, array[i], rect.MidX, rect.MidY, sKColor.WithAlpha(176), alpha, 1f);
		}
		// One short line; how to connect an agent lives in Settings.
		_ = connected;
		_text.Color = Secondary(170, alpha);
		Text(canvas, Loc.T("No agents running"), area.MidX, num + 38f, SKTextAlign.Center, _subtitleFont, _text);
	}

	private float DrawAgentTally(SKCanvas canvas, float left, float cy, IReadOnlyList<AgentSession> sessions, AgentsPanelState agents, float alpha)
	{
		(int Working, int Waiting, int Done, int Errors) tuple = AgentTool.Tally(sessions);
		int item = tuple.Working;
		int item2 = tuple.Waiting;
		int item3 = tuple.Done;
		int item4 = tuple.Errors;
		item3 += sessions.Count((AgentSession s) => s.State == AgentState.Listening && agents.IsUnseen(s));
		// One plain secondary line, every part the same shape: "1 waiting · 1 running · 1 ready".
		List<string> list = new List<string>();
		if (item2 > 0)
		{
			list.Add(Loc.Plural(item2, "1 waiting", "{0} waiting"));
		}
		if (item4 > 0)
		{
			list.Add((item4 == 1) ? Loc.T("1 failed") : Loc.T("{0} failed", item4));
		}
		if (item > 0)
		{
			list.Add(Loc.Plural(item, "1 running", "{0} running"));
		}
		if (item3 > 0)
		{
			list.Add((item3 == 1) ? Loc.T("1 ready") : Loc.T("{0} ready", item3));
		}
		string text = ((list.Count > 0) ? string.Join(" · ", list) : Loc.Plural(sessions.Count, "1 session, all quiet", "{0} sessions, all quiet"));
		_text.Color = Secondary(153, alpha);
		Text(canvas, text, left + 2f, cy + 4f, SKTextAlign.Left, _clockFont, _text);
		return left + 2f + Measure(_clockFont, text);
	}

	private float DrawHeaderWord(SKCanvas canvas, float right, float cy, string word, IslandHit hit, float alpha, SKPoint? pointer)
	{
		float num = Measure(_clockFont, word) + 16f;
		SKRect sKRect = SKRect.Create(right - num, cy - 10f, num, 20f);
		float num2 = HoverK(hit, Over(pointer, sKRect));
		DrawHoverSquare(canvas, sKRect, 8f, num2 * 0.6f, alpha);
		_text.Color = Paper.WithAlpha((byte)((144f + 111f * num2) * alpha));
		Text(canvas, word, sKRect.MidX, cy + 4f, SKTextAlign.Center, _clockFont, _text);
		AddHit(hit, sKRect);
		return sKRect.Left;
	}

	private static SKColor AgentTint(AgentKind agent)
	{
		return agent switch
		{
			AgentKind.Claude => ClaudeClay, 
			AgentKind.Codex => CodexGreen, 
			AgentKind.Antigravity => AntigravityBlue, 
			AgentKind.Custom => CustomTints[0], 
			_ => HermesViolet, 
		};
	}

	private static SKColor AgentTint(AgentSession session)
	{
		if (session.Agent != AgentKind.Custom || session.Label.Length <= 0)
		{
			return AgentTint(session.Agent);
		}
		return CustomTints[(uint)StableHash(session.Label.ToLowerInvariant()) % (uint)CustomTints.Length];
	}

	private static LucideIcon StepIcon(AgentToolKind kind)
	{
		return kind switch
		{
			AgentToolKind.Editing => LucideIcon.SquarePen, 
			AgentToolKind.Reading => LucideIcon.File, 
			AgentToolKind.Command => LucideIcon.Terminal, 
			AgentToolKind.Searching => LucideIcon.Search, 
			AgentToolKind.Web => LucideIcon.Globe, 
			AgentToolKind.Subagent => LucideIcon.Rocket, 
			AgentToolKind.Planning => LucideIcon.Clipboard, 
			AgentToolKind.Asking => LucideIcon.Bell, 
			AgentToolKind.Thinking => LucideIcon.Cpu, 
			_ => LucideIcon.Puzzle, 
		};
	}

	private static string StepWord(AgentToolKind kind)
	{
		return kind switch
		{
			AgentToolKind.Editing => Loc.T("Editing"), 
			AgentToolKind.Reading => Loc.T("Reading"), 
			AgentToolKind.Command => Loc.T("A command"), 
			AgentToolKind.Searching => Loc.T("Searching the code"), 
			AgentToolKind.Web => Loc.T("On the web"), 
			AgentToolKind.Subagent => Loc.T("A subagent"), 
			AgentToolKind.Planning => Loc.T("Planning"), 
			_ => Loc.T("A tool"), 
		};
	}

	private void DrawAgentRow(SKCanvas canvas, SKRect row, AgentSession session, string name, bool finished, int index, float alpha, DateTimeOffset now)
	{
		SKPoint? layoutPointer = LayoutPointer;
		float num = HoverK(IslandHit.AgentRow, Over(layoutPointer, row), index);
		float num2 = PressK(IslandHit.AgentRow, Pressed(IslandHit.AgentRow, layoutPointer, row, index), index);
		AddHit(IslandHit.AgentRow, row, index);
		SKColor tint = AgentTint(session);
		bool flag = session.State == AgentState.Waiting;
		canvas.Save();
		float num3 = 1f - 0.03f * num2;
		canvas.Scale(num3, num3, row.MidX, row.MidY);
		using SKRoundRect sKRoundRect = new SKRoundRect(row, Round(13f));
		// Rows stay neutral; a waiting (or failed) row says so with a 2-dip bar on its left edge.
		_fill.Color = SKColors.White.WithAlpha((byte)((16f + 10f * num) * alpha));
		canvas.DrawRoundRect(sKRoundRect, _fill);
		if (flag || session.State == AgentState.Error)
		{
			_fill.Color = (flag ? AgentAmber : MutedRed).WithAlpha((byte)(255f * alpha));
			canvas.DrawRoundRect(SKRect.Create(row.Left + 3f, row.Top + 9f, 2f, row.Height - 18f), 1f, _fill);
		}
		if (session.State == AgentState.Working)
		{
			DrawWorkingFoot(canvas, row, sKRoundRect, tint, alpha);
		}
		SKRect box = SKRect.Create(row.Left + 8f, row.MidY - 14f, 28f, 28f);
		DrawAgentAvatar(canvas, box, session, finished, alpha, badge: true, now);
		float num4 = row.Right - 11f;
		string text = AgentClock(now - session.Since);
		_text.Color = Secondary(140, alpha);
		Text(canvas, text, num4, row.Top + 17f, SKTextAlign.Right, _monoFont, _text);
		float num5 = 0f;
		if (session.Project.Length > 0)
		{
			string text2 = Ellipsize(session.Project, _clockFont, 92f);
			num5 = Measure(_clockFont, text2) + 14f;
			_text.Color = Secondary(115, alpha);
			Text(canvas, text2, num4, row.Top + 32f, SKTextAlign.Right, _clockFont, _text);
			Lucide.Draw(canvas, LucideIcon.Folder, num4 - num5 + 5f, row.Top + 28f, 10f, Paper.WithAlpha((byte)(96f * alpha)));
		}
		float num6 = box.Right + 11f;
		string text3 = ((name.Length > 0) ? name : ((session.Project.Length > 0) ? session.Project : AgentName(session)));
		_text.Color = Paper.WithAlpha((byte)(242f * alpha));
		Text(canvas, Ellipsize(text3, _subtitleFont, num4 - Measure(_monoFont, text) - 10f - num6), num6, row.Top + 17f, SKTextAlign.Left, _subtitleFont, _text);
		var (icon, text4, color) = AgentLine(session, finished, tint, alpha);
		Lucide.Draw(canvas, icon, num6 + 5f, row.Top + 28f, 11f, color);
		_text.Color = color;
		Text(canvas, Ellipsize(text4, _clockFont, num4 - num5 - 8f - (num6 + 15f)), num6 + 15f, row.Top + 32f, SKTextAlign.Left, _clockFont, _text);
		canvas.Restore();
	}

	private (LucideIcon Icon, string Line, SKColor Ink) AgentLine(AgentSession session, bool finished, SKColor tint, float alpha)
	{
		if (finished)
		{
			return (Icon: LucideIcon.Check, Line: (session.State == AgentState.Done) ? Loc.T("Finished just now") : Loc.T("Finished, click to read"), Ink: CallGreen.WithAlpha((byte)(240f * alpha)));
		}
		return session.State switch
		{
			AgentState.Working => (Icon: StepIcon(AgentTool.Of(session.State, session.Detail)), Line: AgentStateText(session), Ink: Mix(tint, SKColors.White, 0.45f).WithAlpha((byte)(240f * alpha))), 
			AgentState.Waiting => (Icon: LucideIcon.Bell, Line: AgentStateText(session), Ink: AgentAmber.WithAlpha((byte)(240f * alpha))), 
			AgentState.Error => (Icon: LucideIcon.AlertTriangle, Line: AgentStateText(session), Ink: MutedRed.WithAlpha((byte)(240f * alpha))), 
			AgentState.Unknown => (Icon: LucideIcon.Clock, Line: AgentStateText(session), Ink: Secondary(153, alpha)), 
			_ => (Icon: LucideIcon.Message, Line: Loc.T("Ready for you"), Ink: Secondary(140, alpha)), 
		};
	}

	private SKShader GetWorkingFootShader(SKColor tint, byte alphaByte)
	{
		(SKColor, byte) key = (tint, alphaByte);
		if (_workingFootShaders.TryGetValue(key, out SKShader? cached))
		{
			return cached;
		}
		if (_workingFootShaders.Count >= 16)
		{
			foreach (SKShader s in _workingFootShaders.Values)
			{
				s.Dispose();
			}
			_workingFootShaders.Clear();
		}
		_colors3[0] = tint.WithAlpha(0);
		_colors3[1] = tint.WithAlpha(alphaByte);
		_colors3[2] = tint.WithAlpha(0);
		SKShader created = SKShader.CreateLinearGradient(new SKPoint(-90f, 0f), new SKPoint(90f, 0f), _colors3, SKShaderTileMode.Clamp);
		_workingFootShaders[key] = created;
		return created;
	}

	private void DrawWorkingFoot(SKCanvas canvas, SKRect row, SKRoundRect shape, SKColor tint, float alpha)
	{
		canvas.Save();
		canvas.ClipRoundRect(shape, SKClipOperation.Intersect, antialias: true);
		SKRect rect = new SKRect(row.Left, row.Bottom - 2f, row.Right, row.Bottom);
		_fill.Color = tint.WithAlpha((byte)(48f * alpha));
		canvas.DrawRect(rect, _fill);
		float num = (ReduceMotion ? 0.5f : ((float)(_frameSeconds * 0.45 % 1.0)));
		float num2 = row.Left - 90f + (row.Width + 180f) * num;
		SKShader shader = GetWorkingFootShader(tint, (byte)(255f * alpha));
		canvas.Save();
		canvas.Translate(num2, 0f);
		_fill.Color = SKColors.White;
		_fill.Shader = shader;
		canvas.DrawRect(new SKRect(rect.Left - num2, rect.Top, rect.Right - num2, rect.Bottom), _fill);
		_fill.Shader = null;
		canvas.Restore();
		canvas.Restore();
		if (!ReduceMotion)
		{
			KeepLive();
		}
	}

	private void DrawAgentAvatar(SKCanvas canvas, SKRect box, AgentSession session, bool finished, float alpha, bool badge, DateTimeOffset now, bool stepped = false)
	{
		SKColor sKColor = AgentTint(session);
		float num = box.Width * 0.3f;
		_fill.Color = sKColor.WithAlpha((byte)(48f * alpha));
		canvas.DrawRoundRect(box, Round(num), _fill);
		DrawAgentMark(canvas, session.Agent, box.MidX, box.MidY, sKColor, alpha, box.Width / 26f, session.Label);
		SKStrokeCap strokeCap = _stroke.StrokeCap;
		switch (session.State)
		{
		case AgentState.Working:
		{
			// A thin 1.5-dip arc, 2 dip outside the icon, in the agent's tint at 85%: it circles once every
			// 1.1 s and its length breathes between 70° and 110° over 2.2 s. Purely time-based; with Reduce
			// Motion it stays still and only its alpha breathes. No glow and no full ring under it.
			double t = _frameSeconds;
			float sweep;
			float start;
			float breath = 1f;
			if (stepped)
			{
				sweep = 0.25f;
				start = (float)(Math.Floor(t) * 0.125 % 1.0);
			}
			else if (ReduceMotion)
			{
				sweep = 0.25f;
				start = 0.08f;
				float p = (float)(t % 1.6 / 1.6);
				breath = 0.4f + 0.5f * (0.5f - 0.5f * MathF.Cos(p * MathF.PI * 2f));
			}
			else
			{
				float p2 = (float)(t % 2.2 / 2.2);
				float tri = ((p2 < 0.5f) ? (p2 * 2f) : (2f - p2 * 2f));
				float ease = 0f - (MathF.Cos(MathF.PI * tri) - 1f) / 2f;
				sweep = (70f + 40f * ease) / 360f;
				start = (float)(t / 1.1 % 1.0);
			}
			_stroke.StrokeWidth = 1.5f;
			_stroke.StrokeCap = SKStrokeCap.Round;
			// The 85% is mixed into the colour (over the card's own black) rather than drawn as alpha, so
			// the polyline's overlapping joints do not bead.
			_stroke.Color = Mix(Mix(Theme.Pill.WithAlpha(byte.MaxValue), SKColors.White, 0.06f), sKColor, 0.85f * breath).WithAlpha((byte)(255f * alpha));
			DrawRingArc(canvas, SKRect.Inflate(box, 2f, 2f), Round(num + 2f), start, sweep);
			if (!stepped)
			{
				// A real animation: every display frame, not the 30 fps live-frame pace.
				Animating = true;
			}
			break;
		}
		case AgentState.Unknown:
		{
			using SKRoundRect ring = new SKRoundRect(SKRect.Inflate(box, 2f, 2f), Round(num + 2f));
			_stroke.StrokeWidth = 1.5f;
			_stroke.PathEffect = Dash3_3;
			_stroke.Color = Paper.WithAlpha((byte)(80f * alpha));
			canvas.DrawRoundRect(ring, _stroke);
			_stroke.PathEffect = null;
			break;
		}
		}
		_stroke.StrokeCap = strokeCap;
		if (!badge)
		{
			return;
		}
		switch (session.State)
		{
		case AgentState.Waiting:
		case AgentState.Error:
		{
			// Waiting for you: a steady 6-dip accent dot at the icon's top-right; an error: a red one.
			SKPoint c = new SKPoint(box.Right - 1f, box.Top + 1f);
			_fill.Color = Theme.Pill.WithAlpha((byte)(255f * alpha));
			canvas.DrawCircle(c, 4.75f, _fill);
			_fill.Color = ((session.State == AgentState.Waiting) ? Accent : new SKColor(byte.MaxValue, 69, 58)).WithAlpha((byte)(255f * alpha));
			canvas.DrawCircle(c, 3f, _fill);
			break;
		}
		default:
		{
			if (!finished)
			{
				break;
			}
			// Done: a green check that fades away after 1.5 s.
			double since = (now - session.Since).TotalSeconds;
			float fade = Math.Clamp(1f - (float)((since - 1.5) / 0.35), 0f, 1f);
			if (fade <= 0.01f)
			{
				break;
			}
			if (fade < 0.999f)
			{
				Animating = true;
			}
			SKPoint c2 = new SKPoint(box.Right + 1f, box.Bottom + 1f);
			_fill.Color = Theme.Pill.WithAlpha((byte)(255f * alpha * fade));
			canvas.DrawCircle(c2, 7.5f, _fill);
			_fill.Color = new SKColor(48, 209, 88).WithAlpha((byte)(255f * alpha * fade));
			canvas.DrawCircle(c2, 6f, _fill);
			Lucide.Draw(canvas, LucideIcon.Check, c2.X, c2.Y, 8.5f, Ink.WithAlpha((byte)(255f * alpha * fade)));
			break;
		}
		}
	}

	private readonly SKPoint[] _arcPoints = new SKPoint[33];

	// An arc along a rounded rectangle's outline, from `start` (0..1 of the way round, clockwise from the
	// top edge) for `sweep` of it, as one polyline with round caps: no paths are built per frame.
	private void DrawRingArc(SKCanvas canvas, SKRect rect, float radius, float start, float sweep)
	{
		radius = Math.Clamp(radius, 0.5f, MathF.Min(rect.Width, rect.Height) / 2f);
		float straightW = rect.Width - 2f * radius;
		float straightH = rect.Height - 2f * radius;
		float corner = MathF.PI * radius / 2f;
		float perimeter = 2f * straightW + 2f * straightH + 4f * corner;
		if (perimeter <= 0.5f)
		{
			return;
		}
		int count = _arcPoints.Length;
		for (int i = 0; i < count; i++)
		{
			float d = (start + sweep * (float)i / (float)(count - 1)) % 1f * perimeter;
			_arcPoints[i] = PointOnRing(rect, radius, straightW, straightH, corner, d);
		}
		canvas.DrawPoints(SKPointMode.Polygon, _arcPoints, _stroke);
	}

	private static SKPoint PointOnRing(SKRect rect, float r, float w, float h, float corner, float d)
	{
		if (d < w)
		{
			return new SKPoint(rect.Left + r + d, rect.Top);
		}
		d -= w;
		if (d < corner)
		{
			float a = d / r - MathF.PI / 2f;
			return new SKPoint(rect.Right - r + r * MathF.Cos(a), rect.Top + r + r * MathF.Sin(a));
		}
		d -= corner;
		if (d < h)
		{
			return new SKPoint(rect.Right, rect.Top + r + d);
		}
		d -= h;
		if (d < corner)
		{
			float a2 = d / r;
			return new SKPoint(rect.Right - r + r * MathF.Cos(a2), rect.Bottom - r + r * MathF.Sin(a2));
		}
		d -= corner;
		if (d < w)
		{
			return new SKPoint(rect.Right - r - d, rect.Bottom);
		}
		d -= w;
		if (d < corner)
		{
			float a3 = d / r + MathF.PI / 2f;
			return new SKPoint(rect.Left + r + r * MathF.Cos(a3), rect.Bottom - r + r * MathF.Sin(a3));
		}
		d -= corner;
		if (d < h)
		{
			return new SKPoint(rect.Left, rect.Bottom - r - d);
		}
		d -= h;
		float a4 = MathF.Min(d, corner) / r + MathF.PI;
		return new SKPoint(rect.Left + r + r * MathF.Cos(a4), rect.Top + r + r * MathF.Sin(a4));
	}

	private SKPathMeasure RingMeasure(SKRoundRect ring)
	{
		(float, float, float) key = (ring.Rect.Width, ring.Rect.Height, ring.GetRadii(SKRoundRectCorner.UpperLeft).X);
		if (_rings.TryGetValue(key, out (SKPath, SKPathMeasure) value))
		{
			return value.Item2;
		}
		if (_rings.Count >= 8)
		{
			ForgetRings();
		}
		_ringSegment.Reset();
		_ringSegment.AddRoundRect(SKRect.Create(0f, 0f, key.Item1, key.Item2), key.Item3);
		SKPath sKPath = _ringSegment.Detach();
		SKPathMeasure sKPathMeasure = new SKPathMeasure(sKPath);
		_rings[key] = (sKPath, sKPathMeasure);
		return sKPathMeasure;
	}

	private void ForgetRings()
	{
		foreach (var value in _rings.Values)
		{
			var (sKPath, _) = value;
			value.Measure.Dispose();
			sKPath.Dispose();
		}
		_rings.Clear();
	}

	private void DrawRingSegment(SKCanvas canvas, SKPathMeasure measure, float from, float to, float length, SKColor color)
	{
		_ringSegment.Reset();
		if (from < 0f)
		{
			measure.GetSegment(length + from, length, _ringSegment, startWithMoveTo: true);
			measure.GetSegment(0f, to, _ringSegment, startWithMoveTo: true);
		}
		else
		{
			measure.GetSegment(from, to, _ringSegment, startWithMoveTo: true);
		}
		using SKPath path = _ringSegment.Detach();
		_stroke.Color = color;
		canvas.DrawPath(path, _stroke);
	}

	private void DrawAgentMark(SKCanvas canvas, AgentKind agent, float cx, float cy, SKColor tint, float alpha, float scale, string label = "")
	{
		SKColor color = tint.WithAlpha((byte)((float)(int)tint.Alpha * alpha));
		switch (agent)
		{
		case AgentKind.Claude:
		{
			_stroke.StrokeWidth = 2f * scale;
			_stroke.Color = color;
			for (int i = 0; i < 6; i++)
			{
				float x = (float)i * (float)Math.PI / 6f * 2f + (float)Math.PI / 12f;
				canvas.DrawLine(cx, cy, cx + MathF.Cos(x) * 7f * scale, cy + MathF.Sin(x) * 7f * scale, _stroke);
			}
			break;
		}
		case AgentKind.Codex:
			Lucide.Draw(canvas, LucideIcon.Terminal, cx, cy, 15f * scale, color);
			break;
		case AgentKind.Antigravity:
			Lucide.Draw(canvas, LucideIcon.Rocket, cx, cy, 14f * scale, color);
			break;
		case AgentKind.Custom:
		{
			_text.Color = color;
			string text = ((label.Length > 0) ? StringInfo.GetNextTextElement(label).ToUpperInvariant() : "?");
			canvas.Save();
			canvas.Scale(scale, scale, cx, cy);
			Text(canvas, text, cx, cy + 5f, SKTextAlign.Center, _subtitleFont, _text);
			canvas.Restore();
			break;
		}
		default:
			Lucide.Draw(canvas, LucideIcon.Zap, cx, cy, 14f * scale, color, filled: true);
			break;
		}
	}

	private void DrawAgentSession(SKCanvas canvas, SKRect island, SKRect area, AgentSession session, AgentsPanelState agents, float alpha)
	{
		AgentSummary summary = agents.Summary;
		float top = area.Top;
		SKColor tint = AgentTint(session);
		Lucide.Draw(canvas, LucideIcon.ChevronLeft, area.Left + 6f, top + 13f, 16f, Paper.WithAlpha((byte)(204f * alpha)));
		AddHit(IslandHit.AgentBack, SKRect.Create(area.Left - 6f, top - 2f, 26f, 30f));
		SKRect box = SKRect.Create(area.Left + 22f, top + 1f, 24f, 24f);
		DrawAgentAvatar(canvas, box, session, finished: false, alpha, badge: false, agents.Now);
		float right = area.Right;
		string text = AgentClock(agents.Now - session.Since);
		_text.Color = Secondary(140, alpha);
		Text(canvas, text, right, top + 10f, SKTextAlign.Right, _monoFont, _text);
		float num = Measure(_monoFont, text);
		if ((object)summary != null && summary.TodoTotal > 0)
		{
			AgentSummary agentSummary = summary;
			num = MathF.Max(num, DrawTodoProgress(canvas, right, top + 22f, agentSummary.TodoDone, agentSummary.TodoTotal, tint, alpha));
		}
		float num2 = box.Right + 10f;
		string text2 = summary?.Name;
		object obj;
		if (text2 == null || text2.Length <= 0)
		{
			string text3 = agents.NameOf(session);
			obj = ((text3 != null && text3.Length > 0) ? text3 : ((session.Project.Length > 0) ? session.Project : AgentName(session)));
		}
		else
		{
			obj = text2;
		}
		string text4 = (string)obj;
		_text.Color = Paper.WithAlpha((byte)(242f * alpha));
		Text(canvas, Ellipsize(text4, _subtitleFont, right - num - 12f - num2), num2, top + 11f, SKTextAlign.Left, _subtitleFont, _text);
		(LucideIcon Icon, string Line, SKColor Ink) tuple = AgentLine(session, finished: false, tint, alpha);
		LucideIcon item = tuple.Icon;
		string item2 = tuple.Line;
		SKColor item3 = tuple.Ink;
		string text5 = ((session.Project.Length > 0) ? ("  ·  " + session.Project) : "");
		Lucide.Draw(canvas, item, num2 + 5f, top + 21.5f, 10.5f, item3);
		float num3 = right - num - 12f - (num2 + 15f);
		string text6 = Ellipsize(item2, _clockFont, num3);
		_text.Color = item3;
		Text(canvas, text6, num2 + 15f, top + 25.5f, SKTextAlign.Left, _clockFont, _text);
		float num4 = num3 - Measure(_clockFont, text6);
		if (text5.Length > 0 && num4 > 30f)
		{
			_text.Color = Secondary(115, alpha);
			Text(canvas, Ellipsize(text5, _clockFont, num4), num2 + 15f + Measure(_clockFont, text6), top + 25.5f, SKTextAlign.Left, _clockFont, _text);
		}
		float num5 = top + 38f;
		float num6 = island.Bottom - 46f;
		IReadOnlyList<AgentStep> readOnlyList = summary?.Steps ?? Array.Empty<AgentStep>();
		float num7 = ((readOnlyList.Count > 0) ? (area.Left + MathF.Round(area.Width * 0.6f)) : area.Right);
		float num8 = num5;
		string text7 = summary?.Prompt;
		if (text7 != null && text7.Length > 0)
		{
			string text8 = Loc.T("You");
			SKRect rect = SKRect.Create(area.Left, num8, num7 - area.Left, 20f);
			_fill.Color = SKColors.White.WithAlpha((byte)(16f * alpha));
			canvas.DrawRoundRect(rect, Round(10f), _fill);
			_text.Color = Secondary(128, alpha);
			Text(canvas, text8, rect.Left + 9f, rect.MidY + 4f, SKTextAlign.Left, _monoFont, _text);
			float num9 = rect.Left + 9f + Measure(_monoFont, text8) + 7f;
			_text.Color = Secondary(184, alpha);
			Text(canvas, Ellipsize(text7, _clockFont, rect.Right - 9f - num9), num9, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
			num8 = rect.Bottom + 7f;
		}
		string text9 = summary?.Reply;
		string text10;
		if (text9 != null && text9.Length > 0)
		{
			text10 = text9;
		}
		else
		{
			string text11;
			if ((object)summary == null && session.Transcript.Length == 0)
			{
				text11 = Loc.T("Its messages are not saved, so there is nothing to show.");
			}
			else
			{
				AgentState state = session.State;
				bool flag = (uint)(state - 1) <= 1u;
				text11 = (flag ? AgentStateText(session) : (((object)summary == null) ? "" : Loc.T("Nothing said yet in this conversation.")));
			}
			text10 = text11;
		}
		string text12 = text10;
		string text13 = ((readOnlyList.Count == 0) ? ActivityLine(summary?.Activity) : "");
		float num10 = num6 - ((text13.Length > 0) ? 14f : 0f);
		IReadOnlyList<string> readOnlyList2 = WrapLines(text12, _clockFont, num7 - area.Left - 2f, Math.Max(1, (int)((num10 - num8) / 15f)));
		_text.Color = (((object)summary != null && summary.Reply.Length > 0) ? Paper.WithAlpha((byte)(230f * alpha)) : Secondary(153, alpha));
		foreach (string item4 in readOnlyList2)
		{
			num8 += 12f;
			Text(canvas, item4, area.Left + 1f, num8, SKTextAlign.Left, _clockFont, _text);
			num8 += 3f;
		}
		if (text13.Length > 0)
		{
			_text.Color = Secondary(128, alpha);
			Text(canvas, Ellipsize(text13, _monoFont, area.Width), area.Left, num6, SKTextAlign.Left, _monoFont, _text);
		}
		if (readOnlyList.Count > 0)
		{
			DrawAgentSteps(canvas, new SKRect(num7 + 14f, num5, area.Right, num6), readOnlyList, session.State == AgentState.Working, tint, alpha);
		}
		DrawAgentControls(canvas, island, area, session, agents.CanType, agents.HostApp, alpha);
	}

	private float DrawTodoProgress(SKCanvas canvas, float right, float cy, int done, int total, SKColor tint, float alpha)
	{
		string text = $"{done}/{total}";
		_text.Color = Secondary(166, alpha);
		Text(canvas, text, right, cy + 4f, SKTextAlign.Right, _monoFont, _text);
		SKRect rect = SKRect.Create(right - Measure(_monoFont, text) - 6f - 30f, cy - 1.5f, 30f, 3f);
		_fill.Color = SKColors.White.WithAlpha((byte)(28f * alpha));
		canvas.DrawRoundRect(rect, 1.5f, _fill);
		_fill.Color = tint.WithAlpha((byte)(255f * alpha));
		canvas.DrawRoundRect(new SKRect(rect.Left, rect.Top, rect.Left + 30f * (float)done / (float)Math.Max(1, total), rect.Bottom), 1.5f, _fill);
		return Measure(_monoFont, text) + 6f + 30f;
	}

	private void DrawAgentSteps(SKCanvas canvas, SKRect column, IReadOnlyList<AgentStep> steps, bool working, SKColor tint, float alpha)
	{
		int num = Math.Max(1, (int)((column.Height + 2f) / 15f));
		List<AgentStep> list = steps.Skip(Math.Max(0, steps.Count - num)).ToList();
		float num2 = column.Left + 6f;
		float num3 = column.Top + 7.5f;
		float num4 = num3 + (float)(list.Count - 1) * 15f;
		if (list.Count > 1)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)(24f * alpha));
			canvas.DrawRect(SKRect.Create(num2 - 0.5f, num3, 1f, num4 - num3), _fill);
		}
		for (int i = 0; i < list.Count; i++)
		{
			AgentStep agentStep = list[i];
			bool flag = i == list.Count - 1;
			float num5 = num3 + (float)i * 15f;
			float num6 = (flag ? 1f : (0.45f + 0.4f * (float)i / (float)Math.Max(1, list.Count - 1)));
			_fill.Color = Mix(Theme.Pill, SKColors.White, 0.05f).WithAlpha((byte)(255f * alpha));
			canvas.DrawCircle(num2, num5, 6.5f, _fill);
			float num7 = ((flag && working && !ReduceMotion) ? (0.6f + 0.4f * (0.5f + 0.5f * MathF.Sin((float)_frameSeconds * 5f))) : 1f);
			SKColor color = (flag ? Mix(tint, SKColors.White, 0.35f).WithAlpha((byte)(255f * alpha * num7)) : Paper.WithAlpha((byte)(176f * num6 * alpha)));
			Lucide.Draw(canvas, StepIcon(agentStep.Kind), num2, num5, 10f, color);
			_text.Color = (flag ? Paper.WithAlpha((byte)(240f * alpha)) : Secondary((byte)(192f * num6), alpha));
			string text = ((agentStep.Target.Length > 0) ? agentStep.Target : StepWord(agentStep.Kind));
			Text(canvas, Ellipsize(text, _clockFont, column.Right - (num2 + 11f)), num2 + 11f, num5 + 4f, SKTextAlign.Left, flag ? _clockFont : _clockFont, _text);
		}
		if (working && !ReduceMotion)
		{
			KeepLive();
		}
	}

	private void DrawAgentControls(SKCanvas canvas, SKRect island, SKRect area, AgentSession session, bool? canType, string hostApp, float alpha)
	{
		bool flag = session.State == AgentState.Waiting;
		List<(LucideIcon, string, IslandHit, bool)> list = new List<(LucideIcon, string, IslandHit, bool)>();
		if (canType != false)
		{
			if (!flag)
			{
				list.Add((LucideIcon.Reply, Loc.T("Reply"), IslandHit.AgentReply, true));
			}
			bool flag2 = AgentKeystrokes.CanStop(session.Agent);
			if (flag2)
			{
				AgentState state = session.State;
				bool flag3 = (((uint)(state - 1) <= 1u || state == AgentState.Unknown) ? true : false);
				flag2 = flag3;
			}
			if (flag2)
			{
				list.Add((LucideIcon.Square, Loc.T("Stop"), IslandHit.AgentStop, false));
			}
			if (!flag && AgentKeystrokes.NewConversationCommand(session.Agent) != null)
			{
				list.Add((LucideIcon.SquarePen, Loc.T("New chat"), IslandHit.AgentNew, false));
			}
		}
		if (session.Pid.HasValue)
		{
			if (canType == false)
			{
				list.Add((LucideIcon.ExternalLink, (hostApp.Length > 0) ? Loc.T("Open {0}", hostApp) : Loc.T("Open its window"), IslandHit.AgentTerminal, true));
			}
			else
			{
				list.Add((LucideIcon.Terminal, Loc.T("Terminal"), IslandHit.AgentTerminal, flag));
			}
		}
		float[] array = list.Select<(LucideIcon, string, IslandHit, bool), float>(((LucideIcon Icon, string Label, IslandHit Hit, bool Primary) b) => 32f + Measure(_clockFont, b.Label) + 12f).ToArray();
		string text = ((canType != false && flag) ? Loc.T("Answer it in its terminal.") : "");
		float num = ((text.Length > 0) ? MathF.Min(Measure(_clockFont, text), area.Width - array.Sum() - 16f) : 0f);
		float num2 = array.Sum() + 8f * (float)Math.Max(0, list.Count - 1) + ((num > 0f) ? (num + 14f) : 0f);
		float num3 = area.MidX - num2 / 2f;
		float num4 = island.Bottom - 12f - 26f;
		if (num > 0f)
		{
			_text.Color = Secondary(128, alpha);
			Text(canvas, Ellipsize(text, _clockFont, num), num3, num4 + 13f + 4f, SKTextAlign.Left, _clockFont, _text);
			num3 += num + 14f;
		}
		float num5 = ((!canType.HasValue) ? 0.5f : 1f);
		for (int i = 0; i < list.Count; i++)
		{
			(LucideIcon, string, IslandHit, bool) tuple = list[i];
			LucideIcon item = tuple.Item1;
			string item2 = tuple.Item2;
			IslandHit item3 = tuple.Item3;
			bool item4 = tuple.Item4;
			SKRect rect = SKRect.Create(num3, num4, array[i], 26f);
			if (item4)
			{
				_fill.Color = Paper.WithAlpha((byte)(255f * alpha * num5));
				canvas.DrawRoundRect(rect, Round(13f), _fill);
			}
			else
			{
				DrawHairline(canvas, rect, 13f, alpha * num5);
			}
			SKColor color = (item4 ? Ink : Paper).WithAlpha((byte)((float)(item4 ? 255 : 230) * alpha * num5));
			Lucide.Draw(canvas, item, rect.Left + 12f + 7f, rect.MidY, 14f, color);
			_text.Color = color;
			Text(canvas, item2, rect.Left + 12f + 14f + 6f, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
			if (canType.HasValue || item3 == IslandHit.AgentTerminal)
			{
				AddHit(item3, rect);
			}
			num3 += array[i] + 8f;
		}
	}

	private static string ActivityLine(AgentActivity? activity)
	{
		if ((object)activity == null || activity.IsEmpty)
		{
			return "";
		}
		List<string> list = new List<string>();
		int count = activity.EditedFiles.Count;
		if (count > 0)
		{
			list.Add((count <= 2) ? Loc.T("Edited {0}", string.Join(", ", activity.EditedFiles)) : Loc.T("Edited {0} files", count));
		}
		if (activity.Commands > 0)
		{
			list.Add(Loc.Plural(activity.Commands, "1 command", "{0} commands"));
		}
		if (activity.Reads > 0)
		{
			list.Add(Loc.Plural(activity.Reads, "1 file read", "{0} files read"));
		}
		if (activity.Searches > 0)
		{
			list.Add(Loc.Plural(activity.Searches, "1 search", "{0} searches"));
		}
		if (activity.WebLookups > 0)
		{
			list.Add(Loc.Plural(activity.WebLookups, "1 web lookup", "{0} web lookups"));
		}
		return string.Join(" · ", list);
	}

	private IReadOnlyList<string> WrapLines(string text, SKFont font, float width, int maxLines)
	{
		(string, SKFont, int, int) key = (text, font, (int)width, maxLines);
		if (_wrappedLines.TryGetValue(key, out string[] value))
		{
			return value;
		}
		string[] array = WrapLinesCore(text, font, width, maxLines);
		if (_wrappedLines.Count >= 64)
		{
			_wrappedLines.Clear();
		}
		_wrappedLines[key] = array;
		return array;
	}

	private string[] WrapLinesCore(string text, SKFont font, float width, int maxLines)
	{
		List<string> list = new List<string>();
		string text2 = text.Trim();
		while (text2.Length > 0 && list.Count < maxLines)
		{
			if (list.Count == maxLines - 1 || Measure(font, text2) <= width)
			{
				list.Add(Ellipsize(text2, font, width));
				break;
			}
			int num = 1;
			int num2 = text2.Length;
			while (num < num2)
			{
				int num3 = (num + num2 + 1) / 2;
				if (Measure(font, text2.Substring(0, num3)) <= width)
				{
					num = num3;
				}
				else
				{
					num2 = num3 - 1;
				}
			}
			int num4 = num;
			int num5 = text2.LastIndexOf(' ', Math.Min(num4, text2.Length - 1));
			if (num5 > num4 / 2)
			{
				num4 = num5;
			}
			if (num4 > 1 && char.IsHighSurrogate(text2[num4 - 1]))
			{
				num4--;
			}
			list.Add(text2.Substring(0, num4).TrimEnd());
			text2 = text2.Substring(num4).TrimStart();
		}
		return list.ToArray();
	}

	internal static string AgentClock(TimeSpan span)
	{
		if (span < TimeSpan.Zero)
		{
			span = TimeSpan.Zero;
		}
		if (!(span.TotalSeconds < 60.0))
		{
			if (!(span.TotalMinutes < 60.0))
			{
				return Loc.T("{0}h {1}m", (int)span.TotalHours, span.Minutes);
			}
			return Loc.T("{0}m", (int)span.TotalMinutes);
		}
		return Loc.T("{0}s", (int)span.TotalSeconds);
	}

	private void DrawCall(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		SKRect sKRect = new SKRect(island.Left + 16f, island.Top + 28f, island.Right - 16f, island.Bottom - 12f);
		CallState call = panels.Call;
		SKPoint? layoutPointer = LayoutPointer;
		_micShown = EaseMeter(_micShown, call.Muted ? 0f : call.MicLevel);
		_speakerShown = EaseMeter(_speakerShown, call.SpeakerLevel);
		if (call.InCall || call.MicTest || call.MicLevel > 0.003f || call.SpeakerLevel > 0.003f || _micShown > 0.003f || _speakerShown > 0.003f)
		{
			KeepLive();
		}
		SKRect stage = new SKRect(sKRect.Left, sKRect.Top, sKRect.Left + 128f, sKRect.Bottom);
		if (panels.CallPreview)
		{
			DrawCallPreview(canvas, stage, call, alpha, panels, layoutPointer);
		}
		else
		{
			DrawMicOrb(canvas, stage, call, alpha, layoutPointer);
		}
		float num = stage.Right + 14f;
		if (panels.Picker.Kind != 0)
		{
			DrawDevicePicker(canvas, new SKRect(num, sKRect.Top, sKRect.Right, sKRect.Bottom), panels.Picker, alpha);
			return;
		}
		SKRect column = new SKRect(num, sKRect.Top, sKRect.Right, sKRect.Bottom);
		if (call.InCall)
		{
			DrawCallHeadline(canvas, column, call, alpha);
		}
		else
		{
			(CalendarEvent, int)? tuple = NextMeeting(panels.Events);
			if (tuple.HasValue)
			{
				var (meeting, index) = tuple.GetValueOrDefault();
				DrawNextMeeting(canvas, column, meeting, index, alpha, layoutPointer);
			}
			else
			{
				_text.Color = Paper.WithAlpha((byte)(240f * alpha));
				Text(canvas, Loc.T("Ready for calls"), num, sKRect.Top + 14f, SKTextAlign.Left, _subtitleFont, _text);
				_text.Color = Secondary(153, alpha);
				string hint = Loc.T("Test your mic and speaker before you join.");
				string shortHint = Loc.T("Test your mic and speaker.");
				if (Measure(_clockFont, hint) > column.Width)
				{
					// Never a cut-off sentence: the short form, or nothing.
					hint = ((shortHint != "Test your mic and speaker." || Loc.Current.Code == "en") ? shortHint : "");
				}
				Text(canvas, Ellipsize(hint, _clockFont, column.Width), num, sKRect.Top + 31f, SKTextAlign.Left, _clockFont, _text);
			}
		}
		SKRect row = SKRect.Create(num, sKRect.Top + 44f, column.Width, 27f);
		DrawSoundRow(canvas, row, LucideIcon.Headphones, (panels.OutputName.Length > 0) ? panels.OutputName : Loc.T("Speaker"), _speakerShown, WorkingCyan, IslandHit.CallOutput, IslandHit.CallTestSound, Loc.T("Test"), testing: false, alpha, layoutPointer);
		SKRect row2 = SKRect.Create(num, row.Bottom + 6f, column.Width, 27f);
		DrawSoundRow(canvas, row2, call.Muted ? LucideIcon.MicOff : LucideIcon.Mic, (panels.InputName.Length > 0) ? panels.InputName : Loc.T("Microphone"), _micShown, ChargeGreen, IslandHit.CallInput, IslandHit.CallTestMic, call.MicTest ? Loc.T("Listening") : Loc.T("Test"), call.MicTest, alpha, layoutPointer);
		float num2 = sKRect.Bottom - 13f;
		DrawQuietButton(canvas, num - 4f, num2, panels.CallPreview ? Loc.T("Camera on") : Loc.T("Check camera"), LucideIcon.Camera, panels.CallPreview, IslandHit.CallPreview, alpha, layoutPointer);
		if (call.MicTest)
		{
			_text.Color = Secondary(153, alpha);
			Text(canvas, Loc.T("Say something"), sKRect.Right, num2 + 4f, SKTextAlign.Right, _clockFont, _text);
		}
	}

	private float EaseMeter(float shown, float level)
	{
		level = Math.Clamp(level, 0f, 1f);
		if (ReduceMotion)
		{
			return level;
		}
		if (!(level > shown))
		{
			return MathF.Max(level, shown - _frameDt * 1.6f);
		}
		return shown + (level - shown) * MathF.Min(1f, _frameDt * 30f);
	}

	private void DrawMicOrb(SKCanvas canvas, SKRect stage, CallState call, float alpha, SKPoint? pointer)
	{
		SKPoint c = new SKPoint(stage.MidX, stage.Top + 50f);
		SKRect rect = SKRect.Create(c.X - 32f - 6f, c.Y - 32f - 6f, 76f, 76f);
		float num = HoverK(IslandHit.MicToggle, Over(pointer, rect));
		float num2 = PressK(IslandHit.MicToggle, Pressed(IslandHit.MicToggle, pointer, rect));
		float num3 = MathF.Sqrt(_micShown);
		if (!call.Muted && num3 > 0.02f)
		{
			for (int num4 = 2; num4 >= 0; num4--)
			{
				float radius = 36f + (float)(num4 + 1) * 6f * num3;
				_fill.Color = ChargeGreen.WithAlpha((byte)((float)(48 - num4 * 12) * num3 * alpha));
				canvas.DrawCircle(c, radius, _fill);
			}
		}
		float num5 = 32f * (1f + 0.04f * num - 0.06f * num2);
		_fill.Color = (call.Muted ? MutedRed.WithAlpha((byte)(255f * alpha)) : SKColors.White.WithAlpha((byte)((24f + 16f * num) * alpha)));
		canvas.DrawCircle(c, num5, _fill);
		if (!call.Muted && num3 > 0.02f)
		{
			_stroke.StrokeWidth = 2f;
			_stroke.Color = ChargeGreen.WithAlpha((byte)(255f * MathF.Min(1f, num3 * 1.5f) * alpha));
			canvas.DrawCircle(c, num5 - 1f, _stroke);
		}
		Lucide.Draw(canvas, call.Muted ? LucideIcon.MicOff : LucideIcon.Mic, c.X, c.Y, 26f, Paper.WithAlpha((byte)(255f * alpha)));
		AddHit(IslandHit.MicToggle, rect);
		SKColor sKColor2;
		string text2;
		if (!call.Muted)
		{
			if (!(num3 > 0.15f))
			{
				string text = Loc.T("Mic on");
				SKColor sKColor = Paper.WithAlpha(192);
				sKColor2 = sKColor;
				text2 = text;
			}
			else
			{
				string text3 = Loc.T("Hearing you");
				SKColor sKColor = ChargeGreen;
				sKColor2 = sKColor;
				text2 = text3;
			}
		}
		else
		{
			string text4 = Loc.T("Muted");
			SKColor sKColor = MutedRed;
			sKColor2 = sKColor;
			text2 = text4;
		}
		_text.Color = sKColor2.WithAlpha((byte)((float)(int)sKColor2.Alpha * alpha));
		Text(canvas, text2, c.X, stage.Top + 102f, SKTextAlign.Center, _clockFont, _text);
		_text.Color = Secondary(115, alpha);
		string[] array = Wrap(call.Muted ? Loc.T("Click to talk") : Loc.T("Click to mute"), _clockFont, stage.Width - 6f, 3);
		for (int i = 0; i < array.Length; i++)
		{
			Text(canvas, array[i], c.X, stage.Top + 116f + (float)i * 13f, SKTextAlign.Center, _clockFont, _text);
		}
	}

	private void DrawCallPreview(SKCanvas canvas, SKRect stage, CallState call, float alpha, PanelContent panels, SKPoint? pointer)
	{
		float height = MathF.Round(stage.Width * 9f / 16f);
		SKRect sKRect = SKRect.Create(stage.Left, stage.Top + 8f, stage.Width, height);
		DrawMirror(canvas, sKRect, alpha, panels, wanted: true);
		AddHit(IslandHit.CallPreview, sKRect);
		string text = (call.Muted ? Loc.T("Muted") : Loc.T("Mute"));
		float num = Measure(_clockFont, text) + 40f;
		DrawCallButton(canvas, stage.MidX - num / 2f, sKRect.Bottom + 24f, call.Muted ? LucideIcon.MicOff : LucideIcon.Mic, text, call.Muted ? new SKColor?(MutedRed) : ((SKColor?)null), IslandHit.MicToggle, alpha, pointer);
	}

	private void DrawCallHeadline(SKCanvas canvas, SKRect column, CallState call, float alpha)
	{
		byte alpha2 = (byte)(255f * alpha);
		string text = FormatElapsed(call.Elapsed);
		_text.Color = Paper.WithAlpha(alpha2);
		Text(canvas, text, column.Left, column.Top + 20f, SKTextAlign.Left, _bigMonoFont, _text);
		// Plain words, no chips: a steady 6-dip dot with "Live" (or "Muted"), then what is on.
		string text2 = (call.Muted ? Loc.T("Muted") : Loc.T("Live"));
		float liveLeft = column.Left + Measure(_bigMonoFont, text) + 12f;
		SKColor sKColor = (call.Muted ? MutedRed : ChargeGreen);
		_fill.Color = sKColor.WithAlpha(alpha2);
		canvas.DrawCircle(liveLeft + 3f, column.Top + 11f, 3f, _fill);
		_text.Color = sKColor.WithAlpha(alpha2);
		Text(canvas, text2, liveLeft + 11f, column.Top + 15f, SKTextAlign.Left, _clockFont, _text);
		float num2 = column.Left;
		(bool, LucideIcon, string)[] array = new(bool, LucideIcon, string)[2]
		{
			(call.CameraOn, LucideIcon.Camera, Loc.T("Camera on")),
			(call.Sharing, LucideIcon.Monitor, Loc.T("Sharing"))
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (flag, icon, text3) = array[i];
			if (flag)
			{
				Lucide.Draw(canvas, icon, num2 + 6f, column.Top + 32f, 12f, Secondary(200, alpha));
				_text.Color = Secondary(200, alpha);
				Text(canvas, text3, num2 + 16f, column.Top + 36f, SKTextAlign.Left, _clockFont, _text);
				num2 += 16f + Measure(_clockFont, text3) + 12f;
			}
		}
		string text4 = ((call.Meeting.Length > 0) ? call.Meeting : ((call.App.Length > 0) ? Loc.T("In {0}", call.App) : ""));
		if (text4.Length > 0 && column.Right - num2 > 30f)
		{
			_text.Color = Secondary(160, alpha);
			Text(canvas, Ellipsize(text4, _clockFont, column.Right - num2), num2, column.Top + 36f, SKTextAlign.Left, _clockFont, _text);
		}
	}

	private static (CalendarEvent Meeting, int Index)? NextMeeting(IReadOnlyList<CalendarEvent> events)
	{
		DateTimeOffset now = DateTimeOffset.Now;
		for (int i = 0; i < events.Count; i++)
		{
			CalendarEvent calendarEvent = events[i];
			if (!calendarEvent.AllDay && calendarEvent.End > now && calendarEvent.Start - now < TimeSpan.FromHours(12))
			{
				return (calendarEvent, i);
			}
		}
		return null;
	}

	private void DrawNextMeeting(SKCanvas canvas, SKRect column, CalendarEvent meeting, int index, float alpha, SKPoint? pointer)
	{
		DateTimeOffset now = DateTimeOffset.Now;
		float num = column.Right;
		string text = ((meeting.Link.Length > 0) ? MeetingLinks.ServiceOf(meeting.Link) : null);
		if (meeting.Link.Length > 0)
		{
			string text2 = Loc.T("Join");
			SKRect rect = SKRect.Create(num - Measure(_clockFont, text2) - 34f, column.Top + 4f, Measure(_clockFont, text2) + 34f, 28f);
			float num2 = HoverK(IslandHit.CallJoin, Over(pointer, rect));
			float num3 = PressK(IslandHit.CallJoin, Pressed(IslandHit.CallJoin, pointer, rect));
			canvas.Save();
			float num4 = 1f - 0.06f * num3;
			canvas.Scale(num4, num4, rect.MidX, rect.MidY);
			// The card's one primary action, in the accent like every other primary button.
			_fill.Color = Mix(Accent, SKColors.White, 0.1f * num2).WithAlpha((byte)(255f * alpha));
			canvas.DrawRoundRect(rect, Round(14f), _fill);
			Lucide.Draw(canvas, LucideIcon.Video, rect.Left + 15f, rect.MidY, 13f, Theme.OnAccent.WithAlpha((byte)(255f * alpha)));
			_text.Color = Theme.OnAccent.WithAlpha((byte)(255f * alpha));
			Text(canvas, text2, rect.Left + 26f, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
			canvas.Restore();
			AddHit(IslandHit.CallJoin, rect, index);
			num = rect.Left - 8f;
		}
		_text.Color = Paper.WithAlpha((byte)(240f * alpha));
		Text(canvas, Ellipsize(meeting.Title, _subtitleFont, num - column.Left), column.Left, column.Top + 14f, SKTextAlign.Left, _subtitleFont, _text);
		bool flag = meeting.Start <= now;
		TimeSpan timeSpan = meeting.Start - now;
		string text3 = (flag ? Loc.T("Now") : ((timeSpan < TimeSpan.FromMinutes(1L)) ? Loc.T("Starting") : ((timeSpan < TimeSpan.FromHours(1)) ? Loc.T("in {0} min", (int)Math.Ceiling(timeSpan.TotalMinutes)) : ClockFormat.Time(meeting.Start.ToLocalTime()))));
		bool flag2 = flag || timeSpan < TimeSpan.FromMinutes(5L);
		Lucide.Draw(canvas, LucideIcon.Calendar, column.Left + 5f, column.Top + 27f, 10f, (flag2 ? ChargeGreen : Paper.WithAlpha(144)).WithAlpha((byte)(255f * alpha)));
		string text4 = ((text == null) ? text3 : (text3 + "  ·  " + text));
		_text.Color = (flag2 ? ChargeGreen.WithAlpha((byte)(255f * alpha)) : Secondary(153, alpha));
		Text(canvas, Ellipsize(text4, _clockFont, num - column.Left - 15f), column.Left + 15f, column.Top + 31f, SKTextAlign.Left, _clockFont, _text);
	}

	// A quiet pop-up for the device (its fill is no longer a level meter: a 2-dip line along its foot
	// is) and a quiet text button to test it.
	private void DrawSoundRow(SKCanvas canvas, SKRect row, LucideIcon icon, string name, float level, SKColor tint, IslandHit pick, IslandHit test, string testLabel, bool testing, float alpha, SKPoint? pointer)
	{
		float width = Measure(_clockFont, testLabel) + 20f;
		DrawPopUp(canvas, new SKRect(row.Left, row.Top, row.Right - width - 4f, row.Bottom), icon, name, level, tint, pick, alpha, pointer);
		DrawQuietButton(canvas, row.Right - width, row.MidY, testLabel, null, testing, test, alpha, pointer);
	}

	private float DrawCallButton(SKCanvas canvas, float left, float cy, LucideIcon icon, string label, SKColor? lit, IslandHit hit, float alpha, SKPoint? pointer)
	{
		SKRect rect = SKRect.Create(left, cy - 14f, Measure(_clockFont, label) + 40f, 28f);
		float num = HoverK(hit, Over(pointer, rect));
		float num2 = PressK(hit, Pressed(hit, pointer, rect));
		canvas.Save();
		float num3 = 1f - 0.07f * num2;
		canvas.Scale(num3, num3, rect.MidX, rect.MidY);
		_fill.Color = lit?.WithAlpha((byte)(255f * alpha)) ?? SKColors.White.WithAlpha((byte)((23f + 23f * num) * alpha));
		canvas.DrawRoundRect(rect, Round(14f), _fill);
		SKColor sKColor;
		if (lit.HasValue)
		{
			SKColor valueOrDefault = lit.GetValueOrDefault();
			if (valueOrDefault == Paper)
			{
				sKColor = Ink;
				goto IL_010f;
			}
		}
		sKColor = Paper;
		goto IL_010f;
		IL_010f:
		SKColor sKColor2 = sKColor;
		Lucide.Draw(canvas, icon, rect.Left + 17f, rect.MidY, 14f, sKColor2.WithAlpha((byte)(255f * alpha)));
		_text.Color = sKColor2.WithAlpha((byte)(255f * alpha));
		Text(canvas, label, rect.Left + 30f, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
		canvas.Restore();
		AddHit(hit, rect);
		return rect.Right;
	}

	private static void DrawTick(SKCanvas canvas, float cx, float cy, SKColor color)
	{
		Lucide.Draw(canvas, LucideIcon.Check, cx, cy, 13f, color);
	}

	private void DrawDevicePicker(SKCanvas canvas, SKRect area, DevicePickerState picker, float alpha)
	{
		byte alpha2 = (byte)(255f * alpha);
		_text.Color = Paper.WithAlpha(alpha2);
		Text(canvas, (picker.Kind == DevicePickerKind.Output) ? Loc.T("Play sound on") : Loc.T("Record from"), area.Left, area.Top + 14f, SKTextAlign.Left, _clockFont, _text);
		string text = Loc.T("Done");
		float num = Measure(_clockFont, text);
		_text.Color = Accent.WithAlpha(alpha2);
		Text(canvas, text, area.Right, area.Top + 14f, SKTextAlign.Right, _clockFont, _text);
		AddHit(IslandHit.DevicePickerClose, SKRect.Create(area.Right - num - 8f, area.Top, num + 12f, 20f));
		float num2 = area.Top + 24f;
		int num3 = Math.Max(1, (int)((area.Bottom - num2) / 22f));
		if (picker.Devices.Count == 0)
		{
			_text.Color = Secondary(255, alpha);
			Text(canvas, Loc.T("No devices found."), area.Left, num2 + 15f, SKTextAlign.Left, _clockFont, _text);
			return;
		}
		int num4 = ((picker.Devices.Count <= num3) ? 1 : 2);
		List<int> list = Enumerable.Range(0, Math.Min(picker.Devices.Count, num3 * num4)).ToList();
		int num5 = picker.Devices.ToList().FindIndex((AudioOutput d) => d.IsDefault);
		if (num5 >= 0 && !list.Contains(num5))
		{
			list[list.Count - 1] = num5;
		}
		float num6 = (area.Width - (float)(num4 - 1) * 6f) / (float)num4;
		for (int i = 0; i < list.Count; i++)
		{
			int index = list[i];
			AudioOutput audioOutput = picker.Devices[index];
			SKRect rect = SKRect.Create(area.Left + (float)(i / num3) * (num6 + 6f), num2 + (float)(i % num3) * 22f, num6, 20f);
			// A menu, not chips: only the chosen device sits on a faint row.
			if (audioOutput.IsDefault)
			{
				_fill.Color = SKColors.White.WithAlpha((byte)(20f * alpha));
				canvas.DrawRoundRect(rect, Round(8f), _fill);
			}
			if (audioOutput.IsDefault)
			{
				DrawTick(canvas, rect.Left + 11f, rect.MidY, Accent.WithAlpha(alpha2));
			}
			_text.Color = (audioOutput.IsDefault ? Paper.WithAlpha(alpha2) : Secondary(255, alpha));
			string text2 = ((audioOutput.Full.Length > 0) ? audioOutput.Full : audioOutput.Name);
			Text(canvas, Ellipsize(text2, _clockFont, rect.Width - 30f), rect.Left + 22f, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
			AddHit(IslandHit.DevicePick, rect, index);
		}
	}

	private void DrawMirror(SKCanvas canvas, SKRect frame, float alpha, PanelContent panels, bool wanted)
	{
		using SKRoundRect rect = new SKRoundRect(frame, Round(12f));
		_fill.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(20f * alpha));
		canvas.DrawRoundRect(rect, _fill);
		SKImage sKImage = (wanted ? ResolveCameraImage(panels.CameraFrame) : ResolveCameraImage(null));
		if (sKImage == null)
		{
			SKRect frame2 = frame;
			string message = (wanted ? (panels.CameraState switch
			{
				CameraState.Denied => Loc.T("Camera access is off in Windows"), 
				CameraState.NoCamera => Loc.T("No camera found"), 
				CameraState.Failed => Loc.T("The camera could not be opened"), 
				_ => Loc.T("Starting the camera…"), 
			}) : Loc.T("Press Preview to see your camera"));
			DrawCameraCaption(canvas, frame2, alpha, message);
			return;
		}
		canvas.Save();
		canvas.ClipRoundRect(rect, SKClipOperation.Intersect, antialias: true);
		float num = Math.Max(frame.Width / (float)sKImage.Width, frame.Height / (float)sKImage.Height);
		float num2 = (float)sKImage.Width * num;
		float num3 = (float)sKImage.Height * num;
		SKRect dest = SKRect.Create(frame.MidX - num2 / 2f, frame.MidY - num3 / 2f, num2, num3);
		canvas.Translate(dest.MidX, dest.MidY);
		canvas.Scale(-1f, 1f);
		canvas.Translate(0f - dest.MidX, 0f - dest.MidY);
		_fill.Color = Paper.WithAlpha((byte)(255f * alpha));
		canvas.DrawImage(sKImage, dest, ArtSampling, _fill);
		canvas.Restore();
		_fill.Color = Paper;
	}

	private static string FormatElapsed(TimeSpan t)
	{
		if (t.TotalHours >= 1.0)
		{
			return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
		}
		return $"{t.Minutes}:{t.Seconds:00}";
	}

	private static string CaptureTitle(CaptureKind kind)
	{
		return kind switch
		{
			CaptureKind.Screenshot => Loc.T("Screenshots"), 
			CaptureKind.Snip => Loc.T("Snips"), 
			_ => Loc.T("Recordings"), 
		};
	}

	private void DrawCaptures(SKCanvas canvas, SKRect island, float alpha, PanelContent panels, IslandModel model, CaptureKind kind)
	{
		SKRect area = new SKRect(island.Left + 16f, island.Top + 28f, island.Right - 16f, island.Bottom - 12f);
		IReadOnlyList<CaptureItem> readOnlyList = panels.Launcher.Captures?.Invoke(kind) ?? Array.Empty<CaptureItem>();
		DrawCaptureHeader(canvas, area, kind, model.CaptureGrid, alpha);
		SKRect body = new SKRect(area.Left, area.Top + 24f + 6f, area.Right, area.Bottom - 38f);
		if (readOnlyList.Count == 0)
		{
			DrawCapturesEmpty(canvas, body, kind, alpha);
		}
		else if (model.CaptureGrid)
		{
			DrawCaptureGrid(canvas, island, body, readOnlyList, panels, model, alpha);
		}
		else
		{
			DrawCarousel(canvas, island, body, readOnlyList, panels, model, alpha);
		}
		DrawCaptureFooter(canvas, area, kind, readOnlyList.Count, model, panels.Launcher, alpha);
	}

	private void DrawCaptureHeader(SKCanvas canvas, SKRect area, CaptureKind kind, bool grid, float alpha)
	{
		float num = area.Top + 12f;
		Lucide.Draw(canvas, LucideIcon.ChevronLeft, area.Left + 7f, num, 16f, Paper.WithAlpha((byte)(204f * alpha)));
		AddHit(IslandHit.CaptureBack, SKRect.Create(area.Left - 6f, area.Top - 2f, 30f, 28f));
		Lucide.Draw(canvas, grid ? LucideIcon.GalleryHorizontal : LucideIcon.LayoutGrid, area.Right - 9f, num, 15f, Paper.WithAlpha((byte)(204f * alpha)));
		AddHit(IslandHit.CaptureGridToggle, SKRect.Create(area.Right - 24f, area.Top - 2f, 30f, 28f));
		CaptureKind[] array = new CaptureKind[3]
		{
			CaptureKind.Screenshot,
			CaptureKind.Snip,
			CaptureKind.Recording
		};
		float[] array2 = array.Select((CaptureKind k) => Measure(_clockFont, CaptureTitle(k)) + 20f).ToArray();
		float num2 = area.MidX - (array2.Sum() + 4f * (float)(array.Length - 1)) / 2f;
		for (int i = 0; i < array.Length; i++)
		{
			SKRect rect = SKRect.Create(num2, num - 11f, array2[i], 22f);
			bool flag = array[i] == kind;
			if (flag)
			{
				_fill.Color = Paper.WithAlpha((byte)(31f * alpha));
				canvas.DrawRoundRect(rect, Round(11f), _fill);
			}
			_text.Color = (flag ? Paper.WithAlpha((byte)(242f * alpha)) : Secondary(140, alpha));
			Text(canvas, CaptureTitle(array[i]), rect.MidX, num + 4f, SKTextAlign.Center, _clockFont, _text);
			AddHit(IslandHit.CaptureTab, rect, (int)array[i]);
			num2 += array2[i] + 4f;
		}
	}

	private void DrawCapturesEmpty(SKCanvas canvas, SKRect body, CaptureKind kind, float alpha)
	{
		Lucide.Draw(canvas, kind switch
		{
			CaptureKind.Screenshot => LucideIcon.Camera, 
			CaptureKind.Snip => LucideIcon.Scissors, 
			_ => LucideIcon.Video, 
		}, body.MidX, body.MidY - 22f, 24f, Paper.WithAlpha((byte)(128f * alpha)));
		_text.Color = Paper.WithAlpha((byte)(204f * alpha));
		Text(canvas, kind switch
		{
			CaptureKind.Screenshot => Loc.T("No screenshots yet"), 
			CaptureKind.Snip => Loc.T("No snips yet"), 
			_ => Loc.T("No recordings yet"), 
		}, body.MidX, body.MidY + 14f, SKTextAlign.Center, _subtitleFont, _text);
	}

	private void DrawCarousel(SKCanvas canvas, SKRect island, SKRect body, IReadOnlyList<CaptureItem> items, PanelContent panels, IslandModel model, float alpha)
	{
		float captureScroll = model.CaptureScroll;
		float num = MathF.Min(212f, body.Width * 0.58f);
		float num2 = MathF.Min(num * 9f / 16f, body.Height - 6f);
		if (num2 < 12f)
		{
			return;
		}
		num = num2 * 16f / 9f;
		float num3 = num * 1.7f;
		canvas.Save();
		canvas.ClipRect(new SKRect(island.Left + 6f, body.Top - 4f, island.Right - 6f, body.Bottom + 4f));
		foreach (int item in CoverFlow.DrawOrder(items.Count, captureScroll))
		{
			CoverFlowPlace coverFlowPlace = CoverFlow.Place((float)item - captureScroll);
			if (!(coverFlowPlace.Alpha <= 0.01f))
			{
				float num4 = body.MidX + coverFlowPlace.X * num;
				float midY = body.MidY;
				float x = coverFlowPlace.Turn * 50f * (float)Math.PI / 180f;
				bool flag = item == model.CaptureFocus;
				canvas.Save();
				canvas.Translate(num4, midY);
				canvas.Concat(new SKMatrix(MathF.Cos(x), 0f, 0f, 0f, 1f, 0f, MathF.Sin(x) / num3, 0f, 1f));
				canvas.Scale(coverFlowPlace.Scale);
				SKRect card = SKRect.Create((0f - num) / 2f, (0f - num2) / 2f, num, num2);
				DrawCaptureCard(canvas, card, items[item], panels, alpha * coverFlowPlace.Alpha, flag && model.CaptureSelected == item, large: true);
				canvas.Restore();
				float num5 = num * coverFlowPlace.Scale * MathF.Max(MathF.Cos(x), 0.45f) / 2f;
				SKRect rect = new SKRect(num4 - num5, midY - num2 * coverFlowPlace.Scale / 2f, num4 + num5, midY + num2 * coverFlowPlace.Scale / 2f);
				AddHit(IslandHit.CaptureCard, rect, item);
				if (flag && model.CaptureSelected == item)
				{
					AddCaptureActions(new SKRect(num4 - num / 2f, midY - num2 / 2f, num4 + num / 2f, midY + num2 / 2f), large: true);
				}
			}
		}
		canvas.Restore();
		int num6 = Math.Clamp(model.CaptureFocus, 0, items.Count - 1);
		if (num6 > 0)
		{
			DrawCaptureArrow(canvas, new SKPoint(body.Left + 14f, body.MidY), LucideIcon.ChevronLeft, IslandHit.CapturePrevious, alpha);
		}
		if (num6 < items.Count - 1)
		{
			DrawCaptureArrow(canvas, new SKPoint(body.Right - 14f, body.MidY), LucideIcon.ChevronRight, IslandHit.CaptureNext, alpha);
		}
	}

	private void DrawCaptureArrow(SKCanvas canvas, SKPoint centre, LucideIcon icon, IslandHit hit, float alpha)
	{
		_fill.Color = SKColors.Black.WithAlpha((byte)(166f * alpha));
		canvas.DrawCircle(centre, 14f, _fill);
		_stroke.StrokeWidth = 1f;
		_stroke.Color = Paper.WithAlpha((byte)(51f * alpha));
		canvas.DrawCircle(centre, 14f, _stroke);
		Lucide.Draw(canvas, icon, centre.X, centre.Y, 16f, Paper.WithAlpha((byte)(242f * alpha)));
		AddHit(hit, SKRect.Create(centre.X - 14f - 4f, centre.Y - 14f - 4f, 36f, 36f));
	}

	private void DrawCaptureGrid(SKCanvas canvas, SKRect island, SKRect body, IReadOnlyList<CaptureItem> items, PanelContent panels, IslandModel model, float alpha)
	{
		float num = (body.Width - 18f) / 4f;
		float num2 = num * 9f / 16f;
		int num3 = (items.Count + 4 - 1) / 4;
		CaptureGridRow = num2 + 6f;
		CaptureGridMax = MathF.Max(0f, (float)num3 * CaptureGridRow - 6f - body.Height);
		float captureGridScroll = model.CaptureGridScroll;
		canvas.Save();
		canvas.ClipRect(body);
		for (int i = 0; i < items.Count; i++)
		{
			float num4 = body.Top + (float)(i / 4) * CaptureGridRow - captureGridScroll;
			if (!(num4 > body.Bottom) && !(num4 + num2 < body.Top))
			{
				SKRect sKRect = SKRect.Create(body.Left + (float)(i % 4) * (num + 6f), num4, num, num2);
				bool flag = model.CaptureSelected == i;
				DrawCaptureCard(canvas, sKRect, items[i], panels, alpha, flag, large: false);
				SKRect rect = SKRect.Intersect(sKRect, body);
				if (!rect.IsEmpty)
				{
					AddHit(IslandHit.CaptureCard, rect, i);
				}
				if (flag && sKRect.Top >= body.Top - 1f && sKRect.Bottom <= body.Bottom + 1f)
				{
					AddCaptureActions(sKRect, large: false);
				}
			}
		}
		canvas.Restore();
		if (CaptureGridMax > 0f)
		{
			float height = body.Height;
			float num5 = MathF.Max(18f, height * body.Height / (body.Height + CaptureGridMax));
			float y = body.Top + (height - num5) * (Math.Clamp(captureGridScroll, 0f, CaptureGridMax) / CaptureGridMax);
			_fill.Color = Paper.WithAlpha((byte)(64f * alpha));
			canvas.DrawRoundRect(SKRect.Create(island.Right - 7f, y, 2f, num5), 1f, _fill);
			if (model.CaptureGridTarget > 0.5f)
			{
				DrawCaptureArrow(canvas, new SKPoint(body.MidX, body.Top + 15f), LucideIcon.ChevronUp, IslandHit.CapturePrevious, alpha);
			}
			if (model.CaptureGridTarget < CaptureGridMax - 0.5f)
			{
				DrawCaptureArrow(canvas, new SKPoint(body.MidX, body.Bottom - 15f), LucideIcon.ChevronDown, IslandHit.CaptureNext, alpha);
			}
		}
	}

	private void DrawCaptureCard(SKCanvas canvas, SKRect card, CaptureItem item, PanelContent panels, float alpha, bool selected, bool large)
	{
		float radius = (large ? 12f : 7f);
		using SKRoundRect rect = new SKRoundRect(card, Round(radius));
		canvas.Save();
		canvas.ClipRoundRect(rect, SKClipOperation.Intersect, antialias: true);
		SKImage sKImage = panels.Launcher.Thumbnail?.Invoke(item.Path);
		if (sKImage != null)
		{
			float num = MathF.Max(card.Width / (float)sKImage.Width, card.Height / (float)sKImage.Height);
			float num2 = card.Width / num;
			float num3 = card.Height / num;
			SKRect source = SKRect.Create(((float)sKImage.Width - num2) / 2f, ((float)sKImage.Height - num3) / 2f, num2, num3);
			using SKPaint paint = new SKPaint
			{
				IsAntialias = true,
				Color = SKColors.White.WithAlpha((byte)(255f * alpha))
			};
			canvas.DrawImage(sKImage, source, card, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), paint);
		}
		else
		{
			_fill.Color = Paper.WithAlpha((byte)(20f * alpha));
			canvas.DrawRect(card, _fill);
			Lucide.Draw(canvas, item.IsVideo ? LucideIcon.Video : LucideIcon.Image, card.MidX, card.MidY, large ? 22f : 14f, Paper.WithAlpha((byte)(96f * alpha)));
		}
		if (item.IsVideo && !selected)
		{
			float num4 = (large ? 15f : 9f);
			_fill.Color = SKColors.Black.WithAlpha((byte)(140f * alpha));
			canvas.DrawCircle(card.MidX, card.MidY, num4, _fill);
			Lucide.Draw(canvas, LucideIcon.Play, card.MidX + num4 * 0.08f, card.MidY, num4 * 0.95f, Paper.WithAlpha((byte)(242f * alpha)));
		}
		if (selected)
		{
			_fill.Color = SKColors.Black.WithAlpha((byte)(158f * alpha));
			canvas.DrawRect(card, _fill);
			DrawCaptureActionFaces(canvas, card, large, alpha);
		}
		canvas.Restore();
		_stroke.StrokeWidth = 1f;
		_stroke.Color = Paper.WithAlpha((byte)((float)(selected ? 153 : 38) * alpha));
		canvas.DrawRoundRect(rect, _stroke);
	}

	[IteratorStateMachine(typeof(_003CCaptureActionRects_003Ed__106))]
	private static IEnumerable<SKRect> CaptureActionRects(SKRect card, bool large)
	{
		//yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
		return new _003CCaptureActionRects_003Ed__106(-2)
		{
			_003C_003E3__card = card,
			_003C_003E3__large = large
		};
	}

	private void DrawCaptureActionFaces(SKCanvas canvas, SKRect card, bool large, float alpha)
	{
		int num = 0;
		foreach (SKRect item in CaptureActionRects(card, large))
		{
			var (icon, english, _) = CaptureActions[num++];
			_fill.Color = Paper.WithAlpha((byte)(36f * alpha));
			canvas.DrawRoundRect(item, Round(large ? 10f : (item.Height / 2f)), _fill);
			SKColor color = Paper.WithAlpha((byte)(242f * alpha));
			if (large)
			{
				Lucide.Draw(canvas, icon, item.MidX, item.Top + 16f, 15f, color);
				_text.Color = color;
				Text(canvas, Loc.T(english), item.MidX, item.Bottom - 8f, SKTextAlign.Center, _clockFont, _text);
			}
			else
			{
				Lucide.Draw(canvas, icon, item.MidX, item.MidY, 12f, color);
			}
		}
	}

	private void AddCaptureActions(SKRect card, bool large)
	{
		int num = 0;
		foreach (SKRect item in CaptureActionRects(card, large))
		{
			AddHit(CaptureActions[num++].Hit, item);
		}
	}

	private void DrawCaptureFooter(SKCanvas canvas, SKRect area, CaptureKind kind, int count, IslandModel model, LauncherState launcher, float alpha)
	{
		float num = area.Bottom - 19f + 6f;
		if (count > 0)
		{
			_text.Color = Secondary(128, alpha);
			string text = (model.CaptureGrid ? count.ToString() : $"{Math.Clamp(model.CaptureFocus, 0, count - 1) + 1} / {count}");
			Text(canvas, text, area.Left, num + 4f, SKTextAlign.Left, _monoFont, _text);
		}
		Lucide.Draw(canvas, LucideIcon.Folder, area.Right - 9f, num, 15f, Paper.WithAlpha((byte)(179f * alpha)));
		AddHit(IslandHit.CaptureFolder, SKRect.Create(area.Right - 24f, num - 13f, 30f, 26f), -1);
		bool flag = kind == CaptureKind.Recording && launcher.Recording;
		(LucideIcon item, string item2) = kind switch
		{
			CaptureKind.Screenshot => (LucideIcon.Camera, Loc.T("Take screenshot")), 
			CaptureKind.Snip => (LucideIcon.Scissors, Loc.T("Snip an area")), 
			_ => (LucideIcon.Record, flag ? Loc.T("Stop recording") : Loc.T("Record screen")), 
		};
		bool num2 = kind != CaptureKind.Recording || launcher.RecordingSupported;
		float num3 = 35f + Measure(_clockFont, item2) + 16f;
		SKRect rect = SKRect.Create(area.MidX - num3 / 2f, num - 14f, num3, 28f);
		float num4 = (num2 ? 1f : 0.4f);
		_fill.Color = (flag ? MutedRed : Paper).WithAlpha((byte)(255f * alpha * num4));
		canvas.DrawRoundRect(rect, Round(14f), _fill);
		SKColor color = (flag ? Paper : Ink).WithAlpha((byte)(255f * alpha * num4));
		float num5 = rect.Left + 14f + 7f;
		if (kind == CaptureKind.Recording)
		{
			_fill.Color = (flag ? Paper : MutedRed).WithAlpha((byte)(255f * alpha * num4));
			if (flag)
			{
				canvas.DrawRoundRect(SKRect.Create(num5 - 4.5f, num - 4.5f, 9f, 9f), 2f, _fill);
			}
			else
			{
				canvas.DrawCircle(num5, num, 5f, _fill);
			}
		}
		else
		{
			Lucide.Draw(canvas, item, num5, num, 14f, color);
		}
		_text.Color = color;
		Text(canvas, item2, num5 + 7f + 7f, num + 4f, SKTextAlign.Left, _clockFont, _text);
		if (num2)
		{
			AddHit(IslandHit.CaptureTake, rect);
		}
	}

	private void DrawChatPanel(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		SKRect sKRect = new SKRect(island.Left + 16f, island.Top + 28f, island.Right - 16f, island.Bottom - 12f);
		ChatPanelState chat = panels.Chat;
		SKPoint? layoutPointer = LayoutPointer;
		IReadOnlyList<string> readOnlyList2;
		if (chat.Running)
		{
			if (chat.Status.Count <= 0)
			{
				IReadOnlyList<string> readOnlyList = new global::_003C_003Ez__ReadOnlySingleElementList<string>(Loc.T("Connecting to chat…"));
				readOnlyList2 = readOnlyList;
			}
			else
			{
				readOnlyList2 = chat.Status;
			}
		}
		else
		{
			IReadOnlyList<string> readOnlyList = new global::_003C_003Ez__ReadOnlySingleElementList<string>(Loc.T("Chat overlay is stopped."));
			readOnlyList2 = readOnlyList;
		}
		IReadOnlyList<string> readOnlyList3 = readOnlyList2;
		SKRect rect = new SKRect(sKRect.Left, sKRect.Top, sKRect.Right, sKRect.Bottom - 40f);
		_fill.Color = SKColors.White.WithAlpha((byte)(16f * alpha));
		canvas.DrawRoundRect(rect, Round(16f), _fill);
		SKPoint c = new SKPoint(rect.Left + 28f, rect.MidY);
		if (chat.Running)
		{
			float num = (ReduceMotion ? 0.5f : ((float)(_frameSeconds % 1.6 / 1.6)));
			_fill.Color = MutedRed.WithAlpha((byte)(96f * (1f - num) * alpha));
			canvas.DrawCircle(c, 9f + 9f * num, _fill);
			_fill.Color = MutedRed.WithAlpha((byte)(255f * alpha));
			canvas.DrawCircle(c, 8f, _fill);
			if (!ReduceMotion)
			{
				KeepLive();
			}
		}
		else
		{
			_stroke.StrokeWidth = 1.5f;
			_stroke.Color = Paper.WithAlpha((byte)(85f * alpha));
			canvas.DrawCircle(c, 8f, _stroke);
		}
		float num2 = rect.Left + 50f;
		float num3 = rect.MidY - (float)(Math.Min(readOnlyList3.Count, 3) - 1) * 8.5f + 4f;
		for (int i = 0; i < Math.Min(readOnlyList3.Count, 3); i++)
		{
			_text.Color = ((i == 0) ? Paper.WithAlpha((byte)(240f * alpha)) : Secondary(153, alpha));
			Text(canvas, Ellipsize(readOnlyList3[i], (i == 0) ? _subtitleFont : _clockFont, rect.Right - 12f - num2), num2, num3, SKTextAlign.Left, (i == 0) ? _subtitleFont : _clockFont, _text);
			num3 += 17f;
		}
		float cy = sKRect.Bottom - 14f;
		float left = sKRect.Left;
		if (chat.Running)
		{
			left = DrawPillButton(canvas, left, cy, chat.DrawerOpen ? Loc.T("Hide chat") : Loc.T("Show chat"), LucideIcon.Message, !chat.DrawerOpen && chat.Running, IslandHit.ChatShow, alpha, layoutPointer) + 6f;
		}
		DrawPillButton(canvas, left, cy, chat.Running ? Loc.T("Stop") : Loc.T("Start"), chat.Running ? LucideIcon.Square : LucideIcon.Play, !chat.Running, IslandHit.ChatStop, alpha, layoutPointer);
	}

	private void DrawChatLiveDot(SKCanvas canvas, float cx, float cy, float size, float alpha)
	{
		float num = ((ReduceMotion || ((int)_frameSeconds & 1) == 0) ? 1f : 0.45f);
		_fill.Color = MutedRed.WithAlpha((byte)(255f * alpha * num));
		canvas.DrawCircle(cx + size * 0.5f, cy - size * 0.42f, 3.2f, _fill);
	}

	private ClipKind KindOf(ClipboardEntry entry)
	{
		(long, int) key = (entry.At.UtcTicks, entry.Text.Length);
		if (_clipKinds.TryGetValue(key, out var value))
		{
			return value;
		}
		value = ClipKind.Of((entry.Text.Length > 4000) ? entry.Text.Substring(0, 4000) : entry.Text);
		if (_clipKinds.Count > 256)
		{
			_clipKinds.Clear();
		}
		_clipKinds[key] = value;
		return value;
	}

	private static (SKColor Tint, LucideIcon Icon, string Word) ClipLook(ClipKind kind)
	{
		return kind.Type switch
		{
			ClipType.Link => (Tint: new SKColor(90, 200, 250), Icon: LucideIcon.Globe, Word: Loc.T("Link")), 
			ClipType.Colour => (Tint: new SKColor(byte.MaxValue, 55, 95), Icon: LucideIcon.Palette, Word: Loc.T("Colour")), 
			ClipType.Path => (Tint: new SKColor(byte.MaxValue, 196, 61), Icon: LucideIcon.Folder, Word: Loc.T("Path")), 
			ClipType.Code => (Tint: new SKColor(218, 143, byte.MaxValue), Icon: LucideIcon.Terminal, Word: (kind.Detail == "command") ? Loc.T("Command") : Loc.T("Code")), 
			_ => (Tint: new SKColor(201, 198, 190), Icon: LucideIcon.Type, Word: Loc.T("Text")), 
		};
	}

	private ClipDisplay DisplayOf(ClipboardEntry entry)
	{
		return _clipDisplay.GetValue(entry, (ClipboardEntry e) => new ClipDisplay(e.Text.Trim()));
	}

	private string TrimmedText(Snippet snippet)
	{
		return _snippetText.GetValue(snippet, (Snippet s) => s.Text.Trim());
	}

	private bool InFilter(ClipFilter filter, ClipboardEntry entry)
	{
		return ClipFilters.Matches(filter, (!entry.IsImage && !entry.IsFiles) ? KindOf(entry).Type : ClipType.Text, entry.IsImage, entry.Files, entry.Pinned);
	}

	private void DrawClipboard(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		SKPoint? layoutPointer = LayoutPointer;
		SKRect sKRect = new SKRect(island.Left + 16f, island.Top + 28f - 2f, island.Right - 16f, island.Bottom - 12f);
		IReadOnlyList<ClipboardEntry> clipboard = panels.Clipboard;
		IReadOnlyList<Snippet> readOnlyList = panels.Snippets ?? Array.Empty<Snippet>();
		ClipFilter clipboardFilter = panels.ClipboardFilter;
		float cy = sKRect.Top + 11f;
		int num;
		float num2;
		if (clipboardFilter == ClipFilter.All)
		{
			num = ((clipboard.Count > 0) ? 1 : 0);
			if (num != 0)
			{
				num2 = 30f;
				goto IL_00af;
			}
		}
		else
		{
			num = 0;
		}
		num2 = 0f;
		goto IL_00af;
		IL_00af:
		float num3 = num2;
		float num4 = sKRect.Right - 28f;
		DrawClipFilters(canvas, sKRect.Left, num4 - num3, cy, clipboard, clipboardFilter, alpha, layoutPointer);
		if (num != 0)
		{
			DrawClearWord(canvas, num4, cy, alpha, layoutPointer);
		}
		DrawClipLayoutToggle(canvas, sKRect.Right, cy, alpha, layoutPointer);
		SKRect strip = new SKRect(sKRect.Left, sKRect.Top + 22f + 8f, sKRect.Right, sKRect.Bottom);
		if (clipboardFilter != _clipFilterShown)
		{
			_clipFilterShown = clipboardFilter;
			_clipOffset = float.NaN;
		}
		_clipShown.Clear();
		if (clipboardFilter == ClipFilter.Snippets)
		{
			for (int i = 0; i < readOnlyList.Count; i++)
			{
				if (!string.IsNullOrWhiteSpace(readOnlyList[i].Text))
				{
					_clipShown.Add(i);
				}
			}
		}
		else
		{
			for (int j = 0; j < clipboard.Count; j++)
			{
				if (InFilter(clipboardFilter, clipboard[j]))
				{
					_clipShown.Add(j);
				}
			}
		}
		ClipboardCount = _clipShown.Count;
		if (_clipShown.Count == 0)
		{
			DrawClipboardEmpty(canvas, strip, clipboardFilter, clipboard.Count == 0, alpha);
			return;
		}
		if (ClipboardList)
		{
			DrawClipList(canvas, strip, panels, clipboard, readOnlyList, clipboardFilter, alpha, layoutPointer);
			return;
		}
		float num5 = 122f;
		ClipboardShown = Math.Max(1, (int)((strip.Width + 10f) / num5));
		float num6 = Math.Clamp(panels.ClipboardScroll, 0f, Math.Max(0, _clipShown.Count - ClipboardShown));
		float num7 = EaseStrip(ref _clipOffset, num6 * num5);
		bool flag = (float)_clipShown.Count * num5 - 10f - num7 > strip.Width + 1f;
		bool needFade = num7 > 1f || flag;
		SKRect sKRect2 = new SKRect(strip.Left - 4f, strip.Top - 6f, strip.Right + 4f, strip.Bottom + 2f);
		canvas.Save();
		canvas.ClipRect(sKRect2);
		if (needFade)
		{
			canvas.SaveLayer(sKRect2, null);
		}
		for (int k = 0; k < _clipShown.Count; k++)
		{
			float num8 = strip.Left + (float)k * num5 - num7;
			if (num8 > strip.Right || num8 + 112f < strip.Left)
			{
				continue;
			}
			SKRect card = SKRect.Create(num8, strip.Top, 112f, strip.Height);
			int index = _clipShown[k];
			if (clipboardFilter == ClipFilter.Snippets)
			{
				DrawSnippetCard(canvas, card, readOnlyList[index], index, alpha, layoutPointer, readOnlyList[index].Text == panels.ClipboardCopied);
				continue;
			}
			ClipboardEntry entry = clipboard[index];
			DrawClipCard(canvas, card, entry, index, alpha, layoutPointer, panels.ShelfThumbnail, entry.Text == panels.ClipboardCurrent, entry.Text == panels.ClipboardCopied, !entry.IsImage && !entry.IsFiles && readOnlyList.Any((Snippet n) => n.Text == entry.Text));
		}
		if (needFade)
		{
			FadeStripEdges(canvas, sKRect2, num7 > 1f, flag);
			canvas.Restore();
		}
		canvas.Restore();
		DrawStripArrows(canvas, strip, num7 > 1f, flag, alpha, layoutPointer);
	}

	private void DrawClipFilters(SKCanvas canvas, float left, float right, float cy, IReadOnlyList<ClipboardEntry> entries, ClipFilter filter, float alpha, SKPoint? pointer)
	{
		// One segmented control with short words, in place of a row of chips and unlabeled round icons.
		CountClipKinds(entries);
		_clipSegLabels.Clear();
		_clipSegIndices.Clear();
		int chosen = 0;
		for (int i = 0; i < _clipCounts.Length; i++)
		{
			ClipFilter clipFilter = ClipFilters.Order[i];
			if (ChipShown(clipFilter, i, filter))
			{
				if (clipFilter == filter)
				{
					chosen = _clipSegLabels.Count;
				}
				_clipSegLabels.Add(SegmentWord(clipFilter));
				_clipSegIndices.Add((int)clipFilter);
			}
		}
		float total = 4f;
		for (int j = 0; j < _clipSegLabels.Count; j++)
		{
			total += Measure(_clockFont, _clipSegLabels[j]) + 22f;
		}
		SKRect track = SKRect.Create(left, cy - 10f, MathF.Min(right - left - 6f, total), 22f);
		DrawSegments(canvas, track, _clipSegLabels, chosen, IslandHit.ClipboardFilter, _clipSegIndices, alpha, pointer);
	}

	private readonly List<string> _clipSegLabels = new List<string>();

	private readonly List<int> _clipSegIndices = new List<int>();

	private static string SegmentWord(ClipFilter chip)
	{
		return chip switch
		{
			ClipFilter.Images => Loc.T("Photos"),
			_ => ChipWord(chip),
		};
	}

	private void CountClipKinds(IReadOnlyList<ClipboardEntry> entries)
	{
		bool flag = entries.Count == _clipCountedFor.Length;
		int num = 0;
		while (flag && num < entries.Count)
		{
			flag = (object)entries[num] == _clipCountedFor[num];
			num++;
		}
		if (flag)
		{
			return;
		}
		Array.Clear(_clipCounts);
		foreach (ClipboardEntry entry in entries)
		{
			for (int i = 0; i < _clipCounts.Length; i++)
			{
				ClipFilter clipFilter = ClipFilters.Order[i];
				bool flag2 = ((clipFilter == ClipFilter.All || clipFilter == ClipFilter.Snippets) ? true : false);
				if (!flag2 && InFilter(ClipFilters.Order[i], entry))
				{
					_clipCounts[i]++;
				}
			}
		}
		_clipCountedFor = entries.ToArray();
	}

	private bool ChipShown(ClipFilter chip, int index, ClipFilter filter)
	{
		bool flag = ((chip == ClipFilter.All || chip == ClipFilter.Snippets) ? true : false);
		if (!flag && chip != filter)
		{
			return _clipCounts[index] > 0;
		}
		return true;
	}

	private static string ChipWord(ClipFilter chip)
	{
		return chip switch
		{
			ClipFilter.All => Loc.T("All"), 
			ClipFilter.Text => Loc.T("Text"), 
			ClipFilter.Links => Loc.T("Links"), 
			ClipFilter.Images => Loc.T("Images"), 
			ClipFilter.Files => Loc.T("Files"), 
			ClipFilter.Pinned => Loc.T("Pinned"), 
			_ => Loc.T("Snippets"), 
		};
	}

	private static LucideIcon ChipIcon(ClipFilter chip)
	{
		return chip switch
		{
			ClipFilter.All => LucideIcon.Clipboard, 
			ClipFilter.Text => LucideIcon.Type, 
			ClipFilter.Links => LucideIcon.Globe, 
			ClipFilter.Images => LucideIcon.Image, 
			ClipFilter.Files => LucideIcon.Folder, 
			ClipFilter.Pinned => LucideIcon.Pin, 
			_ => LucideIcon.Bookmark, 
		};
	}

	private void DrawClipChip(SKCanvas canvas, SKRect rect, ClipFilter chip, bool word, bool icon, bool chosen, float alpha, SKPoint? pointer)
	{
		float num = HoverK(IslandHit.ClipboardFilter, Over(pointer, rect), (int)chip);
		using SKRoundRect rect2 = new SKRoundRect(rect, Round(rect.Height / 2f));
		_fill.Color = (chosen ? Paper.WithAlpha((byte)(238f * alpha)) : SKColors.White.WithAlpha((byte)((14f + 20f * num) * alpha)));
		canvas.DrawRoundRect(rect2, _fill);
		SKColor color = (chosen ? Ink.WithAlpha((byte)(255f * alpha)) : Paper.WithAlpha((byte)((168f + 80f * num) * alpha)));
		if (!word)
		{
			Lucide.Draw(canvas, ChipIcon(chip), rect.MidX, rect.MidY, 12f, color);
		}
		else
		{
			if (icon)
			{
				Lucide.Draw(canvas, ChipIcon(chip), rect.Left + 14f, rect.MidY, 11f, color);
			}
			_text.Color = color;
			Text(canvas, ChipWord(chip), icon ? (rect.Left + 22f) : (rect.Left + 9f), rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
		}
		AddHit(IslandHit.ClipboardFilter, rect, (int)chip);
	}

	private void DrawClearWord(SKCanvas canvas, float right, float cy, float alpha, SKPoint? pointer)
	{
		// An icon button like the shelf's, so the filters keep their room.
		SKRect sKRect = SKRect.Create(right - 26f, cy - 12f, 24f, 24f);
		float num2 = HoverK(IslandHit.ClipboardClear, Over(pointer, sKRect));
		DrawHoverSquare(canvas, sKRect, 8f, num2, alpha);
		Lucide.Draw(canvas, LucideIcon.Trash, sKRect.MidX, sKRect.MidY, 14f, Mix(Paper, DangerRed, num2).WithAlpha((byte)((176f + 79f * num2) * alpha)));
		AddHit(IslandHit.ClipboardClear, sKRect);
	}

	private void DrawClipboardEmpty(SKCanvas canvas, SKRect strip, ClipFilter filter, bool nothingCopied, float alpha)
	{
		LucideIcon icon;
		string text;
		string text2;
		if (!nothingCopied || filter != 0)
		{
			(icon, text, text2) = filter switch
			{
				ClipFilter.Text => (LucideIcon.Type, Loc.T("No text yet"), Loc.T("Copied words land here.")), 
				ClipFilter.Links => (LucideIcon.Globe, Loc.T("No links yet"), Loc.T("Copy a web address and it shows here.")), 
				ClipFilter.Images => (LucideIcon.Image, Loc.T("No images yet"), Loc.T("Copy a picture, or a photo in File Explorer.")), 
				ClipFilter.Files => (LucideIcon.Folder, Loc.T("No files yet"), Loc.T("Copy files in File Explorer to paste them again from here.")), 
				ClipFilter.Pinned => (LucideIcon.Pin, Loc.T("Nothing pinned"), Loc.T("Pin a card to keep it for good.")), 
				ClipFilter.Snippets => (LucideIcon.Bookmark, Loc.T("No snippets yet"), Loc.T("Bookmark a text card, or add snippets in Settings.")), 
				_ => (LucideIcon.Copy, Loc.T("Copy anything"), Loc.T("Ctrl+C, and it lands here. Pin the ones you keep.")), 
			};
		}
		else
		{
			string text3 = Loc.T("Copy anything");
			string text4 = Loc.T("Ctrl+C, and it lands here. Pin the ones you keep.");
			text2 = text4;
			text = text3;
			icon = LucideIcon.Copy;
		}
		// One short line with its glyph; no dashed cards and no explanation paragraph.
		_ = text2;
		float width = 24f + Measure(_subtitleFont, text);
		float num4 = strip.MidX - width / 2f;
		float midY = strip.MidY;
		Lucide.Draw(canvas, icon, num4 + 8f, midY, 16f, Paper.WithAlpha((byte)(150f * alpha)));
		_text.Color = Secondary(170, alpha);
		Text(canvas, text, num4 + 24f, midY + 5f, SKTextAlign.Left, _subtitleFont, _text);
	}

	private void BeginClipCard(SKCanvas canvas, SKRect card, float hover, float press, SKColor tint, LucideIcon icon, string word, float alpha, float wordRight = float.NaN)
	{
		canvas.Save();
		canvas.Translate(0f, -2f * hover);
		float num = 1f - 0.04f * press;
		canvas.Scale(num, num, card.MidX, card.MidY);
		using SKRoundRect rect = new SKRoundRect(card, Round(14f));
		if (hover > 0.01f)
		{
			DrawSoftShadow(canvas, card, 14f, alpha * hover, hover);
		}
		_fill.Color = Mix(Theme.Pill, SKColors.White, 0.07f + 0.03f * hover).WithAlpha((byte)(255f * alpha));
		canvas.DrawRoundRect(rect, _fill);
		canvas.Save();
		canvas.ClipRoundRect(rect, SKClipOperation.Intersect, antialias: true);
		SKRect rect2 = new SKRect(card.Left, card.Top, card.Right, card.Top + 22f);
		_fill.Color = tint.WithAlpha((byte)((46f + 20f * hover) * alpha));
		canvas.DrawRect(rect2, _fill);
		Lucide.Draw(canvas, icon, rect2.Left + 13f, rect2.MidY, 11.5f, tint.WithAlpha((byte)(255f * alpha)));
		// The kind word only where it fits whole before the age; the icon already says what it is.
		float room = (float.IsNaN(wordRight) ? card.Right : wordRight) - (rect2.Left + 23f);
		if (Measure(_clockFont, word) <= room)
		{
			_text.Color = tint.WithAlpha((byte)(255f * alpha));
			Text(canvas, word, rect2.Left + 23f, rect2.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
		}
	}

	private void DrawClipFoot(SKCanvas canvas, SKRect card, string foot, bool copied, float alpha, float fade = 1f)
	{
		alpha *= Math.Clamp(fade, 0f, 1f);
		if (!(alpha <= 0.01f))
		{
			float num = card.Bottom - 7f;
			if (copied)
			{
				Lucide.Draw(canvas, LucideIcon.Check, card.Left + 15f, num - 4f, 12f, ChargeGreen.WithAlpha((byte)(255f * alpha)));
				_text.Color = ChargeGreen.WithAlpha((byte)(255f * alpha));
				Text(canvas, Loc.T("Copied"), card.Left + 24f, num, SKTextAlign.Left, _clockFont, _text);
			}
			else
			{
				_text.Color = Secondary(102, alpha);
				Text(canvas, Ellipsize(foot, _clockFont, card.Width - 18f), card.Left + 9f, num, SKTextAlign.Left, _clockFont, _text);
			}
		}
	}

	private void DrawClipCard(SKCanvas canvas, SKRect card, ClipboardEntry entry, int index, float alpha, SKPoint? pointer, Func<string, SKImage?>? thumbnail, bool current, bool copied, bool saved)
	{
		bool over = Over(pointer, card);
		float num = HoverK(IslandHit.ClipboardItem, over, index);
		float press = PressK(IslandHit.ClipboardItem, Pressed(IslandHit.ClipboardItem, pointer, card, index), index);
		AddHit(IslandHit.ClipboardItem, card, index);
		ClipKind kind = KindOf(entry);
		SKColor tint;
		LucideIcon icon;
		string word;
		if (!entry.IsImage)
		{
			IReadOnlyList<string> files = entry.Files;
			(tint, icon, word) = ((files != null && files.Count > 0) ? FilesLook(files, entry.Folders) : ClipLook(kind));
		}
		else
		{
			SKColor imageTint = ImageTint;
			string text = Loc.T("Image");
			word = text;
			icon = LucideIcon.Image;
			tint = imageTint;
		}
		float ageWidth = (current ? (Measure(_clockFont, Loc.T("Now")) + 14f) : Measure(_monoFont, Age(entry.At)));
		float marks = (entry.Pinned ? 13f : 0f) + (saved ? 13f : 0f);
		BeginClipCard(canvas, card, num, press, tint, icon, word, alpha, card.Right - 8f - ageWidth - marks - 8f);
		float num2 = card.Top + 11f;
		if (current)
		{
			_fill.Color = Accent.WithAlpha((byte)(255f * alpha));
			canvas.DrawCircle(card.Right - 8f - Measure(_clockFont, Loc.T("Now")) - 6f, num2, 2.6f, _fill);
			_text.Color = Paper.WithAlpha((byte)(240f * alpha));
			Text(canvas, Loc.T("Now"), card.Right - 8f, num2 + 4f, SKTextAlign.Right, _clockFont, _text);
		}
		else
		{
			_text.Color = Secondary(128, alpha);
			Text(canvas, Age(entry.At), card.Right - 8f, num2 + 4f, SKTextAlign.Right, _monoFont, _text);
		}
		float num3 = (1f - num) * alpha;
		if (num3 > 0.01f)
		{
			float num4 = card.Right - 8f - (current ? (Measure(_clockFont, Loc.T("Now")) + 14f) : Measure(_monoFont, Age(entry.At))) - 9f;
			if (entry.Pinned)
			{
				Lucide.Draw(canvas, LucideIcon.Pin, num4, num2, 10f, WarnAmber.WithAlpha((byte)(255f * num3)), filled: true);
				num4 -= 13f;
			}
			if (saved)
			{
				Lucide.Draw(canvas, LucideIcon.Bookmark, num4, num2, 10f, SnippetTint.WithAlpha((byte)(255f * num3)), filled: true);
			}
		}
		SKRect body = new SKRect(card.Left + 9f, card.Top + 29f, card.Right - 9f, card.Bottom - 20f);
		string imagePath = entry.ImagePath;
		string foot;
		if (imagePath != null)
		{
			DrawClipPicture(canvas, card, thumbnail?.Invoke(imagePath), alpha);
			foot = $"{entry.Width} × {entry.Height}";
		}
		else
		{
			IReadOnlyList<string> files2 = entry.Files;
			if (files2 != null && files2.Count > 0)
			{
				foot = DrawClipFiles(canvas, card, body, files2, entry.Folders, thumbnail, alpha);
			}
			else
			{
				DrawClipBody(canvas, card, body, entry, kind, alpha);
				foot = ((kind.Type == ClipType.Link) ? kind.Detail : Loc.Plural(entry.Text.Length, "1 char", "{0} chars"));
			}
		}
		DrawClipFoot(canvas, card, foot, copied, alpha, copied ? 1f : (1f - num));
		canvas.Restore();
		if (current)
		{
			_stroke.StrokeWidth = 1.5f;
			_stroke.Color = Accent.WithAlpha((byte)(230f * alpha));
			canvas.DrawRoundRect(SKRect.Inflate(card, -0.75f, -0.75f), Round(13.25f), _stroke);
		}
		canvas.Restore();
		DrawClipTools(canvas, card, entry, index, alpha, pointer, over, num, saved);
	}

	private void DrawClipTools(SKCanvas canvas, SKRect card, ClipboardEntry entry, int index, float alpha, SKPoint? pointer, bool over, float hover, bool saved)
	{
		SKRect sKRect = SKRect.Create(card.Right - 68f, card.Bottom - 22f, 20f, 20f);
		SKRect sKRect2 = SKRect.Create(card.Right - 46f, card.Bottom - 22f, 20f, 20f);
		SKRect sKRect3 = SKRect.Create(card.Right - 24f, card.Bottom - 22f, 20f, 20f);
		bool flag = !entry.IsImage && !entry.IsFiles;
		bool num = over || hover > 0.02f;
		float num2 = MathF.Max(hover, 0.4f);
		if (num)
		{
			DrawHoverSquare(canvas, sKRect2, 7f, HoverK(IslandHit.ClipboardPin, Over(pointer, sKRect2), index), alpha);
			DrawHoverSquare(canvas, sKRect3, 7f, HoverK(IslandHit.ClipboardRemove, Over(pointer, sKRect3), index), alpha);
			DrawCross(canvas, sKRect3.MidX, sKRect3.MidY, 2.5f, Paper.WithAlpha((byte)(192f * num2 * alpha)));
			if (flag)
			{
				DrawHoverSquare(canvas, sKRect, 7f, HoverK(IslandHit.ClipboardSnippet, Over(pointer, sKRect), index), alpha);
			}
		}
		if (num)
		{
			Lucide.Draw(canvas, LucideIcon.Pin, sKRect2.MidX, sKRect2.MidY, 12f, (entry.Pinned ? WarnAmber : Paper).WithAlpha((byte)((entry.Pinned ? (255f * hover) : (192f * num2)) * alpha)), entry.Pinned);
			if (flag)
			{
				Lucide.Draw(canvas, LucideIcon.Bookmark, sKRect.MidX, sKRect.MidY, 12f, (saved ? SnippetTint : Paper).WithAlpha((byte)((saved ? (255f * hover) : (192f * num2)) * alpha)), saved);
			}
		}
		if (over)
		{
			if (entry.PicturePath != null)
			{
				DrawCopyTextButton(canvas, card, index, alpha, pointer, MathF.Max(hover, 0.5f));
			}
			AddHit(IslandHit.ClipboardPin, SKRect.Inflate(sKRect2, 1f, 1f), index);
			AddHit(IslandHit.ClipboardRemove, SKRect.Inflate(sKRect3, 1f, 1f), index);
			if (flag)
			{
				AddHit(IslandHit.ClipboardSnippet, SKRect.Inflate(sKRect, 1f, 1f), index);
			}
		}
	}

	private void DrawSnippetCard(SKCanvas canvas, SKRect card, Snippet snippet, int index, float alpha, SKPoint? pointer, bool copied)
	{
		bool flag = Over(pointer, card);
		float num = HoverK(IslandHit.SnippetItem, flag, index);
		float press = PressK(IslandHit.SnippetItem, Pressed(IslandHit.SnippetItem, pointer, card, index), index);
		AddHit(IslandHit.SnippetItem, card, index);
		string text = ((snippet.Name.Trim().Length > 0) ? snippet.Name.Trim() : ClipFilters.NameFor(snippet.Text));
		BeginClipCard(canvas, card, num, press, SnippetTint, LucideIcon.Bookmark, Ellipsize(text, _clockFont, card.Width - 32f), alpha);
		SKRect sKRect = new SKRect(card.Left + 9f, card.Top + 29f, card.Right - 9f, card.Bottom - 20f);
		string[] array = Wrap(TrimmedText(snippet), _clockFont, sKRect.Width, 5);
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		for (int i = 0; i < array.Length; i++)
		{
			Text(canvas, array[i], sKRect.Left, sKRect.Top + 10f + (float)i * 13.5f, SKTextAlign.Left, _clockFont, _text);
		}
		DrawClipFoot(canvas, card, Loc.Plural(snippet.Text.Length, "1 char", "{0} chars"), copied, alpha, copied ? 1f : (1f - num));
		canvas.Restore();
		canvas.Restore();
		if (flag || !(num <= 0.02f))
		{
			SKRect sKRect2 = SKRect.Create(card.Right - 24f, card.Bottom - 22f, 20f, 20f);
			DrawHoverSquare(canvas, sKRect2, 7f, HoverK(IslandHit.SnippetRemove, Over(pointer, sKRect2), index), alpha);
			DrawCross(canvas, sKRect2.MidX, sKRect2.MidY, 2.5f, Paper.WithAlpha((byte)(192f * MathF.Max(num, 0.4f) * alpha)));
			if (flag)
			{
				AddHit(IslandHit.SnippetRemove, SKRect.Inflate(sKRect2, 1f, 1f), index);
			}
		}
	}

	private (SKColor Tint, LucideIcon Icon, string Word) FilesLook(IReadOnlyList<string> files, IReadOnlyList<string>? folders)
	{
		if (files.Count > 1)
		{
			return (Tint: FilesTint, Icon: LucideIcon.Copy, Word: Loc.T("Files"));
		}
		ShelfItem shelfItem = FileItem(files[0], folders);
		if (shelfItem.IsDirectory)
		{
			return (Tint: new SKColor(byte.MaxValue, 196, 61), Icon: LucideIcon.Folder, Word: Loc.T("Folder"));
		}
		if (ClipFilters.IsPicture(files[0]))
		{
			return (Tint: ImageTint, Icon: LucideIcon.Image, Word: Loc.T("Image"));
		}
		return (Tint: FilesTint, Icon: FileIcon(shelfItem), Word: Loc.T("File"));
	}

	private ShelfItem FileItem(string path, IReadOnlyList<string>? folders)
	{
		if (_clipFiles.TryGetValue(path, out ShelfItem value))
		{
			return value;
		}
		string text = path.TrimEnd('\\', '/');
		string fileName = Path.GetFileName(text);
		value = new ShelfItem(path, (fileName.Length > 0) ? fileName : text, Path.GetExtension(text).TrimStart('.'), folders?.Contains(path) ?? false);
		if (_clipFiles.Count > 256)
		{
			_clipFiles.Clear();
		}
		_clipFiles[path] = value;
		return value;
	}

	private string DrawClipFiles(SKCanvas canvas, SKRect card, SKRect body, IReadOnlyList<string> paths, IReadOnlyList<string>? folders, Func<string, SKImage?>? thumbnail, float alpha)
	{
		string directoryName = Path.GetDirectoryName(paths[0].TrimEnd('\\', '/'));
		object obj;
		if (directoryName != null)
		{
			string fileName = Path.GetFileName(directoryName);
			obj = ((fileName != null && fileName.Length > 0) ? fileName : directoryName);
		}
		else
		{
			obj = paths[0];
		}
		string result = (string)obj;
		if (paths.Count == 1)
		{
			ShelfItem shelfItem = FileItem(paths[0], folders);
			if (ClipFilters.IsPicture(paths[0]))
			{
				DrawClipPicture(canvas, card, thumbnail?.Invoke(paths[0]), alpha);
				return shelfItem.Name;
			}
			DrawFileTile(canvas, SKRect.Create(body.Left, body.Top, 30f, 30f), shelfItem, null, ring: false, alpha);
			_text.Color = Paper.WithAlpha((byte)(240f * alpha));
			string[] array = Wrap(shelfItem.Name, _clockFont, body.Width, 2);
			for (int i = 0; i < array.Length; i++)
			{
				Text(canvas, array[i], body.Left, body.Top + 46f + (float)i * 13f, SKTextAlign.Left, _clockFont, _text);
			}
			return result;
		}
		for (int num = Math.Min(3, paths.Count) - 1; num >= 0; num--)
		{
			string text = paths[num];
			SKRect tile = SKRect.Create(body.Left + 2f + (float)num * 18f, body.Top + 1f, 28f, 28f);
			DrawFileTile(canvas, tile, FileItem(text, folders), ClipFilters.IsPicture(text) ? thumbnail?.Invoke(text) : null, ring: true, alpha);
		}
		_text.Color = Paper.WithAlpha((byte)(240f * alpha));
		Text(canvas, Loc.Plural(paths.Count, "1 file", "{0} files"), body.Left, body.Top + 48f, SKTextAlign.Left, _subtitleFont, _text);
		_text.Color = Secondary(128, alpha);
		Text(canvas, Ellipsize(string.Join(", ", from p in paths.Take(3)
			select FileItem(p, folders).Name), _clockFont, body.Width), body.Left, body.Top + 62f, SKTextAlign.Left, _clockFont, _text);
		return result;
	}

	private void DrawFileTile(SKCanvas canvas, SKRect tile, ShelfItem item, SKImage? picture, bool ring, float alpha)
	{
		using SKRoundRect rect = new SKRoundRect(tile, Round(7f));
		if (ring)
		{
			_fill.Color = Mix(Theme.Pill, SKColors.White, 0.08f).WithAlpha((byte)(255f * alpha));
			canvas.DrawRoundRect(SKRect.Inflate(tile, 2f, 2f), Round(9f), _fill);
		}
		if (picture != null)
		{
			canvas.Save();
			canvas.ClipRoundRect(rect, SKClipOperation.Intersect, antialias: true);
			canvas.DrawImage(picture, CoverFit(picture, tile), ArtSampling, ImagePaint(SKColors.White.WithAlpha((byte)(255f * alpha))));
			canvas.Restore();
			return;
		}
		var (sKColor, sKColor2) = KindColours(item);
		using SKShader shader = SKShader.CreateLinearGradient(new SKPoint(tile.Left, tile.Top), new SKPoint(tile.Right, tile.Bottom), new SKColor[2]
		{
			sKColor.WithAlpha((byte)(255f * alpha)),
			sKColor2.WithAlpha((byte)(255f * alpha))
		}, SKShaderTileMode.Clamp);
		_fill.Color = SKColors.White;
		_fill.Shader = shader;
		canvas.DrawRoundRect(rect, _fill);
		_fill.Shader = null;
		Lucide.Draw(canvas, FileIcon(item), tile.MidX, tile.MidY, tile.Width * 0.5f, SKColors.White.WithAlpha((byte)(240f * alpha)));
	}

	private void DrawClipPicture(SKCanvas canvas, SKRect card, SKImage? image, float alpha)
	{
		SKRect sKRect = new SKRect(card.Left, card.Top + 22f, card.Right, card.Bottom - 18f);
		if (image == null)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)(12f * alpha));
			canvas.DrawRect(sKRect, _fill);
			Lucide.Draw(canvas, LucideIcon.Image, sKRect.MidX, sKRect.MidY, 22f, Paper.WithAlpha((byte)(96f * alpha)));
		}
		else
		{
			canvas.Save();
			canvas.ClipRect(sKRect);
			canvas.DrawImage(image, CoverFit(image, sKRect), ArtSampling, ImagePaint(SKColors.White.WithAlpha((byte)(255f * alpha))));
			canvas.Restore();
		}
	}

	private void DrawCopyTextButton(SKCanvas canvas, SKRect card, int index, float alpha, SKPoint? pointer, float show)
	{
		string text = Loc.T("Copy text");
		SKRect rect = SKRect.Create(card.Left + 8f, card.Bottom - 46f, Measure(_clockFont, text) + 30f, 22f);
		float num = HoverK(IslandHit.ClipboardText, Over(pointer, rect), index);
		_fill.Color = SKColors.Black.WithAlpha((byte)((176f + 48f * num) * show * alpha));
		canvas.DrawRoundRect(rect, Round(11f), _fill);
		Lucide.Draw(canvas, LucideIcon.Type, rect.Left + 13f, rect.MidY, 12f, Paper.WithAlpha((byte)(255f * show * alpha)));
		_text.Color = Paper.WithAlpha((byte)(255f * show * alpha));
		Text(canvas, text, rect.Left + 23f, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
		AddHit(IslandHit.ClipboardText, rect, index);
	}

	private void DrawClipBody(SKCanvas canvas, SKRect card, SKRect body, ClipboardEntry entry, ClipKind kind, float alpha)
	{
		ClipDisplay clipDisplay = DisplayOf(entry);
		string text = clipDisplay.Text;
		switch (kind.Type)
		{
		case ClipType.Colour:
		{
			SKColor sKColor = new SKColor((byte)(kind.Rgb >> 16), (byte)(kind.Rgb >> 8), (byte)kind.Rgb);
			SKRect rect = new SKRect(card.Left, card.Top + 22f, card.Right, card.Bottom - 18f);
			_fill.Color = sKColor.WithAlpha((byte)(255f * alpha));
			canvas.DrawRect(rect, _fill);
			bool flag = 0.2126f * (float)(int)sKColor.Red + 0.7152f * (float)(int)sKColor.Green + 0.0722f * (float)(int)sKColor.Blue > 150f;
			_text.Color = (flag ? Ink : SKColors.White).WithAlpha((byte)(240f * alpha));
			Text(canvas, kind.Detail, rect.Left + 10f, rect.Bottom - 10f, SKTextAlign.Left, _monoFont, _text);
			return;
		}
		case ClipType.Link:
		{
			_text.Color = Paper.WithAlpha((byte)(240f * alpha));
			Text(canvas, Ellipsize(kind.Detail, _subtitleFont, body.Width), body.Left, body.Top + 12f, SKTextAlign.Left, _subtitleFont, _text);
			ClipDisplay clipDisplay2 = clipDisplay;
			Uri result;
			string text3 = clipDisplay2.LinkPath ?? (clipDisplay2.LinkPath = (Uri.TryCreate(text.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? ("https://" + text) : text, UriKind.Absolute, out result) ? result.PathAndQuery.TrimEnd('/') : ""));
			string[] array2 = Wrap((text3.Length > 1) ? text3 : "/", _clockFont, body.Width, 3);
			_text.Color = Secondary(128, alpha);
			for (int j = 0; j < array2.Length; j++)
			{
				Text(canvas, array2[j], body.Left, body.Top + 28f + (float)j * 13f, SKTextAlign.Left, _clockFont, _text);
			}
			return;
		}
		case ClipType.Code:
		{
			string[] array3 = Wrap(text, _codeFont, body.Width - 2f, 4);
			for (int k = 0; k < array3.Length; k++)
			{
				string text4 = array3[k];
				int num = ((k == 0 && kind.Detail == "command") ? text4.IndexOf(' ') : (-1));
				float y = body.Top + 10f + (float)k * 14f;
				if (num > 0)
				{
					_text.Color = new SKColor(218, 143, byte.MaxValue).WithAlpha((byte)(255f * alpha));
					Text(canvas, text4.Substring(0, num), body.Left, y, SKTextAlign.Left, _codeFont, _text);
					_text.Color = Paper.WithAlpha((byte)(224f * alpha));
					Text(canvas, text4.Substring(num), body.Left + Measure(_codeFont, text4.Substring(0, num)), y, SKTextAlign.Left, _codeFont, _text);
				}
				else
				{
					_text.Color = Paper.WithAlpha((byte)(224f * alpha));
					Text(canvas, text4, body.Left, y, SKTextAlign.Left, _codeFont, _text);
				}
			}
			return;
		}
		case ClipType.Path:
		{
			string fileName = Path.GetFileName(text.TrimEnd('\\', '/'));
			Lucide.Draw(canvas, LucideIcon.Folder, body.Left + 8f, body.Top + 8f, 15f, new SKColor(byte.MaxValue, 196, 61).WithAlpha((byte)(255f * alpha)));
			_text.Color = Paper.WithAlpha((byte)(240f * alpha));
			string[] array = Wrap((fileName.Length > 0) ? fileName : text, _clockFont, body.Width, 2);
			for (int i = 0; i < array.Length; i++)
			{
				Text(canvas, array[i], body.Left, body.Top + 32f + (float)i * 13f, SKTextAlign.Left, _clockFont, _text);
			}
			_text.Color = Secondary(115, alpha);
			Text(canvas, Ellipsize(kind.Detail, _clockFont, body.Width), body.Left, body.Top + 34f + (float)array.Length * 13f, SKTextAlign.Left, _clockFont, _text);
			return;
		}
		}
		if (text.Length <= 28 && !text.Contains('\n'))
		{
			string[] array4 = Wrap(text, _subtitleFont, body.Width, 3);
			_text.Color = Paper.WithAlpha((byte)(240f * alpha));
			for (int l = 0; l < array4.Length; l++)
			{
				Text(canvas, array4[l], body.Left, body.Top + 13f + (float)l * 17f, SKTextAlign.Left, _subtitleFont, _text);
			}
		}
		else
		{
			string[] array5 = Wrap(text, _clockFont, body.Width, 5);
			_text.Color = Paper.WithAlpha((byte)(230f * alpha));
			for (int m = 0; m < array5.Length; m++)
			{
				Text(canvas, array5[m], body.Left, body.Top + 10f + (float)m * 13.5f, SKTextAlign.Left, _clockFont, _text);
			}
		}
	}

	private void DrawClipList(SKCanvas canvas, SKRect strip, PanelContent panels, IReadOnlyList<ClipboardEntry> entries, IReadOnlyList<Snippet> snippets, ClipFilter filter, float alpha, SKPoint? pointer)
	{
		int num = (_clipShown.Count + 1) / 2;
		float num2 = 42f;
		ClipboardCount = num;
		ClipboardShown = Math.Max(1, (int)((strip.Height + 6f) / num2));
		float num3 = Math.Clamp(panels.ClipboardScroll, 0f, Math.Max(0, num - ClipboardShown));
		float num4 = EaseStrip(ref _clipOffset, num3 * num2);
		bool bottom = (float)num * num2 - 6f - num4 > strip.Height + 1f;
		bool needListFade = num4 > 1f || bottom;
		float num5 = (strip.Width - 8f) / 2f;
		SKRect sKRect = new SKRect(strip.Left - 4f, strip.Top - 4f, strip.Right + 4f, strip.Bottom + 2f);
		canvas.Save();
		canvas.ClipRect(sKRect);
		if (needListFade)
		{
			canvas.SaveLayer(sKRect, null);
		}
		for (int i = 0; i < _clipShown.Count; i++)
		{
			float num6 = strip.Top + (float)(i / 2) * num2 - num4;
			if (num6 > strip.Bottom || num6 + 36f < strip.Top)
			{
				continue;
			}
			SKRect row = SKRect.Create(strip.Left + (float)(i % 2) * (num5 + 8f), num6, num5, 36f);
			int index = _clipShown[i];
			if (filter == ClipFilter.Snippets)
			{
				DrawSnippetRow(canvas, row, snippets[index], index, alpha, pointer, snippets[index].Text == panels.ClipboardCopied);
				continue;
			}
			ClipboardEntry entry = entries[index];
			DrawClipRow(canvas, row, entry, index, alpha, pointer, panels.ShelfThumbnail, entry.Text == panels.ClipboardCurrent, entry.Text == panels.ClipboardCopied, !entry.IsImage && !entry.IsFiles && snippets.Any((Snippet n) => n.Text == entry.Text));
		}
		if (needListFade)
		{
			FadeListEdges(canvas, sKRect, num4 > 1f, bottom);
			canvas.Restore();
		}
		canvas.Restore();
	}

	private void FadeListEdges(SKCanvas canvas, SKRect bounds, bool top, bool bottom)
	{
		if (!top && !bottom)
		{
			return;
		}
		_colors4[0] = (top ? SKColors.Transparent : SKColors.Black);
		_colors4[1] = SKColors.Black;
		_colors4[2] = SKColors.Black;
		_colors4[3] = (bottom ? SKColors.Transparent : SKColors.Black);
		float edge = 16f / bounds.Height;
		_stops4[0] = 0f;
		_stops4[1] = edge;
		_stops4[2] = 1f - edge;
		_stops4[3] = 1f;
		using SKShader shader = SKShader.CreateLinearGradient(new SKPoint(0f, bounds.Top), new SKPoint(0f, bounds.Bottom), _colors4, _stops4, SKShaderTileMode.Clamp);
		_dstInPaint.Shader = shader;
		try
		{
			canvas.DrawRect(bounds, _dstInPaint);
		}
		finally
		{
			_dstInPaint.Shader = null;
		}
	}

	private void BeginClipRow(SKCanvas canvas, SKRect row, float hover, float press, float alpha)
	{
		canvas.Save();
		float num = 1f - 0.03f * press;
		canvas.Scale(num, num, row.MidX, row.MidY);
		_fill.Color = Mix(Theme.Pill, SKColors.White, 0.07f + 0.04f * hover).WithAlpha((byte)(255f * alpha));
		canvas.DrawRoundRect(row, Round(10f), _fill);
	}

	private void DrawClipBadge(SKCanvas canvas, SKRect badge, SKColor tint, LucideIcon icon, SKImage? picture, SKColor? swatch, float alpha)
	{
		using SKRoundRect rect = new SKRoundRect(badge, Round(7f));
		if (picture != null)
		{
			canvas.Save();
			canvas.ClipRoundRect(rect, SKClipOperation.Intersect, antialias: true);
			canvas.DrawImage(picture, CoverFit(picture, badge), ArtSampling, ImagePaint(SKColors.White.WithAlpha((byte)(255f * alpha))));
			canvas.Restore();
			return;
		}
		_fill.Color = (swatch ?? tint.WithAlpha(46)).WithAlpha((byte)((float)((!swatch.HasValue) ? 46 : 255) * alpha));
		canvas.DrawRoundRect(rect, _fill);
		if (!swatch.HasValue)
		{
			Lucide.Draw(canvas, icon, badge.MidX, badge.MidY, 13f, tint.WithAlpha((byte)(255f * alpha)));
		}
	}

	private void DrawClipRow(SKCanvas canvas, SKRect row, ClipboardEntry entry, int index, float alpha, SKPoint? pointer, Func<string, SKImage?>? thumbnail, bool current, bool copied, bool saved)
	{
		bool flag = Over(pointer, row);
		float num = HoverK(IslandHit.ClipboardItem, flag, index);
		float press = PressK(IslandHit.ClipboardItem, Pressed(IslandHit.ClipboardItem, pointer, row, index), index);
		AddHit(IslandHit.ClipboardItem, row, index);
		ClipKind kind = ((entry.IsImage || entry.IsFiles) ? default(ClipKind) : KindOf(entry));
		SKColor tint;
		LucideIcon icon;
		string text;
		if (!entry.IsImage)
		{
			IReadOnlyList<string> files = entry.Files;
			(tint, icon, text) = ((files != null && files.Count > 0) ? FilesLook(files, entry.Folders) : ClipLook(kind));
		}
		else
		{
			SKColor imageTint = ImageTint;
			string text2 = Loc.T("Image");
			text = text2;
			icon = LucideIcon.Image;
			tint = imageTint;
		}
		BeginClipRow(canvas, row, num, press, alpha);
		SKRect badge = SKRect.Create(row.Left + 6f, row.MidY - 12f, 24f, 24f);
		object obj = entry.ImagePath;
		if (obj == null)
		{
			IReadOnlyList<string> files2 = entry.Files;
			obj = ((files2 != null && files2.Count == 1 && ClipFilters.IsPicture(files2[0])) ? files2[0] : null);
		}
		string text3 = (string)obj;
		SKColor? swatch = ((!entry.IsImage && !entry.IsFiles && kind.Type == ClipType.Colour) ? new SKColor?(new SKColor((byte)(kind.Rgb >> 16), (byte)(kind.Rgb >> 8), (byte)kind.Rgb)) : ((SKColor?)null));
		DrawClipBadge(canvas, badge, tint, icon, (text3 == null) ? null : thumbnail?.Invoke(text3), swatch, alpha);
		bool flag2 = flag || num > 0.02f;
		bool flag3 = !entry.IsImage && !entry.IsFiles;
		float num2 = (flag3 ? 66f : 44f) + 4f;
		string text4 = (current ? Loc.T("Now") : Age(entry.At));
		float num3 = badge.Right + 8f;
		float num4 = row.Right - 8f - (flag2 ? num2 : (entry.Pinned ? 16f : 0f));
		_text.Color = Paper.WithAlpha((byte)(240f * alpha));
		Text(canvas, Ellipsize(ClipRowTitle(entry, kind), _clockFont, Math.Max(10f, num4 - num3)), num3, row.Top + 15f, SKTextAlign.Left, _clockFont, _text);
		if (copied)
		{
			_text.Color = ChargeGreen.WithAlpha((byte)(255f * alpha));
			Text(canvas, Loc.T("Copied"), num3, row.Top + 29f, SKTextAlign.Left, _clockFont, _text);
		}
		else
		{
			_text.Color = (current ? Accent.WithAlpha((byte)(255f * alpha)) : Secondary(128, alpha));
			Text(canvas, Ellipsize(text + " · " + text4, _clockFont, Math.Max(10f, num4 - num3)), num3, row.Top + 29f, SKTextAlign.Left, _clockFont, _text);
		}
		if (entry.Pinned && !flag2)
		{
			Lucide.Draw(canvas, LucideIcon.Pin, row.Right - 13f, row.MidY, 10f, WarnAmber.WithAlpha((byte)(255f * alpha)), filled: true);
		}
		canvas.Restore();
		if (current)
		{
			_stroke.StrokeWidth = 1.5f;
			_stroke.Color = Accent.WithAlpha((byte)(230f * alpha));
			canvas.DrawRoundRect(SKRect.Inflate(row, -0.75f, -0.75f), Round(9.25f), _stroke);
		}
		if (flag2)
		{
			DrawClipRowTools(canvas, row, entry, index, alpha, pointer, flag, num, saved, flag3);
		}
	}

	private string ClipRowTitle(ClipboardEntry entry, ClipKind kind)
	{
		if (entry.ImagePath != null)
		{
			return $"{entry.Width} × {entry.Height}";
		}
		IReadOnlyList<string> files = entry.Files;
		if (files != null && files.Count > 0)
		{
			if (files.Count != 1)
			{
				return Loc.T("{0} files", files.Count);
			}
			return FileItem(files[0], entry.Folders).Name;
		}
		string text = DisplayOf(entry).Text;
		switch (kind.Type)
		{
		case ClipType.Link:
			return kind.Detail;
		case ClipType.Colour:
			return kind.Detail;
		case ClipType.Path:
		{
			string fileName = Path.GetFileName(text.TrimEnd('\\', '/'));
			if (fileName != null && fileName.Length > 0)
			{
				return fileName;
			}
			break;
		}
		}
		return FirstLine(text);
	}

	private static string FirstLine(string text)
	{
		int num = text.AsSpan().IndexOfAny('\r', '\n');
		return ((num < 0) ? text : text.Substring(0, num)).Trim();
	}

	private void DrawClipRowTools(SKCanvas canvas, SKRect row, ClipboardEntry entry, int index, float alpha, SKPoint? pointer, bool over, float hover, bool saved, bool canSave)
	{
		float num = MathF.Max(hover, 0.4f);
		SKRect sKRect = SKRect.Create(row.Right - 26f, row.MidY - 10f, 20f, 20f);
		SKRect sKRect2 = SKRect.Create(sKRect.Left - 22f, sKRect.Top, 20f, 20f);
		SKRect sKRect3 = SKRect.Create(sKRect2.Left - 22f, sKRect.Top, 20f, 20f);
		DrawHoverSquare(canvas, sKRect2, 7f, HoverK(IslandHit.ClipboardPin, Over(pointer, sKRect2), index), alpha);
		DrawHoverSquare(canvas, sKRect, 7f, HoverK(IslandHit.ClipboardRemove, Over(pointer, sKRect), index), alpha);
		DrawCross(canvas, sKRect.MidX, sKRect.MidY, 2.5f, Paper.WithAlpha((byte)(192f * num * alpha)));
		Lucide.Draw(canvas, LucideIcon.Pin, sKRect2.MidX, sKRect2.MidY, 12f, (entry.Pinned ? WarnAmber : Paper).WithAlpha((byte)((entry.Pinned ? 255f : (192f * num)) * alpha)), entry.Pinned);
		if (canSave)
		{
			DrawHoverSquare(canvas, sKRect3, 7f, HoverK(IslandHit.ClipboardSnippet, Over(pointer, sKRect3), index), alpha);
			Lucide.Draw(canvas, LucideIcon.Bookmark, sKRect3.MidX, sKRect3.MidY, 12f, (saved ? SnippetTint : Paper).WithAlpha((byte)((saved ? 255f : (192f * num)) * alpha)), saved);
		}
		if (over)
		{
			AddHit(IslandHit.ClipboardPin, SKRect.Inflate(sKRect2, 1f, 1f), index);
			AddHit(IslandHit.ClipboardRemove, SKRect.Inflate(sKRect, 1f, 1f), index);
			if (canSave)
			{
				AddHit(IslandHit.ClipboardSnippet, SKRect.Inflate(sKRect3, 1f, 1f), index);
			}
		}
	}

	private void DrawSnippetRow(SKCanvas canvas, SKRect row, Snippet snippet, int index, float alpha, SKPoint? pointer, bool copied)
	{
		bool flag = Over(pointer, row);
		float num = HoverK(IslandHit.SnippetItem, flag, index);
		float press = PressK(IslandHit.SnippetItem, Pressed(IslandHit.SnippetItem, pointer, row, index), index);
		AddHit(IslandHit.SnippetItem, row, index);
		BeginClipRow(canvas, row, num, press, alpha);
		SKRect badge = SKRect.Create(row.Left + 6f, row.MidY - 12f, 24f, 24f);
		DrawClipBadge(canvas, badge, SnippetTint, LucideIcon.Bookmark, null, null, alpha);
		bool flag2 = flag || num > 0.02f;
		float num2 = badge.Right + 8f;
		float maxWidth = Math.Max(10f, row.Right - 8f - (flag2 ? 28f : 0f) - num2);
		string text = ((snippet.Name.Trim().Length > 0) ? snippet.Name.Trim() : ClipFilters.NameFor(snippet.Text));
		_text.Color = Paper.WithAlpha((byte)(240f * alpha));
		Text(canvas, Ellipsize(text, _clockFont, maxWidth), num2, row.Top + 15f, SKTextAlign.Left, _clockFont, _text);
		_text.Color = (copied ? ChargeGreen.WithAlpha((byte)(255f * alpha)) : Secondary(128, alpha));
		Text(canvas, copied ? Loc.T("Copied") : Ellipsize(FirstLine(TrimmedText(snippet)), _clockFont, maxWidth), num2, row.Top + 29f, SKTextAlign.Left, _clockFont, _text);
		canvas.Restore();
		if (flag2)
		{
			SKRect sKRect = SKRect.Create(row.Right - 26f, row.MidY - 10f, 20f, 20f);
			DrawHoverSquare(canvas, sKRect, 7f, HoverK(IslandHit.SnippetRemove, Over(pointer, sKRect), index), alpha);
			DrawCross(canvas, sKRect.MidX, sKRect.MidY, 2.5f, Paper.WithAlpha((byte)(192f * MathF.Max(num, 0.4f) * alpha)));
			if (flag)
			{
				AddHit(IslandHit.SnippetRemove, SKRect.Inflate(sKRect, 1f, 1f), index);
			}
		}
	}

	private void DrawClipLayoutToggle(SKCanvas canvas, float right, float cy, float alpha, SKPoint? pointer)
	{
		SKRect sKRect = SKRect.Create(right - 24f, cy - 11f, 24f, 22f);
		float num = HoverK(IslandHit.ClipboardLayout, Over(pointer, sKRect));
		DrawHoverSquare(canvas, sKRect, 8f, num, alpha);
		Lucide.Draw(canvas, ClipboardList ? LucideIcon.GalleryHorizontal : LucideIcon.LayoutGrid, sKRect.MidX, sKRect.MidY, 14f, Paper.WithAlpha((byte)((168f + 80f * num) * alpha)));
		AddHit(IslandHit.ClipboardLayout, sKRect);
	}

	private void DrawControls(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		SKRect area = new SKRect(island.Left + 16f, island.Top + 28f, island.Right - 16f, island.Bottom - 12f);
		ControlsState controls = panels.Controls;
		SKPoint? layoutPointer = LayoutPointer;
		if (controls.Mixer.Open)
		{
			DrawAudioMixer(canvas, area, controls, alpha, layoutPointer);
			return;
		}
		_mixerOffset = float.NaN;
		_mixerPeaks.Clear();
		MixerExtent = default((float, float));
		_mixerTrack = SKRect.Empty;
		SKRect rect = SKRect.Create(area.Left, area.Top, 56f, ControlsBlockHeight);
		DrawTallSlider(canvas, rect, IslandHit.BrightnessSlider, controls.Brightness.Available ? ((float)controls.Brightness.Percent / 100f) : 0f, controls.Brightness.Available, dim: false, LucideIcon.Sun, controls.Brightness.Available ? $"{controls.Brightness.Percent}%" : Loc.T("n/a"), alpha, layoutPointer);
		float num = Math.Clamp(controls.Volume.Level, 0f, 1f);
		LucideIcon icon = ((controls.Volume.Muted || num <= 0.01f) ? LucideIcon.VolumeX : ((num > 0.5f) ? LucideIcon.Volume : LucideIcon.Volume1));
		DrawTallSlider(canvas, SKRect.Create(rect.Right + 8f, area.Top, 56f, ControlsBlockHeight), IslandHit.VolumeSlider, num, enabled: true, controls.Volume.Muted, icon, controls.Volume.Muted ? Loc.T("Muted") : $"{(int)MathF.Round(num * 100f)}%", alpha, layoutPointer);
		// Two columns of wide tiles (at least 132 dip), Control Center style: the icon circle on the left,
		// a label of up to two lines and an optional status beside it.
		float gridLeft = rect.Right + 8f + 56f + 8f;
		float tileWidth = (area.Right - gridLeft - 8f) / 2f;
		float tileHeight = (ControlsBlockHeight - 16f) / 3f;
		if (panels.Picker.Kind != 0)
		{
			DrawDevicePicker(canvas, new SKRect(gridLeft, area.Top, area.Right, area.Top + ControlsBlockHeight), panels.Picker, alpha);
		}
		else
		{
			IReadOnlyList<ControlTile> readOnlyList = controls.Tiles ?? ControlTiles.Pick(controls.WiFiAvailable, controls.BluetoothAvailable, controls.NightLightAvailable, controls.FocusAssistAvailable, controls.Power.HasBattery);
			for (int j = 0; j < readOnlyList.Count && j < 6; j++)
			{
				DrawControlTile(canvas, Tile(j), readOnlyList[j], controls, alpha, layoutPointer);
			}
		}
		float bottomTop = area.Top + ControlsBlockHeight + 8f;
		// The mixer is a square icon button, so the power modes keep room for their whole names.
		string mixerLabel = Loc.T("Mixer");
		float mixerW = 32f;
		SKRect mixerRect = SKRect.Create(area.Right - mixerW, bottomTop, mixerW, 32f);
		DrawPowerModes(canvas, new SKRect(area.Left, bottomTop, mixerRect.Left - 8f, bottomTop + 32f), controls, alpha, layoutPointer);
		DrawMixerChip(canvas, mixerRect, mixerLabel, alpha, layoutPointer);
		SKRect Tile(int i)
		{
			return SKRect.Create(gridLeft + (float)(i % 2) * (tileWidth + 8f), area.Top + (float)(i / 2) * (tileHeight + 8f), tileWidth, tileHeight);
		}
	}

	private void DrawControlTile(SKCanvas canvas, SKRect rect, ControlTile tile, ControlsState c, float alpha, SKPoint? pointer)
	{
		switch (tile)
		{
		case ControlTile.WiFi:
			DrawToggleTile(canvas, rect, Loc.T("Wi-Fi"), Missing(c.WiFiAvailable), c.WiFi ? LucideIcon.Wifi : LucideIcon.WifiOff, SwitchBlue, c.WiFi, c.WiFiAvailable, IslandHit.WiFiToggle, alpha, pointer);
			break;
		case ControlTile.Bluetooth:
			DrawToggleTile(canvas, rect, Loc.T("Bluetooth"), Missing(c.BluetoothAvailable), LucideIcon.Bluetooth, SwitchBlue, c.Bluetooth, c.BluetoothAvailable, IslandHit.BluetoothToggle, alpha, pointer);
			break;
		case ControlTile.NightLight:
			DrawToggleTile(canvas, rect, Loc.T("Night light"), Missing(c.NightLightAvailable), LucideIcon.Moon, NightAmber, c.NightLight, c.NightLightAvailable, IslandHit.NightLightToggle, alpha, pointer);
			break;
		case ControlTile.Focus:
			DrawToggleTile(canvas, rect, Loc.T("Focus"), Missing(c.FocusAssistAvailable), LucideIcon.BellOff, FocusViolet, c.FocusAssist, c.FocusAssistAvailable, IslandHit.FocusToggle, alpha, pointer);
			break;
		case ControlTile.Mute:
			DrawToggleTile(canvas, rect, Loc.T("Mute"), null, c.Volume.Muted ? LucideIcon.VolumeX : LucideIcon.Volume, DangerRed, c.Volume.Muted, available: true, IslandHit.MuteToggle, alpha, pointer);
			break;
		case ControlTile.Battery:
			DrawBatteryTile(canvas, rect, c, alpha);
			break;
		case ControlTile.Output:
			DrawToggleTile(canvas, rect, Loc.T("Sound"), (c.OutputName.Length > 0) ? c.OutputName : Loc.T("Choose"), LucideIcon.Headphones, SwitchBlue, on: false, available: true, IslandHit.CallOutput, alpha, pointer);
			break;
		case ControlTile.Microphone:
			DrawToggleTile(canvas, rect, Loc.T("Mic"), (!c.Mic.Available) ? Loc.T("No mic") : null, c.Mic.Muted ? LucideIcon.MicOff : LucideIcon.Mic, DangerRed, c.Mic.Muted, c.Mic.Available, IslandHit.MicToggle, alpha, pointer);
			break;
		case ControlTile.Input:
			DrawToggleTile(canvas, rect, Loc.T("Mic input"), (c.InputName.Length > 0) ? c.InputName : Loc.T("Choose"), LucideIcon.Mic, SwitchBlue, on: false, available: true, IslandHit.CallInput, alpha, pointer);
			break;
		}
		// The coloured circle already says on or off; a second line only when it adds something.
		static string? Missing(bool available)
		{
			return available ? null : Loc.T("Not here");
		}
	}

	private void DrawTallSlider(SKCanvas canvas, SKRect rect, IslandHit hit, float level, bool enabled, bool dim, LucideIcon icon, string value, float alpha, SKPoint? pointer)
	{
		float num = (enabled ? HoverK(hit, PressedHit.Kind == hit || Over(pointer, rect)) : 0f);
		float fade = (enabled ? 1f : 0.35f);
		using SKRoundRect rect2 = new SKRoundRect(rect, Round(18f));
		_fill.Color = SKColors.White.WithAlpha((byte)((20f + 8f * num) * alpha * fade));
		canvas.DrawRoundRect(rect2, _fill);
		float num2 = rect.Bottom - rect.Height * Math.Clamp(level, 0f, 1f);
		if (level > 0.001f)
		{
			canvas.Save();
			canvas.ClipRoundRect(rect2, SKClipOperation.Intersect, antialias: true);
			_fill.Color = (dim ? SKColors.White.WithAlpha((byte)(85f * alpha * fade)) : Paper.WithAlpha((byte)(255f * alpha * fade)));
			canvas.DrawRect(new SKRect(rect.Left, num2, rect.Right, rect.Bottom), _fill);
			canvas.Restore();
		}
		bool percent = value.EndsWith("%", StringComparison.Ordinal);
		bool num3 = level > 0.001f && !dim;
		canvas.Save();
		if (num3)
		{
			canvas.ClipRect(new SKRect(rect.Left, rect.Top - 4f, rect.Right, num2));
		}
		Glyph(Paper);
		canvas.Restore();
		if (num3)
		{
			canvas.Save();
			canvas.ClipRect(new SKRect(rect.Left, num2, rect.Right, rect.Bottom + 4f));
			Glyph(Ink);
			canvas.Restore();
		}
		// The value never straddles the fill edge: it sits above the fill in light text, or, once the
		// fill reaches the top, tucks just inside it in dark text, so no glyph is cut in two.
		float baseline = rect.Top + 19f;
		bool inFill = num3 && num2 < baseline + 7f;
		if (inFill)
		{
			baseline = MathF.Max(baseline, num2 + 14f);
		}
		_text.Color = (inFill ? Ink : Paper).WithAlpha((byte)(240f * alpha * fade));
		Text(canvas, value, rect.MidX, baseline, SKTextAlign.Center, percent ? _monoFont : _clockFont, _text);
		if (enabled)
		{
			AddHit(hit, rect);
		}
		void Glyph(SKColor color)
		{
			Lucide.Draw(canvas, icon, rect.MidX, rect.Bottom - 17f, 18f, color.WithAlpha((byte)(255f * alpha * fade)));
		}
	}

	// Quick Controls tile face: 10 dip inner padding, the icon circle on the left, then the label (up to
	// two lines of 12 dip on a 14-dip line) and an optional status line, centred as a block.
	private const float ControlsBlockHeight = 160f;

	private const float TilePad = 10f;

	private const float TileDotRadius = 13f;

	private static SKPoint TileDot(SKRect rect)
	{
		return new SKPoint(rect.Left + TilePad + TileDotRadius, rect.MidY);
	}

	private void DrawTileText(SKCanvas canvas, SKRect rect, string label, SKFont labelFont, string? status, float alpha)
	{
		float left = rect.Left + TilePad + TileDotRadius * 2f + 9f;
		float width = rect.Right - 8f - left;
		bool hasStatus = !string.IsNullOrEmpty(status);
		string[] lines = Wrap(label, labelFont, width, hasStatus ? 2 : 3);
		// Three lines fit the tile: a one-line label leaves two for the status (a long device name).
		string[] statusLines = (hasStatus ? Wrap(status, _clockFont, width, 3 - lines.Length) : Array.Empty<string>());
		int count = lines.Length + statusLines.Length;
		float baseline = rect.MidY - (float)count * 14f / 2f + 10.5f;
		_text.Color = Paper.WithAlpha((byte)(240f * alpha));
		for (int i = 0; i < lines.Length; i++)
		{
			Text(canvas, lines[i], left, baseline, SKTextAlign.Left, labelFont, _text);
			baseline += 14f;
		}
		_text.Color = Secondary(128, alpha);
		for (int j = 0; j < statusLines.Length; j++)
		{
			Text(canvas, statusLines[j], left, baseline, SKTextAlign.Left, _clockFont, _text);
			baseline += 14f;
		}
	}

	private void DrawToggleTile(SKCanvas canvas, SKRect rect, string label, string? state, LucideIcon icon, SKColor tint, bool on, bool available, IslandHit hit, float alpha, SKPoint? pointer)
	{
		float num = (available ? HoverK(hit, Over(pointer, rect)) : 0f);
		float num2 = (available ? PressK(hit, Pressed(hit, pointer, rect)) : 0f);
		float num3 = (available ? 1f : 0.35f);
		canvas.Save();
		float num4 = 1f - 0.05f * num2;
		canvas.Scale(num4, num4, rect.MidX, rect.MidY);
		using SKRoundRect rect2 = new SKRoundRect(rect, Round(16f));
		// Control Center style: the tile itself stays neutral either way; only the circle takes the colour when on.
		_fill.Color = SKColors.White.WithAlpha((byte)((18f + 10f * num) * alpha * num3));
		canvas.DrawRoundRect(rect2, _fill);
		SKPoint c = TileDot(rect);
		_fill.Color = (on ? tint.WithAlpha((byte)(255f * alpha * num3)) : SKColors.White.WithAlpha((byte)(30f * alpha * num3)));
		canvas.DrawCircle(c, TileDotRadius, _fill);
		Lucide.Draw(canvas, icon, c.X, c.Y, 14f, (on ? SKColors.White : Paper).WithAlpha((byte)(255f * alpha * num3)));
		DrawTileText(canvas, rect, label, _clockFont, state, alpha * num3);
		canvas.Restore();
		if (available)
		{
			AddHit(hit, rect);
		}
	}

	private void DrawBatteryTile(SKCanvas canvas, SKRect rect, ControlsState c, float alpha)
	{
		_fill.Color = SKColors.White.WithAlpha((byte)(18f * alpha));
		canvas.DrawRoundRect(rect, Round(16f), _fill);
		SKPoint c2 = TileDot(rect);
		if (!c.Power.HasBattery)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)(26f * alpha));
			canvas.DrawCircle(c2, TileDotRadius, _fill);
			Lucide.Draw(canvas, LucideIcon.Zap, c2.X, c2.Y, 13f, Paper.WithAlpha((byte)(224f * alpha)));
			DrawTileText(canvas, rect, Loc.T("Power"), _clockFont, Loc.T("Mains"), alpha);
		}
		else
		{
			bool flag = c.Power.IsCharging || c.Power.OnAc;
			SKColor sKColor = BatteryColor(c.Power.Percent, flag);
			_fill.Color = sKColor.WithAlpha((byte)(51f * alpha));
			canvas.DrawCircle(c2, TileDotRadius, _fill);
			Lucide.Draw(canvas, flag ? LucideIcon.BatteryCharging : LucideIcon.Battery, c2.X, c2.Y, 14f, sKColor.WithAlpha((byte)(255f * alpha)));
			string text = ((!c.Power.OnAc) ? ((c.BatteryDetail.Length > 0) ? c.BatteryDetail : Loc.T("On battery")) : (c.Power.IsCharging ? Loc.T("Charging") : Loc.T("Plugged in")));
			DrawTileText(canvas, rect, $"{c.Power.Percent}%", _monoFont, text, alpha);
		}
	}

	private void DrawPowerModes(SKCanvas canvas, SKRect row, ControlsState c, float alpha, SKPoint? pointer)
	{
		if (c.PowerMode.Length == 0)
		{
			return;
		}
		int num = PowerMode.Chips.Length;
		int num2 = 0;
		for (int i = 0; i < num; i++)
		{
			if (c.PowerMode == PowerMode.Chips[i].Name || (c.PowerMode == "Better performance" && PowerMode.Chips[i].Name == "Balanced"))
			{
				num2 = i;
			}
		}
		if (_powerThumb < 0f)
		{
			_powerThumb = num2;
		}
		_powerThumb = Ease(_powerThumb, num2, 14f, _frameDt);
		if (Unsettled(_powerThumb, num2))
		{
			Animating = true;
		}
		else
		{
			_powerThumb = num2;
		}
		_fill.Color = SKColors.White.WithAlpha((byte)(16f * alpha));
		canvas.DrawRoundRect(row, Round(13f), _fill);
		// Segments as wide as their words (with equal padding), so a long mode name is never cut; the chosen
		// mode sits on a faint capsule like any segmented control, not a white pill.
		float words = 0f;
		for (int k = 0; k < num; k++)
		{
			words += Measure(_clockFont, Loc.T(PowerMode.Chips[k].Label));
		}
		float pad = MathF.Max(8f, (row.Width - words) / (float)num);
		float squeeze = ((words + pad * (float)num > row.Width) ? MathF.Max(0.3f, (row.Width - pad * (float)num) / words) : 1f);
		Span<float> lefts = stackalloc float[num + 1];
		lefts[0] = row.Left;
		for (int k2 = 0; k2 < num; k2++)
		{
			lefts[k2 + 1] = lefts[k2] + Measure(_clockFont, Loc.T(PowerMode.Chips[k2].Label)) * squeeze + pad;
		}
		int i0 = Math.Clamp((int)MathF.Floor(_powerThumb), 0, num - 1);
		int i1 = Math.Min(num - 1, i0 + 1);
		float tk = Math.Clamp(_powerThumb - (float)i0, 0f, 1f);
		float thumbLeft = lefts[i0] + (lefts[i1] - lefts[i0]) * tk;
		float thumbRight = lefts[i0 + 1] + (lefts[i1 + 1] - lefts[i0 + 1]) * tk;
		SKRect rect = new SKRect(thumbLeft + 3f, row.Top + 3f, thumbRight - 3f, row.Bottom - 3f);
		_fill.Color = SKColors.White.WithAlpha((byte)(38f * alpha));
		canvas.DrawRoundRect(rect, Round(10f), _fill);
		for (int j = 0; j < num; j++)
		{
			SKRect rect2 = new SKRect(lefts[j], row.Top, lefts[j + 1], row.Bottom);
			float num3 = rect2.Width;
			bool flag = MathF.Abs((float)j - _powerThumb) < 0.5f;
			if (!flag)
			{
				DrawHoverSquare(canvas, SKRect.Inflate(rect2, -3f, -3f), 10f, HoverK(IslandHit.PowerModeChip, Over(pointer, rect2), j) * 0.6f, alpha);
			}
			_text.Color = Paper.WithAlpha((byte)((float)(flag ? 255 : 165) * alpha));
			Text(canvas, Ellipsize(Loc.T(PowerMode.Chips[j].Label), _clockFont, num3 - 4f), rect2.MidX, rect2.MidY + 4f, SKTextAlign.Center, _clockFont, _text);
			AddHit(IslandHit.PowerModeChip, rect2, j);
		}
	}

	private void DrawMixerChip(SKCanvas canvas, SKRect rect, string label, float alpha, SKPoint? pointer)
	{
		float hover = HoverK(IslandHit.MixerToggle, Over(pointer, rect));
		float press = PressK(IslandHit.MixerToggle, Pressed(IslandHit.MixerToggle, pointer, rect));
		canvas.Save();
		float scale = 1f - 0.04f * press;
		canvas.Scale(scale, scale, rect.MidX, rect.MidY);
		_fill.Color = SKColors.White.WithAlpha((byte)((18f + 10f * hover) * alpha));
		canvas.DrawRoundRect(rect, Round(13f), _fill);
		if (rect.Width < 60f)
		{
			Lucide.Draw(canvas, LucideIcon.Sliders, rect.MidX, rect.MidY, 15f, Paper.WithAlpha((byte)((215f + 40f * hover) * alpha)));
		}
		else
		{
			Lucide.Draw(canvas, LucideIcon.Sliders, rect.Left + 15f, rect.MidY, 13f, Paper.WithAlpha((byte)((215f + 40f * hover) * alpha)));
			_text.Color = Paper.WithAlpha((byte)((208f + 47f * hover) * alpha));
			Text(canvas, Ellipsize(label, _clockFont, MathF.Max(20f, rect.Width - 32f)), rect.Left + 26f, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
		}
		canvas.Restore();
		AddHit(IslandHit.MixerToggle, rect);
	}

	private void DrawAudioMixer(SKCanvas canvas, SKRect area, ControlsState c, float alpha, SKPoint? pointer)
	{
		string title = Loc.T("App mixer");
		float titleW = Measure(_subtitleFont, title);
		SKRect backRect = SKRect.Create(area.Left - 4f, area.Top, 26f + titleW + 8f, 24f);
		float backHover = HoverK(IslandHit.MixerBack, Over(pointer, backRect));
		DrawHoverSquare(canvas, backRect, 8f, backHover * 0.6f, alpha);
		Lucide.Draw(canvas, LucideIcon.ChevronLeft, area.Left + 6f, area.Top + 12f, 15f, Paper.WithAlpha((byte)((190f + 65f * backHover) * alpha)));
		_text.Color = Paper.WithAlpha((byte)(245f * alpha));
		Text(canvas, title, area.Left + 20f, area.Top + 16f, SKTextAlign.Left, _subtitleFont, _text);
		AddHit(IslandHit.MixerBack, backRect);

		float doneLeft = DrawHeaderWord(canvas, area.Right, area.Top + 12f, Loc.T("Done"), IslandHit.MixerToggle, alpha, pointer);
		IReadOnlyList<AudioMixerEntry> entries = c.Mixer.Entries ?? Array.Empty<AudioMixerEntry>();
		if (entries.Count > 0)
		{
			string countText = Loc.Plural(entries.Count, "1 app", "{0} apps");
			_text.Color = Secondary(135, alpha);
			Text(canvas, countText, doneLeft - 8f, area.Top + 16f, SKTextAlign.Right, _clockFont, _text);
		}

		SKRect listRect = new SKRect(area.Left, area.Top + 28f, area.Right, area.Bottom);
		if (entries.Count == 0)
		{
			_fit = 56f + 84f;
			MixerExtent = default((float, float));
			_mixerTrack = SKRect.Empty;
			_mixerOffset = 0f;
			_mixerPeaks.Clear();
			Lucide.Draw(canvas, LucideIcon.VolumeX, listRect.MidX, listRect.MidY - 12f, 20f, Paper.WithAlpha((byte)(128f * alpha)));
			_text.Color = Secondary(170, alpha);
			Text(canvas, Loc.T("No active audio apps"), listRect.MidX, listRect.MidY + 16f, SKTextAlign.Center, _subtitleFont, _text);
			return;
		}

		float contentH = (float)entries.Count * MixerRowStep - MixerRowGap;
		// The card fits the rows (28 dip of tabs, 28 of header); past its usual height the list scrolls.
		_fit = 56f + contentH;
		MixerExtent = (Content: contentH, Viewport: listRect.Height);
		bool draggingScroll = PressedHit.Kind == IslandHit.MixerScrollbar;
		float clamped = ListScroll.Clamp(c.Mixer.ScrollOffset, contentH, listRect.Height);
		float offset = draggingScroll ? (_mixerOffset = clamped) : EaseStrip(ref _mixerOffset, clamped);
		bool overflows = ListScroll.Overflows(contentH, listRect.Height);
		if (!overflows)
		{
			_mixerTrack = SKRect.Empty;
		}

		SKRect clip = new SKRect(listRect.Left - 4f, listRect.Top - 2f, listRect.Right + 4f, listRect.Bottom + 2f);
		canvas.Save();
		canvas.ClipRect(clip);
		if (overflows)
		{
			canvas.SaveLayer(clip, null);
		}
		for (int i = 0; i < entries.Count; i++)
		{
			float rowTop = listRect.Top + (float)i * MixerRowStep - offset;
			if (!(rowTop > clip.Bottom) && !(rowTop + MixerRowHeight < clip.Top))
			{
				SKRect row = SKRect.Create(listRect.Left, rowTop, listRect.Width, MixerRowHeight);
				DrawMixerRow(canvas, row, listRect, entries[i], i, c, alpha, pointer);
			}
		}
		if (overflows)
		{
			FadeListEdges(canvas, clip, offset > 1f, offset < ListScroll.Max(contentH, listRect.Height) - 1f);
			canvas.Restore();
		}
		canvas.Restore();
		if (overflows)
		{
			DrawMixerScrollbar(canvas, listRect, offset, contentH, alpha, pointer, draggingScroll);
		}
		if (_mixerPeaks.Count > Math.Max(32, entries.Count * 2))
		{
			_liveMixerKeys.Clear();
			for (int k = 0; k < entries.Count; k++)
			{
				_liveMixerKeys.Add(entries[k].Key);
			}
			_liveMixerKeys.IntersectWith(_mixerPeaks.Keys);
			foreach (string key in _mixerPeaks.Keys.ToList())
			{
				if (!_liveMixerKeys.Contains(key))
				{
					_mixerPeaks.Remove(key);
				}
			}
		}
	}

	private void DrawMixerRow(SKCanvas canvas, SKRect row, SKRect listRect, AudioMixerEntry entry, int index, ControlsState c, float alpha, SKPoint? pointer)
	{
		bool isDraggingThis = string.Equals(c.Mixer.DraggingKey, entry.Key, StringComparison.Ordinal) || (PressedHit.Kind == IslandHit.MixerVolume && PressedHit.Index == index);
		_fill.Color = SKColors.White.WithAlpha((byte)((isDraggingThis ? 26f : 16f) * alpha));
		canvas.DrawRoundRect(row, Round(12f), _fill);

		byte alphaByte = (byte)(255f * alpha);
		SKRect iconRect = SKRect.Create(row.Left + 8f, row.MidY - 13f, 26f, 26f);
		SKImage? icon = c.MixerIcon?.Invoke(entry.Key);
		if (icon != null)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)(20f * alpha));
			canvas.DrawRoundRect(iconRect, Round(7f), _fill);
			SKRect inner = SKRect.Inflate(iconRect, -2f, -2f);
			canvas.Save();
			canvas.ClipRoundRect(inner, Round(5f), SKClipOperation.Intersect, antialias: true);
			canvas.DrawImage(icon, CoverFit(icon, inner), ArtSampling, ImagePaint(SKColors.White.WithAlpha(alphaByte)));
			canvas.Restore();
		}
		else if (entry.IsSystemSounds)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)(22f * alpha));
			canvas.DrawRoundRect(iconRect, Round(7f), _fill);
			Lucide.Draw(canvas, LucideIcon.Bell, iconRect.MidX, iconRect.MidY, 14f, Paper.WithAlpha((byte)(210f * alpha)));
		}
		else
		{
			// No icon to be had (the app's file is out of reach): a neutral tile with the app's
			// generic window glyph, not a coloured letter.
			_fill.Color = SKColors.White.WithAlpha((byte)(22f * alpha));
			canvas.DrawRoundRect(iconRect, Round(7f), _fill);
			Lucide.Draw(canvas, LucideIcon.AppWindow, iconRect.MidX, iconRect.MidY, 14f, Paper.WithAlpha((byte)(190f * alpha)));
		}

		// Row: icon, name, slider, mute. The app's live level shows as a brighter run inside the slider's
		// fill rather than as a separate meter, and the percentage appears only while dragging.
		SKRect muteRect = SKRect.Create(row.Right - 8f - 24f, row.MidY - 12f, 24f, 24f);
		float nameLeft = iconRect.Right + 10f;
		float sliderRight = muteRect.Left - 12f;
		float sliderLeft = sliderRight - 150f;
		float level = float.IsFinite(entry.Volume) ? Math.Clamp(entry.Volume, 0f, 1f) : 0f;
		float readout = HoverK(IslandHit.MixerVolume, isDraggingThis, -1 - index);
		float readoutWidth = (readout > 0.01f) ? (Measure(_monoFont, "100%") + 10f) : 0f;
		float nameWidth = MathF.Max(40f, sliderLeft - 14f - nameLeft - readoutWidth * readout);
		string displayName = entry.IsSystemSounds ? Loc.T("System Sounds") : entry.Name;
		_text.Color = Paper.WithAlpha((byte)((entry.Muted ? 140f : 242f) * alpha));
		Text(canvas, Ellipsize(displayName, _clockFont, nameWidth), nameLeft, row.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
		if (readout > 0.01f)
		{
			int pct = Math.Clamp((int)MathF.Round(level * 100f), 0, 100);
			_text.Color = (entry.Muted ? DangerRed : Paper).WithAlpha((byte)(220f * readout * alpha));
			Text(canvas, PercentStrings[pct], sliderLeft - 12f, row.MidY + 4f, SKTextAlign.Right, _monoFont, _text);
		}

		float rawPeak = float.IsFinite(entry.Peak) ? Math.Clamp(entry.Peak, 0f, 1f) : 0f;
		float peak = EaseMixerPeak(entry.Key, entry.Muted ? 0f : rawPeak);

		SKRect sliderHit = SKRect.Intersect(new SKRect(sliderLeft - 6f, row.Top + 4f, sliderRight + 6f, row.Bottom - 4f), listRect);
		bool overSlider = !sliderHit.IsEmpty && (isDraggingThis || Over(pointer, sliderHit));
		float sliderHover = HoverK(IslandHit.MixerVolume, overSlider, index);
		float trackH = 4f + 2f * sliderHover;
		SKRect trackRect = new SKRect(sliderLeft, row.MidY - trackH / 2f, sliderRight, row.MidY + trackH / 2f);
		_fill.Color = SKColors.White.WithAlpha((byte)(38f * alpha));
		canvas.DrawRoundRect(trackRect, trackH / 2f, _fill);
		if (level > 0.001f)
		{
			_fill.Color = Paper.WithAlpha((byte)((entry.Muted ? 80f : 150f) * alpha));
			canvas.DrawRoundRect(new SKRect(sliderLeft, trackRect.Top, sliderLeft + MathF.Max(trackH, trackRect.Width * level), trackRect.Bottom), trackH / 2f, _fill);
			float live = level * peak;
			if (live > 0.005f)
			{
				_fill.Color = Paper.WithAlpha((byte)(255f * alpha));
				canvas.DrawRoundRect(new SKRect(sliderLeft, trackRect.Top, sliderLeft + MathF.Max(trackH, trackRect.Width * live), trackRect.Bottom), trackH / 2f, _fill);
			}
		}
		float thumbX = sliderLeft + trackRect.Width * level;
		float thumbR = 4.5f + 1.5f * sliderHover;
		_fill.Color = Theme.Pill.WithAlpha(alphaByte);
		canvas.DrawCircle(thumbX, row.MidY, thumbR + 1.5f, _fill);
		_fill.Color = (entry.Muted ? Paper.WithAlpha((byte)(150f * alpha)) : Paper.WithAlpha(alphaByte));
		canvas.DrawCircle(thumbX, row.MidY, thumbR, _fill);
		if (!sliderHit.IsEmpty)
		{
			AddHit(IslandHit.MixerVolume, sliderHit, index);
		}

		SKRect muteHit = SKRect.Intersect(SKRect.Inflate(muteRect, 2f, 4f), listRect);
		float muteHover = HoverK(IslandHit.MixerMute, !muteHit.IsEmpty && Over(pointer, muteHit), index);
		if (entry.Muted)
		{
			_fill.Color = DangerRed.WithAlpha((byte)((42f + 18f * muteHover) * alpha));
			canvas.DrawRoundRect(muteRect, Round(7f), _fill);
		}
		else
		{
			DrawHoverSquare(canvas, muteRect, 7f, muteHover * 0.6f, alpha);
		}
		LucideIcon muteIcon = entry.Muted ? LucideIcon.VolumeX : ((level > 0.5f) ? LucideIcon.Volume : LucideIcon.Volume1);
		Lucide.Draw(canvas, muteIcon, muteRect.MidX, muteRect.MidY, 14f, (entry.Muted ? DangerRed : Paper).WithAlpha((byte)((entry.Muted ? 255f : (185f + 70f * muteHover)) * alpha)));
		if (!muteHit.IsEmpty)
		{
			AddHit(IslandHit.MixerMute, muteHit, index);
		}
	}

	private void DrawMixerScrollbar(SKCanvas canvas, SKRect list, float offset, float content, float alpha, SKPoint? pointer, bool dragging)
	{
		// Inset 4 dip more than before and short of the card's rounded corner.
		_mixerTrack = new SKRect(list.Right + 1f, list.Top + 4f, list.Right + 4f, list.Bottom - 14f);
		SKRect hitRect = new SKRect(list.Right - 3f, list.Top, list.Right + 9f, list.Bottom);
		float hover = HoverK(IslandHit.MixerScrollbar, dragging || Over(pointer, hitRect));
		ScrollThumb thumb = ListScroll.Thumb(offset, content, list.Height, _mixerTrack.Height, 18f);
		float w = 3f + 2f * hover;
		float x = _mixerTrack.MidX - w / 2f;
		if (hover > 0.01f)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)(18f * hover * alpha));
			canvas.DrawRoundRect(SKRect.Create(x, _mixerTrack.Top, w, _mixerTrack.Height), w / 2f, _fill);
		}
		_fill.Color = Paper.WithAlpha((byte)((69f + 85f * hover) * alpha));
		canvas.DrawRoundRect(SKRect.Create(x, _mixerTrack.Top + thumb.Start, w, thumb.Length), w / 2f, _fill);
		AddHit(IslandHit.MixerScrollbar, hitRect);
	}

	public float MixerScrollDrag(float pressY, float y, float startOffset)
	{
		var (content, viewport) = MixerExtent;
		float travel = Unzoom(0f, y).Y - Unzoom(0f, pressY).Y;
		return ListScroll.Drag(startOffset, travel, content, viewport, _mixerTrack.Height, 18f);
	}

	public float MixerScrollPage(float y, float offset)
	{
		var (content, viewport) = MixerExtent;
		if (_mixerTrack.IsEmpty)
		{
			return offset;
		}
		float py = Unzoom(0f, y).Y - _mixerTrack.Top;
		ScrollThumb thumb = ListScroll.Thumb(offset, content, viewport, _mixerTrack.Height, 18f);
		if (py < thumb.Start)
		{
			return ListScroll.Page(offset, towardEnd: false, content, viewport);
		}
		if (py > thumb.Start + thumb.Length)
		{
			return ListScroll.Page(offset, towardEnd: true, content, viewport);
		}
		return ListScroll.Clamp(offset, content, viewport);
	}

	private float EaseMixerPeak(string key, float target)
	{
		if (!_mixerPeaks.TryGetValue(key, out float current))
		{
			_mixerPeaks[key] = target;
			return target;
		}
		if (ReduceMotion)
		{
			_mixerPeaks[key] = target;
			return target;
		}
		float rate = (target >= current) ? 24f : 10f;
		float next = Ease(current, target, rate, _frameDt);
		if (Unsettled(next, target))
		{
			Animating = true;
		}
		else
		{
			next = target;
		}
		_mixerPeaks[key] = next;
		return next;
	}

	private static string MonogramChar(string name)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return "•";
		}
		char ch = char.ToUpperInvariant(name[0]);
		return (ch < UpperAsciiChars.Length) ? UpperAsciiChars[ch] : ch.ToString();
	}

	private void DrawSlider(SKCanvas canvas, IslandHit hit, float left, float right, float cy, float level, bool enabled, float alpha, bool dim = false)
	{
		float num = ((!enabled) ? 0.35f : (dim ? 0.45f : 1f));
		SKRect rect = new SKRect(left, cy - 2.5f, right, cy + 2.5f);
		_fill.Color = TrackColor.WithAlpha((byte)(51f * alpha * num));
		canvas.DrawRoundRect(rect, 2.5f, _fill);
		float num2 = left + (right - left) * Math.Clamp(level, 0f, 1f);
		if (num2 > left)
		{
			_fill.Color = Paper.WithAlpha((byte)(255f * alpha * num));
			canvas.DrawRoundRect(new SKRect(left, rect.Top, num2, rect.Bottom), 2.5f, _fill);
		}
		_fill.Color = Theme.Pill.WithAlpha((byte)(255f * alpha * num));
		canvas.DrawCircle(num2, cy, 9.5f, _fill);
		_fill.Color = Paper.WithAlpha((byte)(255f * alpha * num));
		canvas.DrawCircle(num2, cy, 7f, _fill);
		if (enabled)
		{
			AddHit(hit, new SKRect(left - 7f, cy - 14f, right + 7f, cy + 14f));
		}
	}

	private void DrawSwitchChip(SKCanvas canvas, SKRect chip, string label, bool on, bool available, IslandHit hit, float alpha)
	{
		DrawChipFace(canvas, chip, label, on, available ? 1f : 0.35f, alpha);
		if (available)
		{
			AddHit(hit, chip);
		}
	}

	private void DrawChipFace(SKCanvas canvas, SKRect chip, string label, bool on, float fade, float alpha)
	{
		float radius = MathF.Min(chip.Height / 2f, 12f);
		if (on)
		{
			_fill.Color = Paper.WithAlpha((byte)(255f * alpha * fade));
			canvas.DrawRoundRect(chip, Round(radius), _fill);
		}
		else
		{
			DrawHairline(canvas, chip, radius, alpha * fade);
		}
		_text.Color = (on ? Ink : Paper).WithAlpha((byte)((float)(on ? 255 : 230) * alpha * fade));
		Text(canvas, label, chip.MidX, chip.MidY + 4f, SKTextAlign.Center, _clockFont, _text);
	}

	private void DrawHairline(SKCanvas canvas, SKRect rect, float radius, float alpha)
	{
		_stroke.StrokeWidth = 1f;
		_stroke.Color = Paper.WithAlpha((byte)(46f * alpha));
		canvas.DrawRoundRect(SKRect.Inflate(rect, -0.5f, -0.5f), Round(radius), _stroke);
	}

	private void DrawSunGlyph(SKCanvas canvas, float cx, float cy, float alpha)
	{
		Lucide.Draw(canvas, LucideIcon.Sun, cx, cy, 18f, Paper.WithAlpha((byte)(255f * alpha)));
	}

	private void DrawSpeakerGlyph(SKCanvas canvas, float left, float cy, bool muted, float level, float alpha)
	{
		LucideIcon icon = (muted ? LucideIcon.VolumeX : ((level > 0.66f) ? LucideIcon.Volume : ((level > 0.01f) ? LucideIcon.Volume1 : LucideIcon.VolumeX)));
		Lucide.Draw(canvas, icon, left + 7f, cy, 18f, Paper.WithAlpha((byte)(255f * alpha)));
	}

	public float SliderAt(IslandHit kind, float xDip, float yDip)
	{
		SKPoint sKPoint = Unzoom(xDip, yDip);
		foreach (var (hit, sKRect) in _hits)
		{
			if (hit.Kind == kind)
			{
				if (TallSliders.Contains(kind))
				{
					return Math.Clamp(1f - (sKPoint.Y - sKRect.Top) / sKRect.Height, 0f, 1f);
				}
				float pad = ((kind == IslandHit.MixerVolume) ? 6f : 7f);
				return Math.Clamp((sKPoint.X - (sKRect.Left + pad)) / MathF.Max(1f, sKRect.Width - pad * 2f), 0f, 1f);
			}
		}
		return -1f;
	}

	public float SliderAt(Hit target, float xDip, float yDip)
	{
		SKPoint sKPoint = Unzoom(xDip, yDip);
		foreach (var (hit, sKRect) in _hits)
		{
			if (hit.Kind == target.Kind && hit.Index == target.Index)
			{
				if (TallSliders.Contains(target.Kind))
				{
					return Math.Clamp(1f - (sKPoint.Y - sKRect.Top) / sKRect.Height, 0f, 1f);
				}
				float pad = ((target.Kind == IslandHit.MixerVolume) ? 6f : 7f);
				return Math.Clamp((sKPoint.X - (sKRect.Left + pad)) / MathF.Max(1f, sKRect.Width - pad * 2f), 0f, 1f);
			}
		}
		return -1f;
	}

	private void DrawExportPill(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		if (panels.Exports.Count != 0)
		{
			ExportProgress exportProgress = panels.Exports[0];
			float num = island.Left + 20f;
			float midY = island.MidY;
			DrawFilmGlyph(canvas, num, midY, 8f, alpha);
			string text = ((exportProgress.BytesPerSecond > 0.0) ? (StatsService.FormatRate(exportProgress.BytesPerSecond) + "  " + ExportTracker.FormatElapsed(exportProgress.Elapsed)) : ExportTracker.FormatElapsed(exportProgress.Elapsed));
			_text.Color = Secondary(153, alpha);
			float num2 = Measure(_clockFont, text);
			Text(canvas, text, island.Right - 14f, midY + 4f, SKTextAlign.Right, _clockFont, _text);
			string text2 = ((panels.Exports.Count > 1) ? $"{panels.Exports.Count} exports" : exportProgress.Name);
			float num3 = num + 14f;
			_text.Color = Paper.WithAlpha((byte)(255f * alpha));
			string text3 = DownloadTracker.FormatSize(exportProgress.Bytes);
			float num4 = Measure(_clockFont, text3);
			Text(canvas, Ellipsize(text2, _subtitleFont, island.Right - 22f - num2 - num4 - 8f - num3), num3, midY + 5f, SKTextAlign.Left, _subtitleFont, _text);
			_text.Color = Secondary(153, alpha);
			Text(canvas, text3, island.Right - 22f - num2, midY + 4f, SKTextAlign.Right, _clockFont, _text);
		}
	}

	private void DrawFilmGlyph(SKCanvas canvas, float cx, float cy, float r, float alpha)
	{
		Lucide.Draw(canvas, LucideIcon.Video, cx, cy, r * 2.1f, Accent.WithAlpha((byte)(240f * alpha)));
	}

	private void DrawColorHud(SKCanvas canvas, SKRect island, float alpha, HudContent hud)
	{
		byte alpha2 = (byte)(255f * alpha);
		ScreenColor color = hud.Color;
		float midY = island.MidY;
		SKRect rect = SKRect.Create(island.Left + 12f, midY - 9f, 18f, 18f);
		_fill.Color = new SKColor(color.R, color.G, color.B, alpha2);
		canvas.DrawRoundRect(rect, Round(6f), _fill);
		_stroke.StrokeWidth = 1f;
		_stroke.Color = Paper.WithAlpha((byte)(80f * alpha));
		canvas.DrawRoundRect(rect, Round(6f), _stroke);
		_text.Color = Accent.WithAlpha((byte)(192f * alpha));
		string text = Loc.T("copied");
		float num = Measure(_clockFont, text);
		Text(canvas, text, island.Right - 14f, midY + 4f, SKTextAlign.Right, _clockFont, _text);
		float num2 = rect.Right + 10f;
		_text.Color = Paper.WithAlpha(alpha2);
		Text(canvas, color.Hex, num2, midY + 5f, SKTextAlign.Left, _subtitleFont, _text);
		num2 += Measure(_subtitleFont, color.Hex) + 10f;
		_text.Color = Secondary(160, alpha);
		Text(canvas, Ellipsize($"rgb({color.R},{color.G},{color.B})", _clockFont, island.Right - 22f - num - num2), num2, midY + 4f, SKTextAlign.Left, _clockFont, _text);
	}

	private SKColor Secondary(int level, float alpha)
	{
		// Tertiary text never drops under what keeps 4.5:1 (WCAG 1.4.3) on this surface: 53% (135/255) on
		// the opaque pills (black 5.2:1, graphite 5.0, the soft colours 4.6 to 4.9); on the see-through ones
		// 60% (153), the level Theme.LegibleTint keeps at 4.5:1 over a bright desktop.
		level = Math.Max(level, Theme.Glass ? 153 : 135);
		return TextSecondary.WithAlpha((byte)((float)(HighContrast ? Math.Max(level, 224) : level) * alpha));
	}

	private float _legibleTint = float.NaN;

	// The see-through surfaces' tint alpha, raised over a bright backdrop by Theme.LegibleTint and glided
	// over about 400 ms so a backdrop change never makes it flicker. 0 when there is nothing to raise.
	private float LegibleTintAlpha(GlassBackdrop? backdrop)
	{
		if ((object)backdrop == null || Theme.Pill.Alpha == byte.MaxValue)
		{
			_legibleTint = float.NaN;
			return 0f;
		}
		// The backdrop's luminance is a mean of gamma-encoded values; LegibleTint wants relative (linear) luminance.
		float encoded = Math.Clamp(backdrop.Luminance, 0f, 1f);
		float linear = ((encoded <= 0.04045f) ? (encoded / 12.92f) : MathF.Pow((encoded + 0.055f) / 1.055f, 2.4f));
		float target = (float)(int)Theme.LegibleTint(Theme.Pill, Theme.Name, linear).Alpha / 255f;
		if (float.IsNaN(_legibleTint) || ReduceMotion || _offscreen)
		{
			_legibleTint = target;
		}
		else
		{
			_legibleTint += (target - _legibleTint) * (1f - MathF.Exp(0f - _frameDt / 0.13f));
			if (MathF.Abs(_legibleTint - target) > 0.002f)
			{
				Animating = true;
			}
			else
			{
				_legibleTint = target;
			}
		}
		return MathF.Round(_legibleTint * 255f) / 255f;
	}

	// Height of the open card's content (from the card's top), set by the panels that size to it.
	private float _fit = float.NaN;

	private void FitTo(SKRect island, float contentBottom)
	{
		_fit = contentBottom - island.Top;
	}

	private sealed record UiCultureCache(string Key, CultureInfo Culture);

	private static UiCultureCache? _uiCulture;

	// Day and month names in the island's language, not the Windows region's (as Settings' preview does);
	// the region's own culture stays when both are the same language. Week start and 12/24-hour time keep
	// following the region.
	internal static CultureInfo UiCulture
	{
		get
		{
			CultureInfo region = CultureInfo.CurrentCulture;
			string key = Loc.Current.Code + "|" + region.Name;
			UiCultureCache? cache = _uiCulture;
			if (cache != null && cache.Key == key)
			{
				return cache.Culture;
			}
			CultureInfo culture;
			try
			{
				CultureInfo language = CultureInfo.GetCultureInfo(Loc.Current.Code);
				culture = (string.Equals(language.TwoLetterISOLanguageName, region.TwoLetterISOLanguageName, StringComparison.OrdinalIgnoreCase) ? region : language);
			}
			catch (CultureNotFoundException)
			{
				culture = region;
			}
			_uiCulture = new UiCultureCache(key, culture);
			return culture;
		}
	}

	// Short day name in the island's language, without the abbreviation dot some languages add ("So.").
	private static string ShortDay(DateTimeOffset at)
	{
		CultureInfo culture = UiCulture;
		return culture.DateTimeFormat.GetAbbreviatedDayName(at.DayOfWeek).TrimEnd('.').ToUpper(culture);
	}

	private static string ShortMonth(DateTimeOffset at)
	{
		CultureInfo culture = UiCulture;
		return culture.DateTimeFormat.GetAbbreviatedMonthName(at.Month).TrimEnd('.').ToUpper(culture);
	}

	private SKPaint ImagePaint(SKColor color)
	{
		_imagePaint.Color = color;
		return _imagePaint;
	}

	private SKPaint BlurPaint(float sigma, SKColor color)
	{
		int num = Math.Max(1, (int)MathF.Round(sigma * 4f));
		if (!_blurs.TryGetValue(num, out SKMaskFilter value))
		{
			if (_blurs.Count >= 64)
			{
				ForgetBlurs();
			}
			value = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, (float)num / 4f);
			_blurs[num] = value;
		}
		_blurPaint.MaskFilter = value;
		_blurPaint.Color = color;
		return _blurPaint;
	}

	private void ForgetBlurs()
	{
		_blurPaint.MaskFilter = null;
		foreach (SKMaskFilter value in _blurs.Values)
		{
			value.Dispose();
		}
		_blurs.Clear();
	}

	public IslandRenderer(IslandMetrics metrics)
	{
		_m = metrics;
		ReloadFonts();
		_highlight = new SKPaint
		{
			IsAntialias = true,
			Style = SKPaintStyle.Stroke,
			StrokeWidth = 1f,
			Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 20)
		};
	}

	private float Zoom(IslandModel model)
	{
		return 1f + (OpenScale - 1f) * model.ExpandProgress;
	}

	private static SKRect EdgeShapeRect(SKRect rect)
	{
		return rect;
	}

	private SKPoint Anchor(SKRect rect, float stageWidthDip)
	{
		return Side switch
		{
			IslandSide.Left => new SKPoint(rect.Left, rect.MidY), 
			IslandSide.Right => new SKPoint(rect.Right, rect.MidY), 
			_ => new SKPoint(stageWidthDip / 2f, rect.Top), 
		};
	}

	public SKRect IslandRect(IslandModel model, float stageWidthDip)
	{
		SKRect sKRect = LayoutRect(model, stageWidthDip);
		float num = Zoom(model);
		if (num == 1f)
		{
			return sKRect;
		}
		SKPoint sKPoint = Anchor(sKRect, stageWidthDip);
		return new SKRect(sKPoint.X + (sKRect.Left - sKPoint.X) * num, sKPoint.Y + (sKRect.Top - sKPoint.Y) * num, sKPoint.X + (sKRect.Right - sKPoint.X) * num, sKPoint.Y + (sKRect.Bottom - sKPoint.Y) * num);
	}

	public SKRect RestingRect(float width, float height, float gap, float stageWidthDip)
	{
		if (!Vertical)
		{
			return SKRect.Create((stageWidthDip - width) / 2f, 0f, width, gap + height);
		}
		float y = SidePlacement.Along(SideCentreY, height, StageHeightDip, _m.SideMargin);
		if (Side != IslandSide.Left)
		{
			return SKRect.Create(stageWidthDip - _m.StagePadding - gap - width, y, gap + width, height);
		}
		return SKRect.Create(_m.StagePadding, y, gap + width, height);
	}

	public (SKRect Rect, float Radius, bool Notch, bool Visible) VisibleOutline(IslandModel model, float stageWidthDip)
	{
		SKRect sKRect = IslandRect(model, stageWidthDip);
		bool item = model.Mode != IslandMode.Hidden || !ShrunkAway(sKRect);
		float item2 = MathF.Min(model.CornerRadius * Zoom(model), MathF.Min(sKRect.Width, sKRect.Height) / 2f);
		return (Rect: sKRect, Radius: item2, Notch: NotchFlare(model) > 0.01f, Visible: item);
	}

	private SKPoint Unzoom(float xDip, float yDip)
	{
		if (_zoom != 1f)
		{
			return new SKPoint(_zoomAnchor.X + (xDip - _zoomAnchor.X) / _zoom, _zoomAnchor.Y + (yDip - _zoomAnchor.Y) / _zoom);
		}
		return new SKPoint(xDip, yDip);
	}

	private SKRect LayoutRect(IslandModel model, float stageWidthDip)
	{
		float num = model.Width * model.PopScale;
		float num2 = model.Height * model.PopScale;
		float num3 = ((model.Notch && model.EdgeOffset < 1f) ? 0f : model.EdgeOffset);
		if (Vertical)
		{
			float num4 = SidePlacement.Along(SideCentreY, num2, StageHeightDip, _m.SideMargin);
			float num5 = ((Side == IslandSide.Left) ? (_m.StagePadding + num3) : (stageWidthDip - _m.StagePadding - num3 - num));
			return new SKRect(num5, num4, num5 + num, num4 + num2);
		}
		float num6 = (stageWidthDip - num) / 2f;
		return new SKRect(num6, num3, num6 + num, num3 + num2);
	}

	public Hit HitTest(float xDip, float yDip)
	{
		SKPoint sKPoint = Unzoom(xDip, yDip);
		float x = sKPoint.X;
		yDip = sKPoint.Y;
		xDip = x;
		Hit result = Hit.None;
		for (int num = _hits.Count - 1; num >= 0; num--)
		{
			var (hit, sKRect) = _hits[num];
			if (sKRect.Contains(xDip, yDip))
			{
				if (hit.Kind != IslandHit.Body)
				{
					return hit;
				}
				result = hit;
			}
		}
		// Small glyphs (a 16 or 18 dip close cross, a pin, a chip) answer within 24 × 24 dip round their
		// centre (WCAG 2.5.8) wherever nothing else is under the pointer; the nearest one wins.
		float best = float.MaxValue;
		for (int num2 = _hits.Count - 1; num2 >= 0; num2--)
		{
			var (hit2, rect) = _hits[num2];
			if (hit2.Kind == IslandHit.Body || (rect.Width >= MinTarget && rect.Height >= MinTarget))
			{
				continue;
			}
			float growX = Math.Max(0f, (MinTarget - rect.Width) / 2f);
			float growY = Math.Max(0f, (MinTarget - rect.Height) / 2f);
			if (SKRect.Inflate(rect, growX, growY).Contains(xDip, yDip))
			{
				float dx = xDip - rect.MidX;
				float dy = yDip - rect.MidY;
				float d = dx * dx + dy * dy;
				if (d < best)
				{
					best = d;
					result = hit2;
				}
			}
		}
		return result;
	}

	private const float MinTarget = 24f;

	public double ProgressAt(float xDip)
	{
		xDip = Unzoom(xDip, 0f).X;
		foreach (var (hit, sKRect) in _hits)
		{
			if (hit.Kind == IslandHit.Progress)
			{
				return Math.Clamp((xDip - sKRect.Left) / sKRect.Width, 0f, 1f);
			}
		}
		return -1.0;
	}

	private void AddHit(IslandHit kind, SKRect rect, int index = 0)
	{
		_hits.Add((new Hit(kind, index), rect));
	}

	private IslandSurface SurfaceFor(IslandModel model)
	{
		return StripLook.Surface(StripBackdrop, Theme.Glass, model.OverlayActive, model.Mode == IslandMode.Overlay, SolidOverGame);
	}

	public void NoteSurface(IslandModel model)
	{
		_clearSurface = SurfaceFor(model) == IslandSurface.Clear;
	}

	private float Round(float radius)
	{
		return radius * _roundness;
	}

	public void Draw(SKCanvas canvas, float scale, float stageWidthDip, IslandModel model, MediaSnapshot media, SKImage? artwork, HudContent hud, PanelContent panels, DateTimeOffset now, double seconds)
	{
		TickFeel(seconds);
		ForgetFeel(model.Panel);
		_roundness = Math.Clamp(model.CornerRoundness, 0f, 1f);
		_hits.Clear();
		int count = canvas.Save();
		try
		{
			DrawFrame(canvas, scale, stageWidthDip, model, media, artwork, hud, panels, now, seconds);
		}
		finally
		{
			canvas.RestoreToCount(count);
			_fill.Shader = null;
			_stroke.PathEffect = null;
		}
	}

	private void DrawFrame(SKCanvas canvas, float scale, float stageWidthDip, IslandModel model, MediaSnapshot media, SKImage? artwork, HudContent hud, PanelContent panels, DateTimeOffset now, double seconds)
	{
		canvas.Scale(scale);
		SKRect sKRect = LayoutRect(model, stageWidthDip);
		_zoom = Zoom(model);
		_zoomAnchor = Anchor(sKRect, stageWidthDip);
		if (_zoom != 1f)
		{
			canvas.Scale(_zoom, _zoom, _zoomAnchor.X, _zoomAnchor.Y);
		}
		if (model.Mode == IslandMode.Hidden && ShrunkAway(sKRect))
		{
			return;
		}
		float cornerRadius = model.CornerRadius;
		float num = NotchFlare(model);
		SKRect rect = EdgeShapeRect(sKRect);
		SKPath sKPath = CachedPill(ref _shapePath, ref _shapeFor, rect, cornerRadius, num, Side);
		AddHit(IslandHit.Body, sKRect);
		IslandSurface islandSurface = SurfaceFor(model);
		_clearSurface = islandSurface == IslandSurface.Clear;
		bool flag = islandSurface == IslandSurface.Black;
		bool flag2 = Theme.Glass && islandSurface == IslandSurface.Theme;
		float flat = (flag2 ? Math.Clamp(FlatGlass, 0f, 1f) : 0f);
		if (!_clearSurface && (!flag2 || flat >= 0.999f || !DrawLiquidGlass(canvas, sKPath, rect, cornerRadius, num)))
		{
			_fill.Color = (flag ? StripBlack : ((flat > 0f) ? Theme.Pill.WithAlpha((byte)((float)(int)Theme.Pill.Alpha + (255f - (float)(int)Theme.Pill.Alpha) * flat)) : Theme.Pill));
			if (!flag && Theme.Glass && islandSurface == IslandSurface.Theme)
			{
				// A see-through tint over a bright backdrop: no thinner than legible text needs.
				float legible = LegibleTintAlpha(GlassBackdrop);
				if (legible * 255f > (float)(int)_fill.Color.Alpha)
				{
					_fill.Color = _fill.Color.WithAlpha((byte)(legible * 255f));
				}
			}
			canvas.DrawPath(sKPath, _fill);
			if (flag2)
			{
				DrawGlassSheen(canvas, sKPath, rect);
			}
		}
		else if (!_clearSurface && flat > 0f)
		{
			// Resource saver, on the way to (or back from) the flat fill: the theme's tint, opaque, fades over the glass.
			_fill.Color = Theme.Pill.WithAlpha((byte)(255f * flat));
			canvas.DrawPath(sKPath, _fill);
			DrawGlassSheen(canvas, sKPath, rect, fromTop: false, strength: flat);
		}
		canvas.Save();
		canvas.ClipPath(sKPath, SKClipOperation.Intersect, antialias: true);
		if (model.Mode == IslandMode.Expanded)
		{
			DrawThemeAmbience(canvas, sKRect, model.ExpandProgress);
		}
		SyncSparkles(model, hud);
		bool flag3 = model.Panel == CardPanel.Media || model.Mode != IslandMode.Expanded;
		if (DrawAssistantIfActive(canvas, sKRect, sKPath, model, seconds))
		{
		}
		else if (model.Locked)
		{
			if (model.CompactContentAlpha > 0.001f && model.Mode == IslandMode.Compact)
			{
				if (Vertical)
				{
					DrawTrialUpright(canvas, sKRect, model.CompactContentAlpha);
				}
				else
				{
					DrawTrialPill(canvas, sKRect, model.CompactContentAlpha);
				}
			}
		}
		else if (model.Mode == IslandMode.Overlay || (model.Mode != IslandMode.Expanded && model.OverlayActive && model.HudProgress < 0.999f))
		{
			DrawOverlay(canvas, sKRect, model, panels, now, stageWidthDip - _m.StagePadding * 2f);
		}
		else if (media.HasSession && model.HudProgress < 0.999f)
		{
			bool flag4 = model.RestsOnFace && panels.Idle.Face != IdleFaceKind.Empty;
			float num2 = IslandArt.Alpha(flag4, model.Panel == CardPanel.Media, flag3, model.ExpandProgress, model.CompactContentAlpha, model.HudProgress);
			SyncMusic(model, media, artwork);
			DrawMusicBackdrop(canvas, sKRect, model, flag3, flag4);
			if (num2 > 0.001f)
			{
				DrawArtwork(canvas, sKRect, model, artwork, num2);
			}
			if (model.CompactContentAlpha > 0.001f)
			{
				if (flag4)
				{
					DrawRestingFace(canvas, sKRect, model.CompactContentAlpha, panels, now);
				}
				else
				{
					DrawCompact(canvas, sKRect, model, media, panels, seconds);
				}
			}
			if (model.ExpandedContentAlpha > 0.001f && flag3)
			{
				DrawExpanded(canvas, sKRect, model, media, now);
			}
		}
		else if (!media.HasSession && model.CompactContentAlpha > 0.001f && model.Mode == IslandMode.Idle && model.Activity == LiveActivity.None && !panels.Timer.IsActive && panels.Idle.Face != 0)
		{
			DrawRestingFace(canvas, sKRect, model.CompactContentAlpha, panels, now);
		}
		else
		{
			bool flag5 = !media.HasSession && model.CompactContentAlpha > 0.001f;
			if (flag5)
			{
				IslandMode mode = model.Mode;
				bool flag6 = (uint)mode <= 1u;
				flag5 = flag6;
			}
			if (flag5 && Vertical)
			{
				DrawActivityUpright(canvas, sKRect, model.CompactContentAlpha, model.Activity, panels, seconds);
			}
			else
			{
				flag5 = !media.HasSession && model.CompactContentAlpha > 0.001f;
				if (flag5)
				{
					IslandMode mode = model.Mode;
					bool flag6 = (uint)mode <= 1u;
					flag5 = flag6;
				}
				if (flag5)
				{
					switch (model.Activity)
					{
					case LiveActivity.Call:
						DrawCallPill(canvas, sKRect, model.CompactContentAlpha, panels);
						break;
					case LiveActivity.Download:
						DrawDownloadPill(canvas, sKRect, model.CompactContentAlpha, panels);
						break;
					case LiveActivity.Export:
						DrawExportPill(canvas, sKRect, model.CompactContentAlpha, panels);
						break;
					case LiveActivity.Recording:
						DrawRecordingPill(canvas, sKRect, model.CompactContentAlpha, panels, seconds);
						break;
					case LiveActivity.Agent:
						DrawAgentPill(canvas, sKRect, model.CompactContentAlpha, panels, seconds);
						break;
					default:
						if (panels.Timer.IsActive)
						{
							DrawTimerPill(canvas, sKRect, model.CompactContentAlpha, panels);
						}
						break;
					}
				}
			}
		}
		if (model.Mode == IslandMode.Expanded && model.ExpandedContentAlpha > 0.001f)
		{
			int count = canvas.Save();
			_fit = float.NaN;
			try
			{
				switch (model.Panel)
				{
				case CardPanel.Shelf:
					DrawShelf(canvas, sKRect, model.ExpandedContentAlpha, panels);
					break;
				case CardPanel.Clipboard:
					DrawClipboard(canvas, sKRect, model.ExpandedContentAlpha, panels);
					break;
				case CardPanel.Notifications:
					DrawNotices(canvas, sKRect, model.ExpandedContentAlpha, panels);
					break;
				case CardPanel.Web:
					DrawWeb(canvas, sKRect, model.ExpandedContentAlpha, panels);
					break;
				case CardPanel.Widgets:
					DrawWidgets(canvas, sKRect, model.ExpandedContentAlpha, panels, now);
					break;
				case CardPanel.Call:
					DrawCall(canvas, sKRect, model.ExpandedContentAlpha, panels);
					break;
				case CardPanel.Tiles:
					DrawTiles(canvas, sKRect, model.ExpandedContentAlpha, panels);
					break;
				case CardPanel.Controls:
					DrawControls(canvas, sKRect, model.ExpandedContentAlpha, panels);
					break;
				case CardPanel.Launcher:
				{
					CaptureKind? captures = model.Captures;
					if (captures.HasValue)
					{
						CaptureKind valueOrDefault = captures.GetValueOrDefault();
						DrawCaptures(canvas, sKRect, model.ExpandedContentAlpha, panels, model, valueOrDefault);
					}
					else
					{
						DrawLauncher(canvas, sKRect, model.ExpandedContentAlpha, panels);
					}
					break;
				}
				case CardPanel.Chat:
					DrawChatPanel(canvas, sKRect, model.ExpandedContentAlpha, panels);
					break;
				case CardPanel.Agents:
					DrawAgentsPanel(canvas, sKRect, model.ExpandedContentAlpha, panels);
					break;
				case CardPanel.Deck:
					DrawDeckPanel(canvas, sKRect, model.ExpandedContentAlpha, panels);
					break;
				case CardPanel.Phone:
					break;
				}
			}
			catch (Exception ex)
			{
				DrawFailed(model.Panel.ToString(), ex);
			}
			finally
			{
				canvas.RestoreToCount(count);
			}
			if (float.IsNaN(_fit))
			{
				model.UnfitPanel(model.Panel);
			}
			else
			{
				model.FitPanel(model.Panel, _fit);
			}
			DrawTabs(canvas, sKRect, model, model.ExpandedContentAlpha, panels.Launcher.Recording);
			DrawPrivacyChip(canvas, sKRect, model.ExpandedContentAlpha, panels);
		}
		if (model.HudProgress > 0.001f)
		{
			int count2 = canvas.Save();
			try
			{
				if (model.ShowsTrialCard)
				{
					DrawTrialEnded(canvas, sKRect, model.HudProgress);
				}
				else
				{
					_noticeFitHeight = float.NaN;
					DrawHud(canvas, sKRect, model.HudProgress, hud);
					if (hud.Kind == HudKind.Notification)
					{
						model.FitNotice(_noticeFitHeight);
					}
				}
			}
			catch (Exception ex2)
			{
				DrawFailed(model.ShowsTrialCard ? "the trial card" : ("the " + hud.Kind.ToString() + " pop-up"), ex2);
			}
			finally
			{
				canvas.RestoreToCount(count2);
			}
		}
		canvas.Restore();
		// Outside the pill's clip: the sensor pixel sits beside the pill, never inside it.
		DrawPrivacyPixel(canvas, sKRect, model, panels);
		DrawAssistantOutside(canvas, sKRect, sKPath, stageWidthDip);
		if (_clearSurface)
		{
			DrawSparkles(canvas, sKRect);
			return;
		}
		float num3 = (flag2 ? (RimStrength(sKRect) * ((Vertical && (object)GlassBackdrop != null) ? 0.4f : 1f)) : 1f);
		SKPaint highlight = _highlight;
		SKColor? edge = Theme.Edge;
		SKColor color;
		if (edge.HasValue)
		{
			SKColor valueOrDefault2 = edge.GetValueOrDefault();
			if (flag2 || !Theme.Glass)
			{
				color = valueOrDefault2.WithAlpha((byte)((float)(flag2 ? 102 : 76) * num3));
				goto IL_089d;
			}
		}
		color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)((float)(flag2 ? 46 : 20) * num3));
		goto IL_089d;
		IL_089d:
		highlight.Color = color;
		SKPath path = CachedPill(ref _outlinePath, ref _outlineFor, SKRect.Inflate(rect, -0.5f, -0.5f), MathF.Max(0f, cornerRadius - 0.5f), num, Side);
		if (num > 0f)
		{
			float num4 = MathF.Min(num, ((Vertical ? sKRect.Width : sKRect.Height) - 1f) / 2f);
			canvas.Save();
			canvas.ClipRect(Side switch
			{
				IslandSide.Left => new SKRect(sKRect.Left, sKRect.Top + 0.5f - num4 + 1f, sKRect.Right + 2f, sKRect.Bottom - 0.5f + num4 - 1f), 
				IslandSide.Right => new SKRect(sKRect.Left - 2f, sKRect.Top + 0.5f - num4 + 1f, sKRect.Right, sKRect.Bottom - 0.5f + num4 - 1f), 
				_ => new SKRect(sKRect.Left + 0.5f - num4 + 1f, sKRect.Top, sKRect.Right - 0.5f + num4 - 1f, sKRect.Bottom + 2f), 
			});
			canvas.DrawPath(path, _highlight);
			canvas.Restore();
		}
		else
		{
			canvas.DrawPath(path, _highlight);
		}
		DrawSparkles(canvas, sKRect);
	}

	private void DrawHud(SKCanvas canvas, SKRect rect, float progress, HudContent hud)
	{
		bool flag = Vertical && rect.Height > rect.Width;
		switch (hud.Kind)
		{
		case HudKind.Volume:
			if (flag)
			{
				float num = (hud.Volume.Muted ? 0f : Math.Clamp(hud.Volume.Level, 0f, 1f));
				DrawUprightLevel(canvas, rect, progress, (num <= 0.01f) ? LucideIcon.VolumeX : ((num > 0.66f) ? LucideIcon.Volume : LucideIcon.Volume1), num);
			}
			else
			{
				DrawVolumeHud(canvas, rect, progress, hud.Volume);
			}
			break;
		case HudKind.Brightness:
			if (flag)
			{
				DrawUprightLevel(canvas, rect, progress, LucideIcon.Sun, (float)Math.Clamp(hud.Brightness.Percent, 0, 100) / 100f);
			}
			else
			{
				DrawBrightnessHud(canvas, rect, progress, hud.Brightness);
			}
			break;
		case HudKind.DeviceConnected:
		case HudKind.DeviceDisconnected:
			DrawDeviceHud(canvas, rect, progress, hud);
			break;
		case HudKind.Notification:
			DrawNotification(canvas, rect, progress, hud);
			break;
		case HudKind.Welcome:
			DrawWelcome(canvas, rect, progress);
			break;
		case HudKind.Reminder:
			DrawReminderCard(canvas, rect, progress, hud);
			break;
		case HudKind.TimerDone:
		case HudKind.Copied:
		case HudKind.DownloadDone:
			DrawMessageHud(canvas, rect, progress, hud);
			break;
		case HudKind.MicMuted:
		case HudKind.MicLive:
			DrawMicHud(canvas, rect, progress, hud.Kind == HudKind.MicMuted);
			break;
		case HudKind.Color:
			DrawColorHud(canvas, rect, progress, hud);
			break;
		case HudKind.LockKey:
			DrawLockKeyHud(canvas, rect, progress, hud.Lock);
			break;
		default:
			DrawBatteryHud(canvas, rect, progress, hud);
			break;
		}
	}

	private void DrawFailed(string part, Exception ex)
	{
		_fill.Shader = null;
		_stroke.PathEffect = null;
		if (_drawFailures.Add((part, ex.GetType())))
		{
			Log.Write($"Island: drawing {part} failed: {ex}");
		}
	}

	private static SKPath CachedPill(ref SKPath? path, ref (SKRect Rect, float Radius, float Flare, IslandSide Side) madeFor, SKRect rect, float radius, float flare, IslandSide side)
	{
		if (path != null)
		{
			(SKRect, float, float, IslandSide) tuple = madeFor;
			if (tuple.Item1 == rect && tuple.Item2 == radius && tuple.Item3 == flare && tuple.Item4 == side)
			{
				return path;
			}
		}
		path?.Dispose();
		path = PillShape(rect, radius, flare, side);
		madeFor = (Rect: rect, Radius: radius, Flare: flare, Side: side);
		return path;
	}

	private bool ShrunkAway(SKRect rect)
	{
		return (Vertical ? rect.Width : rect.Height) < 0.75f;
	}

	private static SKPath PillShape(SKRect rect, float radius, float flare, IslandSide side)
	{
		if (side == IslandSide.Top || flare <= 0.01f)
		{
			return PillShape(rect, radius, flare);
		}
		SKPath sKPath = PillShape(SKRect.Create(0f, 0f, rect.Height, rect.Width), radius, flare);
		sKPath.Transform(in ILSpyHelper_AsRefReadOnly((side == IslandSide.Left) ? new SKMatrix(0f, 1f, rect.Left, 1f, 0f, rect.Top, 0f, 0f, 1f) : new SKMatrix(0f, -1f, rect.Right, 1f, 0f, rect.Top, 0f, 0f, 1f)));
		return sKPath;
		static ref readonly T ILSpyHelper_AsRefReadOnly<T>(in T temp)
		{
			//ILSpy generated this function to help ensure overload resolution can pick the overload using 'in'
			return ref temp;
		}
	}

	private float NotchFlare(IslandModel model)
	{
		if (!model.Notch)
		{
			return 0f;
		}
		float num = 1f - Math.Clamp(model.EdgeOffset / MathF.Max(1f, model.TopGap), 0f, 1f);
		return _m.NotchFlare * num;
	}

	private static SKPath PillShape(SKRect rect, float radius, float flare)
	{
		SKPath sKPath = new SKPath();
		if (flare <= 0.01f)
		{
			sKPath.AddRoundRect(rect, radius);
			return sKPath;
		}
		float left = rect.Left;
		float top = rect.Top;
		float right = rect.Right;
		float bottom = rect.Bottom;
		float num = right;
		float num2 = top;
		float num3 = left;
		float num4 = MathF.Min(radius, MathF.Min(rect.Width, rect.Height) / 2f);
		float num5 = MathF.Min(flare, (bottom - num2) / 2f);
		sKPath.MoveTo(num3 - num5, num2 - 4f);
		sKPath.LineTo(num3 - num5, num2);
		sKPath.ArcTo(new SKRect(num3 - 2f * num5, num2, num3, num2 + 2f * num5), -90f, 90f, forceMoveTo: false);
		sKPath.LineTo(num3, bottom - num4);
		sKPath.ArcTo(new SKRect(num3, bottom - 2f * num4, num3 + 2f * num4, bottom), 180f, -90f, forceMoveTo: false);
		sKPath.LineTo(num - num4, bottom);
		sKPath.ArcTo(new SKRect(num - 2f * num4, bottom - 2f * num4, num, bottom), 90f, -90f, forceMoveTo: false);
		sKPath.LineTo(num, num2 + num5);
		sKPath.ArcTo(new SKRect(num, num2, num + 2f * num5, num2 + 2f * num5), 180f, 90f, forceMoveTo: false);
		sKPath.LineTo(num + num5, num2 - 4f);
		sKPath.Close();
		return sKPath;
	}

	private void DrawGlassSheen(SKCanvas canvas, SKPath shape, SKRect rect, bool fromTop = false, float strength = 1f)
	{
		if (strength < 1f)
		{
			// The paint's alpha scales the gradient; drawn once at that strength, then put back.
			SKColor was = _sheen.Color;
			_sheen.Color = was.WithAlpha((byte)((float)(int)was.Alpha * Math.Clamp(strength, 0f, 1f)));
			DrawGlassSheen(canvas, shape, rect, fromTop);
			_sheen.Color = was;
			return;
		}
		IslandSide islandSide = ((!fromTop) ? Side : IslandSide.Top);
		if (_sheenShader == null || _sheenFor.Item1 != rect || _sheenFor.Item2 != islandSide)
		{
			SKShader? sheenShader = _sheenShader;
			(SKPoint item, SKPoint item2) = islandSide switch
			{
				IslandSide.Left => (new SKPoint(rect.Left, rect.Top), new SKPoint(rect.Left + rect.Width * 0.55f, rect.Top)), 
				IslandSide.Right => (new SKPoint(rect.Right, rect.Top), new SKPoint(rect.Right - rect.Width * 0.55f, rect.Top)), 
				_ => (new SKPoint(rect.Left, rect.Top), new SKPoint(rect.Left, rect.Top + rect.Height * 0.55f)), 
			};
			float num = ((islandSide == IslandSide.Top) ? rect.Height : rect.Width);
			byte alpha = (byte)(38f * Math.Clamp((num - 4f) / 16f, 0.2f, 1f));
			_colors2[0] = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, alpha);
			_colors2[1] = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 0);
			_sheenShader = SKShader.CreateLinearGradient(item, item2, _colors2, SKShaderTileMode.Clamp);
			_sheen.Shader = _sheenShader;
			sheenShader?.Dispose();
			_sheenFor = (Rect: rect, Side: islandSide);
		}
		canvas.DrawPath(shape, _sheen);
	}

	private void DrawArtwork(SKCanvas canvas, SKRect island, IslandModel model, SKImage? artwork, float alpha)
	{
		float artSize = model.ArtSize;
		Vec2 artOrigin = model.ArtOrigin;
		SKRect sKRect = new SKRect(island.Left + artOrigin.X, island.Top + artOrigin.Y, island.Left + artOrigin.X + artSize, island.Top + artOrigin.Y + artSize);
		using SKRoundRect rect = new SKRoundRect(sKRect, Round(model.ArtRadius));
		canvas.Save();
		TransformCover(canvas, sKRect, model);
		if (artwork == null)
		{
			_fill.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(31f * alpha));
			canvas.DrawRoundRect(rect, _fill);
			canvas.Restore();
			return;
		}
		canvas.ClipRoundRect(rect, SKClipOperation.Intersect, antialias: true);
		if (alpha < 0.999f)
		{
			canvas.DrawImage(artwork, CoverFit(artwork, sKRect), ArtSampling, ImagePaint(Paper.WithAlpha((byte)(255f * alpha))));
		}
		else
		{
			canvas.DrawImage(artwork, CoverFit(artwork, sKRect), ArtSampling);
		}
		float num = CoverDim(model);
		if (num > 0.003f)
		{
			_fill.Color = SKColors.Black.WithAlpha((byte)(255f * num * alpha));
			canvas.DrawRect(sKRect, _fill);
		}
		canvas.Restore();
	}

	private static SKRect CoverFit(SKImage image, SKRect target)
	{
		float num = MathF.Max(target.Width / (float)image.Width, target.Height / (float)image.Height);
		float num2 = (float)image.Width * num;
		float num3 = (float)image.Height * num;
		float num4 = target.MidX - num2 / 2f;
		float num5 = target.MidY - num3 / 2f;
		return new SKRect(num4, num5, num4 + num2, num5 + num3);
	}

	private void DrawCompact(SKCanvas canvas, SKRect island, IslandModel model, MediaSnapshot media, PanelContent panels, double seconds)
	{
		if (Vertical)
		{
			DrawCompactUpright(canvas, island, model, media, panels, seconds);
			return;
		}
		float compactContentAlpha = model.CompactContentAlpha;
		float num = island.Right - _m.CompactArtInset - 4f;
		if (model.TitleInPill)
		{
			float num2 = (panels.Timer.IsActive ? TimerReadoutWidth(panels) : 24f);
			DrawPillTitle(canvas, island, media, compactContentAlpha, model.CompactArtLeft, num - num2 - 10f);
		}
		if (panels.Timer.IsActive)
		{
			DrawTimerReadout(canvas, num, island.MidY, compactContentAlpha, panels, compact: true);
		}
		else if (RoundedBars)
		{
			DrawRoundedBars(canvas, island, num, compactContentAlpha, media, seconds);
		}
		else
		{
			DrawPixelBars(canvas, island, num, compactContentAlpha, media, seconds);
		}
	}

	private void DrawPixelBars(SKCanvas canvas, SKRect island, float right, float alpha, MediaSnapshot media, double seconds)
	{
		float num = island.MidY + 8.25f;
		_fill.Color = BarTint.WithAlpha((byte)(255f * alpha));
		for (int i = 0; i < 4; i++)
		{
			double num2 = seconds * (1.6 + (double)i * 0.37) + (double)i * 1.3;
			int num3 = Math.Clamp((int)MathF.Round(((!media.IsPlaying) ? 0f : (ReduceMotion ? (0.45f + 0.15f * (float)(i % 2)) : (0.35f + 0.65f * (float)(0.5 + 0.5 * Math.Sin(num2) * Math.Cos(num2 * 0.53))))) * 4f), 1, 4);
			float x = right - (float)(4 - i) * 5.5f;
			for (int j = 0; j < num3; j++)
			{
				float y = num - (float)(j + 1) * 3f - (float)j * 1.5f;
				canvas.DrawRect(SKRect.Create(x, y, 3f, 3f), _fill);
			}
		}
	}

	private void DrawPillTitle(SKCanvas canvas, SKRect island, MediaSnapshot media, float alpha, float artLeft, float right)
	{
		float num = island.Left + artLeft + _m.CompactArtSize + 8f;
		float num2 = right - num;
		if (!(num2 < 36f) && media.Title.Length != 0)
		{
			float y = island.MidY + 4.5f;
			string text = Ellipsize(media.Title, _subtitleFont, num2);
			_text.Color = Paper.WithAlpha((byte)(240f * alpha));
			Text(canvas, text, num, y, SKTextAlign.Left, _subtitleFont, _text);
			float num3 = Measure(_subtitleFont, text);
			float num4 = num2 - num3 - 7f;
			if (media.Artist.Length != 0 && !(text != media.Title) && !(num4 < 36f))
			{
				_text.Color = Secondary(140, alpha);
				Text(canvas, Ellipsize(media.Artist, _subtitleFont, num4), num + num3 + 7f, y, SKTextAlign.Left, _subtitleFont, _text);
			}
		}
	}

	private void DrawRoundedBars(SKCanvas canvas, SKRect island, float right, float alpha, MediaSnapshot media, double seconds)
	{
		float midY = island.MidY;
		_fill.Color = BarTint.WithAlpha((byte)(255f * alpha));
		for (int i = 0; i < 4; i++)
		{
			double num = seconds * (1.6 + (double)i * 0.37) + (double)i * 1.3;
			float num2 = ((!media.IsPlaying) ? 0.18f : (ReduceMotion ? (0.45f + 0.15f * (float)(i % 2)) : (0.35f + 0.65f * (float)(0.5 + 0.5 * Math.Sin(num) * Math.Cos(num * 0.53)))));
			float num3 = MathF.Max(3f, 16f * num2);
			float num4 = right - (float)(4 - i) * 6f;
			canvas.DrawRoundRect(new SKRect(num4, midY - num3 / 2f, num4 + 3f, midY + num3 / 2f), 1.5f, _fill);
		}
	}

	private void DrawTabs(SKCanvas canvas, SKRect island, IslandModel model, float alpha, bool recording)
	{
		_tabsLeft = island.MidX;
		_tabsRight = island.Left;
		int num = 0;
		CardPanel[] panelOrder = IslandModel.PanelOrder;
		foreach (CardPanel cardPanel in panelOrder)
		{
			if (model.IsPanelAvailable(cardPanel))
			{
				_tabPanels[num++] = cardPanel;
			}
		}
		if (num < 2 && !recording)
		{
			return;
		}
		// Folded: the first few tabs (the open one always among them) and "•••". Unfolded: every tab,
		// then after a hairline the music-background toggle (on the media card) and Settings.
		CardPanel active = model.ChosenPanel;
		bool open = model.TabsExpanded;
		int shown = FoldTabs(_tabPanels, num, active, open ? num : FoldedTabs, _tabsShown);
		bool palette = open && active == CardPanel.Media && model.HasMedia;
		// 16-dip glyphs on 28-dip hit areas; the open tab sits on a white 12% capsule (no dot), and the
		// hovered tab's name shows in a small label under the row.
		SKPoint? pointer = LayoutPointer;
		float tabSize = _m.TabSize;
		float glyph = tabSize;
		const float gap = 10f;
		const float rest = 128f;
		int slots = (recording ? 1 : 0) + shown + 1 + (open ? (palette ? 2 : 1) : 0);
		float seps = (recording ? gap : 0f) + (open ? gap : 0f);
		float spacing = Math.Clamp((island.Width - 64f - seps) / (float)slots, 28f, 34f);
		float left = island.MidX - ((float)slots * spacing + seps) / 2f;
		_tabsLeft = left;
		float cy = island.Top + _m.TabsTop + tabSize / 2f;
		float hitHeight = _m.TabsTop + tabSize + 8f;
		string tipLabel = "";
		float tipX = 0f;
		float tipK = 0f;
		if (recording)
		{
			float x = Slot();
			DrawStopRecording(canvas, x, cy, 12f, alpha);
			AddHit(IslandHit.StopRecording, SlotHit(x));
			Tip(Loc.T("Stop recording"), x, HoverK(IslandHit.StopRecording, Over(pointer, SlotHit(x))));
			Separator();
		}
		for (int j = 0; j < shown; j++)
		{
			CardPanel panel = _tabsShown[j];
			float x = Slot();
			SKRect hit = SlotHit(x);
			bool flag = panel == active;
			float hover = HoverK(IslandHit.Tab, Over(pointer, hit), (int)panel);
			if (flag)
			{
				_fill.Color = SKColors.White.WithAlpha((byte)(31f * alpha));
				canvas.DrawRoundRect(SKRect.Create(x - 14f, cy - 11f, 28f, 22f), Round(11f), _fill);
			}
			else
			{
				DrawHoverSquare(canvas, SKRect.Create(x - 14f, cy - 11f, 28f, 22f), 11f, hover * 0.4f, alpha);
			}
			DrawTabGlyph(canvas, panel, x, cy, glyph / 1.25f, Paper.WithAlpha((byte)((flag ? 255f : (rest + 100f * hover)) * alpha)));
			if (panel == CardPanel.Chat && ChatLive)
			{
				DrawChatLiveDot(canvas, x, cy, tabSize, alpha);
			}
			if (panel == CardPanel.Deck && DeckLive)
			{
				DrawChatLiveDot(canvas, x, cy, tabSize, alpha);
			}
			AddHit(IslandHit.Tab, hit, (int)panel);
			Tip(TabName(panel), x, hover);
		}
		float moreX = Slot();
		SKRect moreHit = SlotHit(moreX);
		float moreHover = HoverK(IslandHit.TabsMore, Over(pointer, moreHit));
		SKRect pill = SKRect.Create(moreX - 14f, cy - 11f, 28f, 22f);
		if (open)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)((26f + 14f * moreHover) * alpha));
			canvas.DrawRoundRect(pill, Round(11f), _fill);
		}
		else
		{
			DrawHoverSquare(canvas, pill, 11f, moreHover * 0.4f, alpha);
		}
		_fill.Color = Paper.WithAlpha((byte)((open ? 255f : (rest + 100f * moreHover)) * alpha));
		for (int k = -1; k <= 1; k++)
		{
			canvas.DrawCircle(moreX + (float)k * 5f, cy, 1.6f, _fill);
		}
		AddHit(IslandHit.TabsMore, moreHit);
		Tip(open ? Loc.T("Fewer tabs") : Loc.T("More tabs"), moreX, moreHover);
		if (open)
		{
			Separator();
			if (palette)
			{
				float x = Slot();
				SKRect hit = SlotHit(x);
				float paletteHover = HoverK(IslandHit.AlbumBackground, Over(pointer, hit));
				DrawHoverSquare(canvas, SKRect.Create(x - 14f, cy - 11f, 28f, 22f), 11f, paletteHover * 0.4f, alpha);
				DrawPaletteGlyph(canvas, x, cy, glyph, AlbumBackground, alpha);
				AddHit(IslandHit.AlbumBackground, hit);
				Tip(Loc.T("Album colours"), x, paletteHover);
			}
			float gearX = Slot();
			SKRect gearHit = SlotHit(gearX);
			float gearHover = HoverK(IslandHit.Settings, Over(pointer, gearHit));
			DrawHoverSquare(canvas, SKRect.Create(gearX - 14f, cy - 11f, 28f, 22f), 11f, gearHover * 0.4f, alpha);
			Lucide.Draw(canvas, LucideIcon.Gear, gearX, cy, glyph, Paper.WithAlpha((byte)((rest + 100f * gearHover) * alpha)));
			AddHit(IslandHit.Settings, gearHit);
			Tip(Loc.T("Settings"), gearX, gearHover);
		}
		_tabsRight = left;
		if (tipK > 0.02f && tipLabel.Length > 0)
		{
			// The name of the hovered tab, in a small dark label just under the row.
			float width = Measure(_clockFont, tipLabel) + 16f;
			float tipLeft = Math.Clamp(tipX - width / 2f, island.Left + 12f, island.Right - 12f - width);
			SKRect tip = SKRect.Create(tipLeft, cy + 15f - 3f * (1f - tipK), width, 20f);
			byte a = (byte)(255f * tipK * alpha);
			_fill.Color = new SKColor(44, 44, 46, a);
			canvas.DrawRoundRect(tip, Round(10f), _fill);
			_stroke.StrokeWidth = 1f;
			_stroke.Color = SKColors.White.WithAlpha((byte)(28f * tipK * alpha));
			canvas.DrawRoundRect(SKRect.Inflate(tip, -0.5f, -0.5f), Round(9.5f), _stroke);
			_text.Color = Paper.WithAlpha(a);
			Text(canvas, tipLabel, tip.MidX, tip.MidY + 4f, SKTextAlign.Center, _clockFont, _text);
		}
		void Tip(string label, float x, float k)
		{
			if (k > tipK)
			{
				tipK = k;
				tipLabel = label;
				tipX = x;
			}
		}
		float Slot()
		{
			float result = left + spacing / 2f;
			left += spacing;
			return result;
		}
		SKRect SlotHit(float x)
		{
			return SKRect.Create(x - spacing / 2f, island.Top, spacing, hitHeight);
		}
		void Separator()
		{
			_fill.Color = Paper.WithAlpha((byte)(46f * alpha));
			canvas.DrawRect(SKRect.Create(left + gap / 2f - 0.5f, cy - tabSize * 0.45f, 1f, tabSize * 0.9f), _fill);
			left += gap;
		}
	}

	// Where the tab row ended last frame, so header controls can stay clear of it.
	private float _tabsRight;

	private static string TabName(CardPanel panel)
	{
		return panel switch
		{
			CardPanel.Media => Loc.T("Music"),
			CardPanel.Shelf => Loc.T("Files"),
			CardPanel.Web => Loc.T("Web"),
			CardPanel.Notifications => Loc.T("Notifications"),
			CardPanel.Clipboard => Loc.T("Clipboard"),
			CardPanel.Call => Loc.T("Call"),
			CardPanel.Phone => Loc.T("Phone"),
			CardPanel.Controls => Loc.T("Controls"),
			CardPanel.Launcher => Loc.T("Launcher"),
			CardPanel.Chat => Loc.T("Chat"),
			CardPanel.Agents => Loc.T("Agents"),
			CardPanel.Deck => Loc.T("Deck"),
			CardPanel.Tiles => Loc.T("Tiles"),
			_ => Loc.T("Widgets"),
		};
	}

	// Picks the tabs the folded row shows: the first max of the available ones, with the open tab
	// taking the last place when it would otherwise be cut off.
	public static int FoldTabs(CardPanel[] available, int count, CardPanel active, int max, CardPanel[] shown)
	{
		if (count <= 0)
		{
			return 0;
		}
		int num = Math.Clamp(max, 1, count);
		Array.Copy(available, shown, num);
		if (num < count && Array.IndexOf(available, active, 0, count) >= num)
		{
			shown[num - 1] = active;
		}
		return num;
	}

	private void DrawStopRecording(SKCanvas canvas, float cx, float cy, float s, float alpha)
	{
		float num = s * 0.62f;
		SKColor sKColor = new SKColor(byte.MaxValue, 69, 58);
		float num2 = (ReduceMotion ? 0.5f : (0.5f + 0.5f * MathF.Sin((float)(Environment.TickCount64 % 100000) / 1000f * (float)Math.PI)));
		_fill.Color = sKColor.WithAlpha((byte)((48f + 48f * num2) * alpha));
		canvas.DrawCircle(cx, cy, num + 3f, _fill);
		_fill.Color = sKColor.WithAlpha((byte)(255f * alpha));
		canvas.DrawCircle(cx, cy, num, _fill);
		float num3 = num * 0.72f;
		_fill.Color = SKColors.White.WithAlpha((byte)(255f * alpha));
		canvas.DrawRoundRect(SKRect.Create(cx - num3 / 2f, cy - num3 / 2f, num3, num3), num3 * 0.18f, _fill);
	}

	private void DrawCentredFooter(SKCanvas canvas, SKRect island, SKRect area, float alpha, string note, string action, IslandHit hit)
	{
		float num = ((note.Length > 0) ? Measure(_clockFont, note) : 0f);
		float num2 = Measure(_clockFont, action);
		float num3 = num + ((num > 0f) ? 14f : 0f) + num2;
		float num4 = area.MidX - num3 / 2f;
		float y = island.Bottom - 8f;
		if (num > 0f)
		{
			_text.Color = Secondary(128, alpha);
			Text(canvas, note, num4, y, SKTextAlign.Left, _clockFont, _text);
			num4 += num + 14f;
		}
		_text.Color = Secondary(153, alpha);
		Text(canvas, action, num4, y, SKTextAlign.Left, _clockFont, _text);
		AddHit(hit, SKRect.Create(num4 - 8f, island.Bottom - 20f, num2 + 16f, 18f));
	}

	private static void DrawTabGlyph(SKCanvas canvas, CardPanel panel, float cx, float cy, float s, SKColor color)
	{
		Lucide.Draw(canvas, panel switch
		{
			CardPanel.Media => LucideIcon.Music, 
			CardPanel.Shelf => LucideIcon.Folder, 
			CardPanel.Web => LucideIcon.Globe, 
			CardPanel.Notifications => LucideIcon.Bell, 
			CardPanel.Clipboard => LucideIcon.Clipboard, 
			CardPanel.Call => LucideIcon.Headphones, 
			CardPanel.Phone => LucideIcon.Smartphone, 
			CardPanel.Controls => LucideIcon.Sliders, 
			CardPanel.Launcher => LucideIcon.GripHorizontal, 
			CardPanel.Chat => LucideIcon.Message, 
			CardPanel.Agents => LucideIcon.Terminal, 
			CardPanel.Deck => LucideIcon.LayoutDashboard,
			CardPanel.Tiles => LucideIcon.Gauge,
			_ => LucideIcon.LayoutGrid, 
		}, cx, cy, s * 1.25f, color);
	}

	private SKShader? _liquidGlassShader;

	private readonly SKPaint _liquidGlassPaint = new SKPaint
	{
		IsAntialias = true
	};

	private (nint Backdrop, SKPointI Origin, float BackdropScale, float BackdropLum, SKRect Rect, float Radius, float Scale, SKColor Pill, SKPointI Stage, float Flare, float Edge, IslandSide Side, float Rim) _liquidGlassKey;

	private int _disposed;

	public void Dispose()
	{
		if (System.Threading.Interlocked.Exchange(ref _disposed, 1) != 0)
		{
			return;
		}
		_liquidGlassShader?.Dispose();
		_liquidGlassShader = null;
		_liquidGlassPaint.Dispose();
		ForgetText();
		ForgetFallbacks();
		_shaper?.Dispose();
		_shaper = null;
		DisposeFonts();
		_fill.Dispose();
		_highlight.Dispose();
		_text.Dispose();
		_stroke.Dispose();
		_imagePaint.Dispose();
		ForgetBlurs();
		_blurPaint.Dispose();
		_sheen.Dispose();
		_sheenShader?.Dispose();
		_sheenShader = null;
		_dstInPaint.Dispose();
		_dash3_3?.Dispose();
		_dash3_3 = null;
		_dash4_4?.Dispose();
		_dash4_4 = null;
		_dash5_4?.Dispose();
		_dash5_4 = null;
		_dash6_5?.Dispose();
		_dash6_5 = null;
		foreach (SKShader value in _workingFootShaders.Values)
		{
			value.Dispose();
		}
		_workingFootShaders.Clear();
		foreach (SKShader value2 in _bokehShaders.Values)
		{
			value2.Dispose();
		}
		_bokehShaders.Clear();
		_cometShader?.Dispose();
		_cometShader = null;
		_marqueeShader?.Dispose();
		_marqueeShader = null;
		_tickerShader?.Dispose();
		_tickerShader = null;
		_sparkShader?.Dispose();
		_sparkShader = null;
		_shapePath?.Dispose();
		_outlinePath?.Dispose();
		ForgetRings();
		_ringSegment.Dispose();
		DisposeBackdropShades();
		DisposePhotos();
		DisposeTileSurfaces();
		DisposeDayClock(picture: true);
		if (SkipBackPath.IsValueCreated)
		{
			SkipBackPath.Value.Dispose();
		}
		if (SkipNextPath.IsValueCreated)
		{
			SkipNextPath.Value.Dispose();
		}
		_cameraImage?.Dispose();
		_look?.Dispose();
		_lookBuilding?.ContinueWith(delegate(Task<MusicLook> t)
		{
			if (t.Status == TaskStatus.RanToCompletion)
			{
				t.Result.Dispose();
			}
		}, TaskScheduler.Default);
		_lookBuilding = null;
	}

	private static SKPath MakeHeart()
	{
		SKPath sKPath = SKPath.ParseSvgPathData("M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z");
		sKPath.Transform(in ILSpyHelper_AsRefReadOnly(SKMatrix.CreateTranslation(-12f, -12f)));
		_ = sKPath.Bounds;
		_ = sKPath.TightBounds;
		return sKPath;
		static ref readonly T ILSpyHelper_AsRefReadOnly<T>(in T temp)
		{
			//ILSpy generated this function to help ensure overload resolution can pick the overload using 'in'
			return ref temp;
		}
	}

	private void DrawHeart(SKCanvas canvas, float cx, float cy, float size, SKColor color, bool filled)
	{
		canvas.Save();
		canvas.Translate(cx, cy);
		canvas.Scale(size / 24f);
		if (filled)
		{
			_fill.Shader = null;
			_fill.Color = color;
			canvas.DrawPath(Heart, _fill);
		}
		else
		{
			_stroke.StrokeWidth = 2.2f;
			_stroke.Color = color;
			canvas.DrawPath(Heart, _stroke);
		}
		canvas.Restore();
	}

	private void DrawHeartBar(BarFrame b)
	{
		SKCanvas canvas = b.Canvas;
		int num = Math.Max(2, (int)(b.Width / 11f));
		float num2 = b.Width / (float)(num - 1);
		int num3 = (int)MathF.Round(b.Progress * (float)(num - 1));
		for (int i = 0; i < num; i++)
		{
			float num4 = b.Left + (float)i * num2;
			float num5 = ((b.HoverX >= 0f) ? (MathF.Exp(0f - MathF.Pow((num4 - b.Left - b.HoverX) / 16f, 2f)) * b.Hover) : 0f);
			bool flag = i < num3;
			float num6 = (flag ? (MathF.Sin(b.Seconds * 4f - (float)i * 0.5f) * 1.4f * _playK) : 0f);
			float num7 = 1f + num5 * 0.6f;
			if (i == num3)
			{
				float num8 = 1f + 0.18f * MathF.Max(0f, MathF.Sin(b.Seconds * 7.5f)) * _playK;
				DrawHeart(canvas, num4, b.Cy, 10.5f * num8 * num7, Paper.WithAlpha((byte)(255f * b.Alpha)), filled: true);
			}
			else if (flag)
			{
				DrawHeart(canvas, num4, b.Cy + num6, 7.5f * num7, b.Color, filled: true);
			}
			else
			{
				DrawHeart(canvas, num4, b.Cy, 7.5f * num7, Track((byte)(64f + 64f * num5), b.Alpha), filled: false);
			}
		}
	}

	private void SyncSparkles(IslandModel model, HudContent hud)
	{
		bool flag = model.HudProgress > 0.05f;
		if (flag)
		{
			HudKind kind = hud.Kind;
			bool flag2 = ((kind == HudKind.TimerDone || kind == HudKind.Reminder) ? true : false);
			flag = flag2;
		}
		bool flag3 = flag;
		if (flag3 && !_sparkling)
		{
			_sparkleAt = _frameSeconds;
		}
		_sparkling = flag3;
	}

	private void DrawSparkles(SKCanvas canvas, SKRect island)
	{
		float num = (float)(_frameSeconds - _sparkleAt);
		if (ReduceMotion || num < 0f || num > 1.8f)
		{
			return;
		}
		Animating = true;
		for (int i = 0; i < 12; i++)
		{
			float num2 = Hash01(i * 7 + 3);
			float x = ((float)i + num2 * 0.6f) / 12f * (float)Math.PI * 2f;
			float num3 = 10f + 14f * Hash01(i * 13 + 5);
			float cx = island.MidX + MathF.Cos(x) * (island.Width / 2f + num3);
			float num4 = island.MidY + MathF.Sin(x) * (island.Height / 2f + num3 * 0.7f);
			if (num4 < island.Top - 2f)
			{
				num4 = island.Bottom + num3 * 0.5f;
			}
			float num5 = Hash01(i * 31 + 11) * 0.7f;
			float num6 = (num - num5) / 0.9f;
			if ((!(num6 <= 0f) && !(num6 >= 1f)) || 1 == 0)
			{
				float num7 = MathF.Sin(num6 * (float)Math.PI);
				SKColor color = ((i % 3 == 0) ? Paper : Accent).WithAlpha((byte)(230f * num7));
				DrawStar(canvas, cx, num4 + (1f - num6) * 3f, (3f + 4f * Hash01(i * 5 + 1)) * num7, color);
			}
		}
	}

	private void DrawStar(SKCanvas canvas, float cx, float cy, float r, SKColor color)
	{
		if (r < 0.3f)
		{
			return;
		}
		using SKPath sKPath = new SKPath();
		float num = r * 0.28f;
		sKPath.MoveTo(cx, cy - r);
		sKPath.QuadTo(cx + num, cy - num, cx + r, cy);
		sKPath.QuadTo(cx + num, cy + num, cx, cy + r);
		sKPath.QuadTo(cx - num, cy + num, cx - r, cy);
		sKPath.QuadTo(cx - num, cy - num, cx, cy - r);
		sKPath.Close();
		_fill.Shader = null;
		_fill.Color = color;
		canvas.DrawPath(sKPath, _fill);
	}

	private void DrawThemeAmbience(SKCanvas canvas, SKRect card, float alpha)
	{
		if (!(alpha < 0.05f) && !ReduceMotion)
		{
			AmbienceField f = new AmbienceField(card.MidX - _m.ExpandedWidth / 2f, card.Top, _m.ExpandedWidth, _m.MaxExpandedHeight + 24f, card.Bottom, (float)_frameSeconds);
			switch (Theme.Name)
			{
			default:
				return;
			case "sakura":
				DrawPetals(canvas, f, alpha);
				break;
			case "rose":
				DrawRisingHearts(canvas, f, alpha);
				break;
			case "lavender":
				DrawTwinkles(canvas, f, alpha);
				break;
			case "peach":
				DrawBokeh(canvas, f, alpha);
				break;
			case "candyglass":
				DrawBubbles(canvas, f, alpha);
				break;
			}
			KeepLive();
		}
	}

	private void DrawPetals(SKCanvas canvas, AmbienceField f, float alpha)
	{
		for (int i = 0; i < 11; i++)
		{
			float num = f.Travel(Hash01(i * 3 + 7), 9f + 7f * Hash01(i * 17 + 2));
			float num2 = f.Top - 12f + num;
			if (!f.Hidden(num2))
			{
				float num3 = MathF.Sin(f.Time * (0.6f + 0.5f * Hash01(i * 9 + 4)) + (float)i) * 14f;
				float dx = f.Across(Hash01(i * 23 + 1), num3 + num * 0.25f);
				float num4 = 4.6f + 2.6f * Hash01(i * 29 + 8);
				canvas.Save();
				canvas.Translate(dx, num2);
				canvas.RotateDegrees(f.Time * (40f + 50f * Hash01(i * 11 + 6)) + (float)i * 40f);
				_fill.Shader = null;
				_fill.Color = new SKColor(byte.MaxValue, 196, 210, (byte)(112f * alpha));
				canvas.DrawOval(0f, 0f, num4, num4 * 0.62f, _fill);
				canvas.Restore();
			}
		}
	}

	private void DrawRisingHearts(SKCanvas canvas, AmbienceField f, float alpha)
	{
		for (int i = 0; i < 9; i++)
		{
			float num = f.Travel(Hash01(i * 5 + 3), 7f + 6f * Hash01(i * 13 + 1));
			float num2 = f.Top + f.Span - 12f - num;
			if (!f.Hidden(num2))
			{
				float cx = f.Across(Hash01(i * 19 + 2), MathF.Sin(f.Time * 0.9f + (float)i * 1.7f) * 10f);
				float num3 = MathF.Min(1f, num / 40f);
				float size = 9f + 6f * Hash01(i * 7 + 9);
				DrawHeart(canvas, cx, num2, size, new SKColor(byte.MaxValue, 143, 177, (byte)(140f * alpha * num3)), filled: true);
			}
		}
	}

	private void DrawTwinkles(SKCanvas canvas, AmbienceField f, float alpha)
	{
		for (int i = 0; i < 16; i++)
		{
			float num = f.Top + f.Travel(Hash01(i * 7 + 2), 2.5f);
			if (!f.Hidden(num))
			{
				float cx = f.Across(Hash01(i * 31 + 5), f.Time * 1.5f);
				float num2 = MathF.Pow(0.5f + 0.5f * MathF.Sin(f.Time * (0.9f + 1.4f * Hash01(i * 3 + 1)) + (float)i * 2.1f), 2f);
				SKColor color = ((i % 4 == 0) ? Paper : new SKColor(195, 166, byte.MaxValue)).WithAlpha((byte)((32f + 128f * num2) * alpha));
				DrawStar(canvas, cx, num, 2.2f + 2.6f * num2 * Hash01(i * 11 + 4) + 1f, color);
			}
		}
	}

	private SKShader GetBokehShader(SKColor baseColor, byte alphaByte)
	{
		(SKColor, byte) key = (baseColor, alphaByte);
		if (_bokehShaders.TryGetValue(key, out SKShader? cached))
		{
			return cached;
		}
		if (_bokehShaders.Count >= 128)
		{
			foreach (SKShader s in _bokehShaders.Values)
			{
				s.Dispose();
			}
			_bokehShaders.Clear();
		}
		_colors3[0] = baseColor.WithAlpha(alphaByte);
		_colors3[1] = baseColor.WithAlpha((byte)(alphaByte / 3));
		_colors3[2] = baseColor.WithAlpha(0);
		SKShader created = SKShader.CreateRadialGradient(new SKPoint(0f, 0f), 1f, _colors3, BokehStops, SKShaderTileMode.Clamp);
		_bokehShaders[key] = created;
		return created;
	}

	private void DrawBokeh(SKCanvas canvas, AmbienceField f, float alpha)
	{
		for (int i = 0; i < 7; i++)
		{
			float num = f.Top + Hash01(i * 13 + 6) * f.Span + MathF.Sin(f.Time * 0.4f + (float)i) * 8f;
			if (!f.Hidden(num))
			{
				float num2 = f.Across(Hash01(i * 17 + 3), f.Time * (4f + 4f * Hash01(i * 5 + 2)));
				float radius = 18f + 16f * Hash01(i * 23 + 7);
				SKColor sKColor = ((Hash01(i * 2 + 9) > 0.5f) ? new SKColor(byte.MaxValue, 179, 138) : new SKColor(byte.MaxValue, 214, 168));
				byte b = (byte)((68f + 24f * MathF.Sin(f.Time * 0.7f + (float)i * 1.3f)) * alpha);
				SKShader shader = GetBokehShader(sKColor, b);
				canvas.Save();
				canvas.Translate(num2, num);
				canvas.Scale(radius);
				_fill.Color = SKColors.White;
				_fill.Shader = shader;
				canvas.DrawCircle(0f, 0f, 1f, _fill);
				_fill.Shader = null;
				canvas.Restore();
			}
		}
	}

	private void DrawBubbles(SKCanvas canvas, AmbienceField f, float alpha)
	{
		for (int i = 0; i < 12; i++)
		{
			float num = f.Travel(Hash01(i * 3 + 5), 11f + 9f * Hash01(i * 7 + 3));
			float num2 = f.Top + f.Span - 10f - num;
			if (!f.Hidden(num2))
			{
				float num3 = f.Across(Hash01(i * 29 + 4), MathF.Sin(f.Time * 1.3f + (float)i * 2.3f) * 6f);
				float num4 = 2.4f + 3.6f * Hash01(i * 17 + 1);
				float num5 = MathF.Min(1f, num / 30f);
				_stroke.StrokeWidth = 1f;
				_stroke.Color = new SKColor(byte.MaxValue, 228, 240, (byte)(128f * alpha * num5));
				canvas.DrawCircle(num3, num2, num4, _stroke);
				_fill.Shader = null;
				_fill.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(144f * alpha * num5));
				canvas.DrawCircle(num3 - num4 * 0.35f, num2 - num4 * 0.35f, MathF.Max(0.8f, num4 * 0.22f), _fill);
			}
		}
	}

	private static float Hash01(int n)
	{
		int num = n * -1640531535;
		int num2 = (num ^ (num >>> 15)) * -2048144777;
		return (float)(uint)((num2 ^ (num2 >>> 13)) & 0xFFFFFF) / 16777216f;
	}

	private static SKTypeface LineFace()
	{
		return BrandFonts.Quicksand() ?? BrandFonts.Geist(SKFontStyleWeight.Medium) ?? SKTypeface.Default;
	}

	private void DayClockFonts(float size)
	{
		if (_dayClockLine == null || _dayClockFontsFor != size)
		{
			_dayClockLine?.Dispose();
			_dayClockLine = new SKFont(LineFace(), 18.666666f * size)
			{
				Subpixel = true,
				Edging = SKFontEdging.Antialias
			};
			_dayClockFontsFor = size;
		}
	}

	public unsafe TilePicture? RenderDayClock(DateTimeOffset now, float scale, int sizePercent, string colour)
	{
		float num = (float)DayClock.ClampSize(sizePercent) / 100f;
		DayClockFonts(num);
		SKFont dayClockLine = _dayClockLine;
		// The day clock's words are its own English letterforms; the region only picks 12- or 24-hour time.
		DayClock.Lines lines = DayClock.Text(now, ClockFormat.Mode, CultureInfo.CurrentCulture);
		float num2 = 43f * num;
		float tracking = 19f * num;
		float num3 = 10f * num;
		float num4 = DayClockWidth(num2, dayClockLine, tracking, lines.Time) + num3 * 2f;
		float baseline = num3 + 44f * num;
		float baseline2 = num3 + 75f * num - dayClockLine.Metrics.Ascent;
		float num5 = num3 + 120f * num - dayClockLine.Metrics.Ascent;
		float num6 = num5 + dayClockLine.Metrics.Descent + num3;
		SKImageInfo sKImageInfo = new SKImageInfo(Math.Max(1, (int)MathF.Ceiling(num4 * scale)), Math.Max(1, (int)MathF.Ceiling(num6 * scale)), SKColorType.Bgra8888, SKAlphaType.Premul);
		if (_dayClockSurface == null || _dayClockSurface.Canvas.DeviceClipBounds.Width != sKImageInfo.Width || _dayClockSurface.Canvas.DeviceClipBounds.Height != sKImageInfo.Height)
		{
			_dayClockSurface?.Dispose();
			_dayClockSurface = SKSurface.Create(sKImageInfo);
			if (_dayClockSurface == null)
			{
				return null;
			}
		}
		SKCanvas canvas = _dayClockSurface.Canvas;
		canvas.Clear(new SKColor(0, 0, 0, 1));
		int count = canvas.Save();
		canvas.Scale(scale);
		try
		{
			float num7 = num4 / 2f;
			_text.Color = DayClockColour(colour);
			DayLetters.Draw(canvas, lines.Day, num7 - DayLetters.Width(lines.Day, num2, tracking) / 2f, baseline, num2, tracking, _text);
			DrawSpaced(canvas, lines.Date, num7, baseline2, dayClockLine, 0f);
			DrawSpaced(canvas, lines.Time, num7, num5, dayClockLine, 0f);
		}
		finally
		{
			canvas.RestoreToCount(count);
		}
		byte[] array = ArrayPool<byte>.Shared.Rent(sKImageInfo.BytesSize);
		fixed (byte* dstPixels = array)
		{
			if (!_dayClockSurface.ReadPixels(sKImageInfo, (nint)dstPixels, sKImageInfo.RowBytes, 0, 0))
			{
				ArrayPool<byte>.Shared.Return(array);
				return null;
			}
		}
		return new TilePicture(array, sKImageInfo.Width, sKImageInfo.Height, (float)sKImageInfo.Width / scale, (float)sKImageInfo.Height / scale, Array.Empty<TileHit>());
	}

	private float DayClockWidth(float cap, SKFont line, float tracking, string time)
	{
		if (Math.Abs(_dayClockWidth.Size - cap) > 0.01f)
		{
			float num = 0f;
			for (int i = 0; i < 7; i++)
			{
				num = Math.Max(num, DayLetters.Width(DayClock.Text(new DateTimeOffset(2026, 11, 2 + i, 12, 0, 0, TimeSpan.Zero), TimeFormatMode.Hour24, CultureInfo.InvariantCulture).Day, cap, tracking));
			}
			for (int j = 1; j <= 12; j++)
			{
				num = Math.Max(num, SpacedWidth(line, DayClock.Text(new DateTimeOffset(2026, j, 28, 12, 0, 0, TimeSpan.Zero), TimeFormatMode.Hour24, CultureInfo.InvariantCulture).Date, 0f));
			}
			_dayClockWidth = (Size: cap, Width: num);
		}
		return Math.Max(_dayClockWidth.Width, SpacedWidth(line, time, 0f));
	}

	private SKColor DayClockColour(string colour)
	{
		string text = DayClock.HexOf(colour);
		if (text == null || !SKColor.TryParse(text, out var color))
		{
			return Accent;
		}
		return color;
	}

	private void DrawSpaced(SKCanvas canvas, string text, float mid, float baseline, SKFont font, float tracking)
	{
		float num = mid - SpacedWidth(font, text, tracking) / 2f;
		foreach (string item in Letters(text))
		{
			canvas.DrawText(item, num, baseline, SKTextAlign.Left, font, _text);
			num += font.MeasureText(item) + tracking;
		}
	}

	private static float SpacedWidth(SKFont font, string text, float tracking)
	{
		float num = 0f;
		int num2 = 0;
		foreach (string item in Letters(text))
		{
			num += font.MeasureText(item);
			num2++;
		}
		return num + tracking * (float)Math.Max(0, num2 - 1);
	}

	[IteratorStateMachine(typeof(_003CLetters_003Ed__383))]
	private static IEnumerable<string> Letters(string text)
	{
		//yield-return decompiler failed: Unexpected instruction in Iterator.Dispose()
		return new _003CLetters_003Ed__383(-2)
		{
			_003C_003E3__text = text
		};
	}

	private void DisposeDayClock(bool picture)
	{
		_dayClockLine?.Dispose();
		_dayClockTileLine?.Dispose();
		_dayClockLine = (_dayClockTileLine = null);
		_dayClockFontsFor = -1f;
		_dayClockWidth = default((float, float));
		if (picture)
		{
			_dayClockSurface?.Dispose();
			_dayClockSurface = null;
		}
	}

	private void DrawDayClockTile(SKCanvas canvas, SKRect tile, float alpha, DateTimeOffset now)
	{
		DayClock.Lines lines = DayClock.Text(now, ClockFormat.Mode, CultureInfo.CurrentCulture);
		if (_dayClockTileLine == null)
		{
			// In the island the tile's small lines are in the island's one face; the rounded face stays on the desktop clock.
			_dayClockTileLine = new SKFont(BrandFonts.Inter(SKFontStyleWeight.Medium) ?? LineFace(), 10.5f)
			{
				Subpixel = true,
				Edging = SKFontEdging.Antialias
			};
		}
		SKFont dayClockTileLine = _dayClockTileLine;
		float num = tile.Width - 20f;
		float num2 = DayLetters.Width(lines.Day, 17.7f, 7.8f);
		float num3 = ((num2 > num) ? (num / num2) : 1f);
		float midX = tile.MidX;
		canvas.Save();
		canvas.Translate(midX, tile.Top + 29f);
		canvas.Scale(num3, num3);
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		DayLetters.Draw(canvas, lines.Day, (0f - num2) / 2f, 0f, 17.7f, 7.8f, _text);
		canvas.Restore();
		_text.Color = Secondary(176, alpha);
		DrawSpaced(canvas, lines.Date, midX, tile.Top + 47f, dayClockTileLine, 0f);
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		DrawSpaced(canvas, lines.Time, midX, tile.Bottom - 9f, dayClockTileLine, 0f);
	}

	private void DrawPingTile(SKCanvas canvas, SKRect tile, float alpha, WidgetExtras extras)
	{
		PingStats pingStats = extras.Ping ?? PingStats.Empty;
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		TileLabel(canvas, Ellipsize(extras.PingHost, _clockFont, 80f), num2, tile, alpha);
		if (!pingStats.HasData)
		{
			_text.Color = Secondary(153, alpha);
			Text(canvas, Loc.T("Pinging…"), num, tile.Top + 31f, SKTextAlign.Left, _clockFont, _text);
			return;
		}
		double? last = pingStats.Last;
		object obj;
		if (last.HasValue)
		{
			double valueOrDefault = last.GetValueOrDefault();
			obj = $"{valueOrDefault:0}";
		}
		else
		{
			obj = "—";
		}
		string text = (string)obj;
		_text.Color = ((pingStats.Quality == PingQuality.Lost) ? DangerRed : Paper).WithAlpha((byte)(255f * alpha));
		Text(canvas, text, num, tile.Top + 31f, SKTextAlign.Left, _bigMonoFont, _text);
		_text.Color = Secondary(153, alpha);
		Text(canvas, (!pingStats.Last.HasValue) ? Loc.T("lost") : "ms", num + Measure(_bigMonoFont, text) + 4f, tile.Top + 31f, SKTextAlign.Left, _clockFont, _text);
		string text2 = $"±{pingStats.Jitter.GetValueOrDefault():0}  ·  {pingStats.Loss:0}% {Loc.T("lost")}";
		Text(canvas, text2, num2, tile.Top + 34f, SKTextAlign.Right, _clockFont, _text);
		SKRect sKRect = new SKRect(num, tile.Bottom - 22f, num2, tile.Bottom - 7f);
		IReadOnlyList<double?> samples = pingStats.Samples;
		double num3 = Math.Max(60.0, (from s in samples
			where s.HasValue
			select s.Value).DefaultIfEmpty(0.0).Max());
		float num4 = sKRect.Width / 30f;
		for (int i = 0; i < samples.Count; i++)
		{
			float num5 = sKRect.Right - (float)(samples.Count - i) * num4;
			last = samples[i];
			if (last.HasValue)
			{
				double valueOrDefault2 = last.GetValueOrDefault();
				float num6 = MathF.Max(1.5f, sKRect.Height * (float)(valueOrDefault2 / num3));
				_fill.Color = Paper.WithAlpha((byte)((float)((valueOrDefault2 >= 100.0) ? 230 : 115) * alpha));
				canvas.DrawRect(num5 + 0.5f, sKRect.Bottom - num6, num4 - 1f, num6, _fill);
			}
			else
			{
				_fill.Color = DangerRed.WithAlpha((byte)(255f * alpha));
				canvas.DrawRect(num5 + 0.5f, sKRect.Top, num4 - 1f, 3f, _fill);
			}
		}
	}

	private void DrawPlayTimeTile(SKCanvas canvas, SKRect tile, float alpha, WidgetExtras extras)
	{
		AppTimeLog screen = extras.Screen;
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		Lucide.Draw(canvas, LucideIcon.Gamepad, num2 - 7f, tile.Top + 15f, 14f, Secondary(153, alpha));
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, AppTimeLog.Format(screen?.GameTotal ?? TimeSpan.Zero), num, tile.Top + 31f, SKTextAlign.Left, _bigFont, _text);
		IReadOnlyList<AppTimeEntry> readOnlyList = screen?.TopGames(2) ?? Array.Empty<AppTimeEntry>();
		if (readOnlyList.Count == 0)
		{
			_text.Color = Secondary(153, alpha);
			Text(canvas, Loc.T("No games yet today"), num, tile.Bottom - 12f, SKTextAlign.Left, _clockFont, _text);
			return;
		}
		for (int i = 0; i < readOnlyList.Count; i++)
		{
			DrawAppRow(canvas, num, num2, tile.Bottom - 26f + (float)i * 15f, readOnlyList[i], i, alpha, dot: false);
		}
	}

	private void DrawScreenTimeTile(SKCanvas canvas, SKRect tile, float alpha, WidgetExtras extras)
	{
		AppTimeLog? screen = extras.Screen;
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		Lucide.Draw(canvas, LucideIcon.Monitor, num2 - 7f, tile.Top + 15f, 14f, Secondary(153, alpha));
		TimeSpan timeSpan = screen?.Total ?? TimeSpan.Zero;
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, AppTimeLog.Format(timeSpan), num, tile.Top + 31f, SKTextAlign.Left, _bigFont, _text);
		IReadOnlyList<AppTimeEntry> readOnlyList = screen?.Top(ScreenTimeShades.Length) ?? Array.Empty<AppTimeEntry>();
		if (readOnlyList.Count == 0 || timeSpan <= TimeSpan.Zero)
		{
			_text.Color = Secondary(153, alpha);
			Text(canvas, Loc.T("Counting from now"), num, tile.Bottom - 12f, SKTextAlign.Left, _clockFont, _text);
			return;
		}
		SKRect rect = new SKRect(num, tile.Top + 39f, num2, tile.Top + 43f);
		_fill.Color = SKColors.White.WithAlpha((byte)(38f * alpha));
		canvas.DrawRoundRect(rect, 2f, _fill);
		float num3 = rect.Left;
		canvas.Save();
		canvas.ClipRoundRect(rect, 2f, SKClipOperation.Intersect, antialias: true);
		for (int i = 0; i < readOnlyList.Count; i++)
		{
			float num4 = rect.Width * (float)(readOnlyList[i].Time / timeSpan);
			_fill.Color = Paper.WithAlpha((byte)((float)(int)ScreenTimeShades[i] * alpha));
			canvas.DrawRect(num3, rect.Top, num4, rect.Height, _fill);
			num3 += num4;
		}
		canvas.Restore();
		DrawAppRow(canvas, num, num2, tile.Bottom - 10f, readOnlyList[0], 0, alpha, dot: true);
	}

	private void DrawAppRow(SKCanvas canvas, float left, float right, float baseline, AppTimeEntry entry, int index, float alpha, bool dot)
	{
		string text = AppTimeLog.Format(entry.Time);
		float num = left;
		if (dot)
		{
			_fill.Color = Paper.WithAlpha((byte)((float)(int)ScreenTimeShades[index % ScreenTimeShades.Length] * alpha));
			canvas.DrawCircle(left + 3f, baseline - 4f, 3f, _fill);
			num += 10f;
		}
		_text.Color = Secondary(176, alpha);
		Text(canvas, text, right, baseline, SKTextAlign.Right, _clockFont, _text);
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		Text(canvas, Ellipsize(entry.App, _clockFont, right - Measure(_clockFont, text) - 8f - num), num, baseline, SKTextAlign.Left, _clockFont, _text);
	}

	private void DrawAirTile(SKCanvas canvas, SKRect tile, float alpha, WeatherSnapshot weather)
	{
		int? usAqi = weather.UsAqi;
		if (usAqi.HasValue)
		{
			int valueOrDefault = usAqi.GetValueOrDefault();
			float num = tile.Left + 12f;
			float num2 = tile.Right - 12f;
			AirBand band = AirQuality.BandOf(valueOrDefault);
			TileLabel(canvas, Ellipsize(weather.Place, _clockFont, 90f), num2, tile, alpha);
			_text.Color = Paper.WithAlpha((byte)(255f * alpha));
			Text(canvas, valueOrDefault.ToString(), num, tile.Top + 31f, SKTextAlign.Left, _bigMonoFont, _text);
			_text.Color = Paper.WithAlpha((byte)(230f * alpha));
			Text(canvas, Ellipsize(AirWords(band), _clockFont, num2 - num - Measure(_bigMonoFont, valueOrDefault.ToString()) - 10f), num2, tile.Top + 34f, SKTextAlign.Right, _clockFont, _text);
			double? pm = weather.Pm25;
			if (pm.HasValue)
			{
				double valueOrDefault2 = pm.GetValueOrDefault();
				_text.Color = Secondary(153, alpha);
				Text(canvas, $"PM2.5 {valueOrDefault2:0} µg/m³", num, tile.Bottom - 8f, SKTextAlign.Left, _clockFont, _text);
			}
			SKRect rect = new SKRect(num, tile.Bottom - 26f, num2, tile.Bottom - 22f);
			_fill.Color = SKColors.White.WithAlpha((byte)(31f * alpha));
			canvas.DrawRoundRect(rect, 2f, _fill);
			float cx = rect.Left + rect.Width * Math.Clamp((float)valueOrDefault / 350f, 0f, 1f);
			_fill.Color = Paper.WithAlpha((byte)(255f * alpha));
			canvas.DrawCircle(cx, rect.MidY, 3.5f, _fill);
		}
		else
		{
			TileEmpty(canvas, tile, LucideIcon.Wind, (weather.HasData || weather.Note == "loading") ? Loc.T("Looking outside…") : NoWeatherWords(weather), alpha);
		}
	}

	private static string AirWords(AirBand band)
	{
		return band switch
		{
			AirBand.Good => Loc.T("Good"), 
			AirBand.Moderate => Loc.T("Moderate"), 
			AirBand.SensitiveGroups => Loc.T("Unhealthy for some"), 
			AirBand.Unhealthy => Loc.T("Unhealthy"), 
			AirBand.VeryUnhealthy => Loc.T("Very unhealthy"), 
			_ => Loc.T("Hazardous"), 
		};
	}

	private void DrawSunTile(SKCanvas canvas, SKRect tile, float alpha, WeatherSnapshot weather, DateTimeOffset now)
	{
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		MoonState moon = Moon.At(now);
		SKPoint centre = new SKPoint(num2 - 16f, tile.Top + 26f);
		DrawMoonDisc(canvas, centre, 13f, moon, alpha);
		_text.Color = Secondary(176, alpha);
		Text(canvas, Ellipsize(MoonWords(moon.Name), _clockFont, 92f), num2, tile.Bottom - 10f, SKTextAlign.Right, _clockFont, _text);
		DateTime? sunrise = weather.Sunrise;
		if (sunrise.HasValue)
		{
			DateTime valueOrDefault = sunrise.GetValueOrDefault();
			sunrise = weather.Sunset;
			if (sunrise.HasValue)
			{
				DateTime valueOrDefault2 = sunrise.GetValueOrDefault();
				DateTimeOffset dateTimeOffset = new DateTimeOffset(valueOrDefault, weather.UtcOffset);
				DateTimeOffset dateTimeOffset2 = new DateTimeOffset(valueOrDefault2, weather.UtcOffset);
				DrawSunRow(canvas, LucideIcon.Sunrise, ClockFormat.Time(dateTimeOffset.ToOffset(now.Offset)), num, tile.Top + 26f, alpha);
				DrawSunRow(canvas, LucideIcon.Sunset, ClockFormat.Time(dateTimeOffset2.ToOffset(now.Offset)), num, tile.Top + 50f, alpha);
				return;
			}
		}
		_text.Color = Secondary(153, alpha);
		Text(canvas, Ellipsize(Loc.T("Set a city for sun times"), _clockFont, num2 - num - 100f), num, tile.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
	}

	private static string MoonWords(string name)
	{
		return name switch
		{
			"New moon" => Loc.T("New moon"), 
			"Waxing crescent" => Loc.T("Waxing crescent"), 
			"First quarter" => Loc.T("First quarter"), 
			"Waxing gibbous" => Loc.T("Waxing gibbous"), 
			"Full moon" => Loc.T("Full moon"), 
			"Waning gibbous" => Loc.T("Waning gibbous"), 
			"Last quarter" => Loc.T("Last quarter"), 
			"Waning crescent" => Loc.T("Waning crescent"), 
			_ => name, 
		};
	}

	private void DrawSunRow(SKCanvas canvas, LucideIcon icon, string time, float left, float baseline, float alpha)
	{
		Lucide.Draw(canvas, icon, left + 6f, baseline - 4f, 13f, Secondary(176, alpha));
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		Text(canvas, time, left + 17f, baseline, SKTextAlign.Left, _monoFont, _text);
	}

	private void DrawMoonDisc(SKCanvas canvas, SKPoint centre, float r, MoonState moon, float alpha)
	{
		_fill.Color = SKColors.White.WithAlpha((byte)(34f * alpha));
		canvas.DrawCircle(centre, r, _fill);
		bool flag = moon.Age < 0.5;
		float num = (float)Math.Cos(Math.PI * 2.0 * moon.Age) * r;
		using SKPath sKPath = new SKPath();
		SKPoint point = new SKPoint(centre.X, centre.Y - r);
		sKPath.MoveTo(point);
		sKPath.ArcTo(new SKRect(centre.X - r, centre.Y - r, centre.X + r, centre.Y + r), -90f, flag ? 180f : (-180f), forceMoveTo: false);
		float num2 = Math.Abs(num);
		SKRect oval = new SKRect(centre.X - num2, centre.Y - r, centre.X + num2, centre.Y + r);
		bool flag2 = num > 0f;
		float sweepAngle = ((flag == flag2) ? (-180f) : 180f);
		if (num2 > 0.01f)
		{
			sKPath.ArcTo(oval, 90f, sweepAngle, forceMoveTo: false);
		}
		else
		{
			sKPath.LineTo(point);
		}
		sKPath.Close();
		_fill.Color = Paper.WithAlpha((byte)(240f * alpha));
		canvas.DrawPath(sKPath, _fill);
	}

	private void DrawProgressTile(SKCanvas canvas, SKRect tile, float alpha, DateTimeOffset now)
	{
		TimeProgress timeProgress = TimeProgress.At(now.DateTime, CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
		(string, double)[] array = new(string, double)[4]
		{
			(Loc.T("Day"), timeProgress.Day),
			(Loc.T("Week"), timeProgress.Week),
			(Loc.T("Month"), timeProgress.Month),
			(now.Year.ToString(), timeProgress.Year)
		};
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		float num3 = array.Max(((string Label, double Share) r) => Measure(_clockFont, r.Label)) + 8f;
		float num4 = Measure(_clockFont, "100%") + 6f;
		float num5 = (tile.Height - 16f) / (float)array.Length;
		for (int i = 0; i < array.Length; i++)
		{
			(string, double) tuple = array[i];
			string item = tuple.Item1;
			double item2 = tuple.Item2;
			float num6 = tile.Top + 8f + num5 * ((float)i + 0.5f);
			_text.Color = Secondary(176, alpha);
			Text(canvas, item, num, num6 + 4f, SKTextAlign.Left, _clockFont, _text);
			_text.Color = Paper.WithAlpha((byte)(230f * alpha));
			Text(canvas, $"{item2 * 100.0:0}%", num2, num6 + 4f, SKTextAlign.Right, _clockFont, _text);
			SKRect rect = new SKRect(num + num3, num6 - 2f, num2 - num4, num6 + 2f);
			_fill.Color = SKColors.White.WithAlpha((byte)(31f * alpha));
			canvas.DrawRoundRect(rect, 2f, _fill);
			_fill.Color = Paper.WithAlpha((byte)(208f * alpha));
			canvas.DrawRoundRect(new SKRect(rect.Left, rect.Top, rect.Left + rect.Width * (float)Math.Clamp(item2, 0.0, 1.0), rect.Bottom), 2f, _fill);
		}
	}

	private void DrawDeckPanel(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		SKRect area = new SKRect(island.Left + 16f, island.Top + 28f, island.Right - 16f, island.Bottom - 12f);
		DeckPanelState deck = panels.Deck;
		DeckPendingPhone pending = deck.Pending;
		if ((object)pending != null)
		{
			DrawDeckQuestion(canvas, area, pending, alpha);
			return;
		}
		bool[][] modules = deck.Modules;
		if (modules != null && modules.Length > 0)
		{
			DrawDeckCode(canvas, area, deck, alpha);
		}
		else if (deck.State == DeckState.On)
		{
			DrawDeckPhones(canvas, area, deck, alpha);
		}
		else
		{
			DrawDeckOff(canvas, area, deck, alpha);
		}
	}

	private void DrawDeckLines(SKCanvas canvas, float x, float y, float width, float alpha, string title, params string[] lines)
	{
		_text.Color = Paper.WithAlpha((byte)(240f * alpha));
		Text(canvas, Ellipsize(title, _subtitleFont, width), x, y, SKTextAlign.Left, _subtitleFont, _text);
		_text.Color = Secondary(153, alpha);
		foreach (string text in lines)
		{
			y += 17f;
			Text(canvas, Ellipsize(text, _clockFont, width), x, y, SKTextAlign.Left, _clockFont, _text);
		}
	}

	private void DrawDeckOff(SKCanvas canvas, SKRect area, DeckPanelState deck, float alpha)
	{
		SKPoint? layoutPointer = LayoutPointer;
		float cy = area.Bottom - 14f;
		switch (deck.State)
		{
		case DeckState.Starting:
			DrawDeckLines(canvas, area.Left, area.Top + 26f, area.Width, alpha, Loc.T("PC Deck"), Loc.T("Starting…"));
			break;
		case DeckState.NoNetwork:
			DrawDeckLines(canvas, area.Left, area.Top + 26f, area.Width, alpha, Loc.T("No network"), Loc.T("Connect this PC to Wi-Fi or Ethernet, then try again."));
			DrawPillButton(canvas, area.Left, cy, Loc.T("Try again"), LucideIcon.Refresh, lit: true, IslandHit.DeckToggle, alpha, layoutPointer);
			break;
		case DeckState.PublicNetwork:
		{
			DrawDeckLines(canvas, area.Left, area.Top + 26f, area.Width, alpha, Loc.T("This network is set to Public"), Loc.T("PC Deck can control this PC, so it stays off on Public networks."), Loc.T("On your own Wi-Fi, set the network to Private in Windows."));
			float left2 = DrawPillButton(canvas, area.Left, cy, Loc.T("Network settings"), LucideIcon.Settings, lit: false, IslandHit.DeckNetwork, alpha, layoutPointer) + 6f;
			DrawPillButton(canvas, left2, cy, Loc.T("Try again"), LucideIcon.Refresh, lit: true, IslandHit.DeckToggle, alpha, layoutPointer);
			break;
		}
		case DeckState.Failed:
			DrawDeckLines(canvas, area.Left, area.Top + 26f, area.Width, alpha, Loc.T("PC Deck could not start"), Loc.T("Try again. If it keeps failing, restart Moku."));
			DrawPillButton(canvas, area.Left, cy, Loc.T("Try again"), LucideIcon.Refresh, lit: true, IslandHit.DeckToggle, alpha, layoutPointer);
			break;
		default:
		{
			// The name and the switch; the feature tour belongs to Settings, not to the island.
			DrawDeckLines(canvas, area.Left, area.Top + 26f, area.Width, alpha, Loc.T("PC Deck"));
			float left = DrawPillButton(canvas, area.Left, cy, Loc.T("Turn on"), LucideIcon.Power, lit: true, IslandHit.DeckToggle, alpha, layoutPointer) + 6f;
			DrawDeckTutorial(canvas, left, area.Right, cy, deck, alpha, layoutPointer);
			break;
		}
		}
	}

	private void DrawDeckCode(SKCanvas canvas, SKRect area, DeckPanelState deck, float alpha)
	{
		SKRect box = SKRect.Create(area.Right - 164f, area.Top + (area.Height - 164f) / 2f, 164f, 164f);
		DrawDeckQr(canvas, deck.Modules, box, alpha);
		float num = box.Left - area.Left - 12f;
		DrawDeckLines(canvas, area.Left, area.Top + 18f, num, alpha, Loc.T("Scan with your phone"), Loc.T("Same Wi-Fi, phone's camera."));
		_text.Color = Secondary(153, alpha);
		Text(canvas, Ellipsize(Loc.T("Your browser warns first:"), _clockFont, num), area.Left, area.Top + 62f, SKTextAlign.Left, _clockFont, _text);
		Text(canvas, Ellipsize(Loc.T("choose to continue anyway."), _clockFont, num), area.Left, area.Top + 79f, SKTextAlign.Left, _clockFont, _text);
		string typedCode = deck.TypedCode;
		if (typedCode != null && typedCode.Length > 3)
		{
			Text(canvas, Ellipsize(Loc.T("In the Home Screen app, type:"), _clockFont, num), area.Left, area.Top + 104f, SKTextAlign.Left, _clockFont, _text);
			_text.Color = Paper.WithAlpha((byte)(240f * alpha));
			Text(canvas, typedCode.Substring(0, 3) + " " + typedCode.Substring(3), area.Left, area.Top + 131f, SKTextAlign.Left, _bigMonoFont, _text);
		}
		SKPoint? layoutPointer = LayoutPointer;
		float cy = area.Bottom - 14f;
		float left = DrawPillButton(canvas, area.Left, cy, Loc.T("Turn off"), LucideIcon.Power, lit: false, IslandHit.DeckToggle, alpha, layoutPointer) + 6f;
		if (deck.Phones.Count > 0)
		{
			left = DrawPillButton(canvas, left, cy, Loc.T("Done"), null, lit: false, IslandHit.DeckCancelCode, alpha, layoutPointer) + 6f;
		}
		DrawDeckTutorial(canvas, left, box.Left - 6f, cy, deck, alpha, layoutPointer);
	}

	private void DrawDeckTutorial(SKCanvas canvas, float left, float right, float cy, DeckPanelState deck, float alpha, SKPoint? pointer)
	{
		if (deck.HasTutorial)
		{
			string text = Loc.T("Tutorial");
			if (!(left + Measure(_clockFont, text) + 38f > right))
			{
				DrawPillButton(canvas, left, cy, text, LucideIcon.Play, lit: false, IslandHit.DeckTutorial, alpha, pointer);
			}
		}
	}

	private void DrawDeckQr(SKCanvas canvas, bool[][] modules, SKRect box, float alpha)
	{
		float scaleX = canvas.TotalMatrix.ScaleX;
		_fill.Color = SKColors.White.WithAlpha((byte)(255f * alpha));
		canvas.DrawRoundRect(box, Round(12f), _fill);
		int num = modules.Length;
		float num2 = MathF.Max(1f, MathF.Floor((box.Width - 16f) * scaleX / (float)num)) / scaleX;
		float num3 = MathF.Round((box.Left + (box.Width - num2 * (float)num) / 2f) * scaleX) / scaleX;
		float num4 = MathF.Round((box.Top + (box.Height - num2 * (float)num) / 2f) * scaleX) / scaleX;
		_fill.Color = SKColors.Black.WithAlpha((byte)(255f * alpha));
		_fill.IsAntialias = false;
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				if (modules[i][j])
				{
					canvas.DrawRect(num3 + (float)j * num2, num4 + (float)i * num2, num2, num2, _fill);
				}
			}
		}
		_fill.IsAntialias = true;
	}

	private void DrawDeckQuestion(SKCanvas canvas, SKRect area, DeckPendingPhone phone, float alpha)
	{
		DrawDeckLines(canvas, area.Left, area.Top + 26f, area.Width, alpha, Loc.T("Allow this phone to control your PC?"), phone.Name + " · " + phone.Address, Loc.T("It can use the mouse and keyboard and open apps."), Loc.T("Only allow a phone you know."));
		SKPoint? layoutPointer = LayoutPointer;
		float cy = area.Bottom - 14f;
		float left = DrawPillButton(canvas, area.Left, cy, Loc.T("Allow"), LucideIcon.Check, lit: true, IslandHit.DeckAllow, alpha, layoutPointer) + 6f;
		DrawPillButton(canvas, left, cy, Loc.T("Refuse"), LucideIcon.X, lit: false, IslandHit.DeckRefuse, alpha, layoutPointer);
	}

	private void DrawDeckPhones(SKCanvas canvas, SKRect area, DeckPanelState deck, float alpha)
	{
		SKPoint? layoutPointer = LayoutPointer;
		float num = area.Top + 18f;
		_text.Color = Paper.WithAlpha((byte)(240f * alpha));
		Text(canvas, Loc.T("PC Deck is on"), area.Left, num, SKTextAlign.Left, _subtitleFont, _text);
		num += 12f;
		if (deck.Phones.Count == 0)
		{
			_text.Color = Secondary(153, alpha);
			Text(canvas, Loc.T("No phones yet. Add one to scan the code."), area.Left, num + 16f, SKTextAlign.Left, _clockFont, _text);
		}
		int num2 = Math.Min(deck.Phones.Count, 3);
		for (int i = 0; i < num2; i++)
		{
			DeckPhoneRow deckPhoneRow = deck.Phones[i];
			float num3 = num + 26f * ((float)i + 0.5f);
			_fill.Color = (deckPhoneRow.Live ? Accent : Paper.WithAlpha(64)).WithAlpha((byte)((float)(deckPhoneRow.Live ? 255 : 64) * alpha));
			canvas.DrawRect(SKRect.Create(area.Left + 1f, num3 - 2.5f, 5f, 5f), _fill);
			_text.Color = Paper.WithAlpha((byte)(224f * alpha));
			Text(canvas, Ellipsize(deckPhoneRow.Name, _clockFont, area.Width - 130f), area.Left + 14f, num3 + 4f, SKTextAlign.Left, _clockFont, _text);
			_text.Color = Secondary(128, alpha);
			Text(canvas, deckPhoneRow.Live ? Loc.T("Connected") : Loc.T("Allowed"), area.Right - 32f, num3 + 4f, SKTextAlign.Right, _clockFont, _text);
			SKRect rect = SKRect.Create(area.Right - 24f, num3 - 12f, 24f, 24f);
			Lucide.Draw(canvas, LucideIcon.X, rect.MidX, rect.MidY, 12f, Secondary(Over(layoutPointer, rect) ? 255 : 128, alpha));
			AddHit(IslandHit.DeckRemovePhone, rect, i);
		}
		float cy = area.Bottom - 14f;
		float left = DrawPillButton(canvas, area.Left, cy, Loc.T("Turn off"), LucideIcon.Power, lit: false, IslandHit.DeckToggle, alpha, layoutPointer) + 6f;
		left = DrawPillButton(canvas, left, cy, Loc.T("Add phone"), LucideIcon.Plus, lit: true, IslandHit.DeckAddPhone, alpha, layoutPointer) + 6f;
		DrawDeckTutorial(canvas, left, area.Right, cy, deck, alpha, layoutPointer);
	}

	private void ForgetFeel(CardPanel panel)
	{
		if (panel != _feelPanel)
		{
			_feelPanel = panel;
			_hoverK.Clear();
			_pressK.Clear();
			if (panel != CardPanel.Controls)
			{
				_mixerOffset = float.NaN;
				_mixerPeaks.Clear();
				MixerExtent = default((float, float));
				_mixerTrack = SKRect.Empty;
			}
		}
	}

	private void TickFeel(double seconds)
	{
		_frameDt = (double.IsNaN(_lastFrameSeconds) ? 0f : ((float)Math.Clamp(seconds - _lastFrameSeconds, 0.0, 0.1)));
		_lastFrameSeconds = seconds;
		_frameSeconds = seconds;
		Animating = false;
		LiveFrames = false;
	}

	private void KeepLive()
	{
		if (!ReduceMotion)
		{
			LiveFrames = true;
		}
	}

	private void WaitLive()
	{
		LiveFrames = true;
	}

	private static bool Over(SKPoint? pointer, SKRect rect)
	{
		if (pointer.HasValue)
		{
			SKPoint valueOrDefault = pointer.GetValueOrDefault();
			return rect.Contains(valueOrDefault);
		}
		return false;
	}

	private bool Pressed(IslandHit kind, SKPoint? pointer, SKRect rect, int index = 0)
	{
		if (PressedHit.Kind == kind && PressedHit.Index == index)
		{
			return Over(pointer, rect);
		}
		return false;
	}

	private float HoverK(IslandHit kind, bool over, int index = 0)
	{
		return EaseControl(_hoverK, (kind, index), over, 12f);
	}

	private float PressK(IslandHit kind, bool pressed, int index = 0)
	{
		return EaseControl(_pressK, (kind, index), pressed, 22f);
	}

	private float EaseControl(Dictionary<(IslandHit, int), float> table, (IslandHit, int) key, bool on, float rate)
	{
		float num = (on ? 1f : 0f);
		if (_offscreen)
		{
			return num;
		}
		float num2 = Ease(table.GetValueOrDefault(key), num, rate, _frameDt);
		if (Unsettled(num2, num))
		{
			Animating = true;
		}
		else
		{
			num2 = num;
		}
		table[key] = num2;
		return num2;
	}

	private void DrawHoverSquare(SKCanvas canvas, SKRect box, float radius, float hover, float alpha)
	{
		if (!(hover <= 0.003f))
		{
			_fill.Color = SKColors.White.WithAlpha((byte)(46f * hover * alpha));
			canvas.DrawRoundRect(box, Round(radius), _fill);
		}
	}

	private float RimStrength(SKRect rect)
	{
		return Math.Clamp(((Vertical ? rect.Width : rect.Height) - 4f) / 16f, 0.2f, 1f);
	}

	private bool DrawLiquidGlass(SKCanvas canvas, SKPath shape, SKRect rect, float radius, float flare)
	{
		GlassBackdrop glassBackdrop = GlassBackdrop;
		if ((object)glassBackdrop == null)
		{
			return false;
		}
		SKMatrix totalMatrix = canvas.TotalMatrix;
		SKRect sKRect = totalMatrix.MapRect(rect);
		float scaleX = totalMatrix.ScaleX;
		float num = radius * scaleX;
		bool flag = flare > 0.01f;
		float edgePx = Side switch
		{
			IslandSide.Left => sKRect.Left, 
			IslandSide.Right => sKRect.Right, 
			_ => sKRect.Top, 
		};
		float num2 = (flag ? (MathF.Min(flare, (Vertical ? rect.Width : rect.Height) / 2f) * scaleX) : 0f);
		SKRect sKRect2 = (flag ? (Side switch
		{
			IslandSide.Left => new SKRect(sKRect.Left - num, sKRect.Top, sKRect.Right, sKRect.Bottom), 
			IslandSide.Right => new SKRect(sKRect.Left, sKRect.Top, sKRect.Right + num, sKRect.Bottom), 
			_ => new SKRect(sKRect.Left, sKRect.Top - num, sKRect.Right, sKRect.Bottom), 
		}) : sKRect);
		sKRect = sKRect2;
		float rimStrength = RimStrength(rect) * (Vertical ? 0.5f : 1f);
		float legible = LegibleTintAlpha(glassBackdrop);
		var glassKey = (glassBackdrop.Image.Handle, glassBackdrop.Origin, glassBackdrop.Scale, glassBackdrop.Luminance, sKRect, num, scaleX, Theme.Pill.WithAlpha((byte)(legible * 255f)), StageOnScreen, num2, edgePx, Side, rimStrength);
		if (_liquidGlassShader == null || _liquidGlassKey != glassKey)
		{
			_liquidGlassShader?.Dispose();
			_liquidGlassShader = LiquidGlass.Shader(glassBackdrop, sKRect, num, scaleX, Theme.Pill, StageOnScreen, num2, edgePx, Side, rimStrength, legible);
			_liquidGlassPaint.Shader = _liquidGlassShader;
			_liquidGlassKey = glassKey;
		}
		if (_liquidGlassShader == null)
		{
			return false;
		}
		canvas.Save();
		canvas.ClipPath(shape, SKClipOperation.Intersect, antialias: true);
		canvas.ResetMatrix();
		canvas.DrawRect(Vertical ? SKRect.Inflate(sKRect, 2f, 2f + num2) : SKRect.Inflate(sKRect, 2f + num2, 2f), _liquidGlassPaint);
		canvas.Restore();
		return true;
	}

	internal static SKColor BatteryColor(int percent, bool charging)
	{
		if (!charging && percent <= 50)
		{
			if (percent <= 20)
			{
				return DangerRed;
			}
			return BatteryYellow;
		}
		return ChargeGreen;
	}

	private void DrawVolumeHud(SKCanvas canvas, SKRect island, float alpha, VolumeSnapshot volume)
	{
		byte alpha2 = (byte)(255f * alpha);
		float midY = island.MidY;
		float num = island.Left + 16f;
		float num2 = (volume.Muted ? 0f : Math.Clamp(volume.Level, 0f, 1f));
		LucideIcon icon = (volume.Muted ? LucideIcon.VolumeX : ((num2 > 0.66f) ? LucideIcon.Volume : ((num2 > 0.01f) ? LucideIcon.Volume1 : LucideIcon.VolumeX)));
		Lucide.Draw(canvas, icon, num + 9f, midY, 22f, Paper.WithAlpha(alpha2));
		DrawLevelBar(canvas, num + 34f, island.Right - 16f, midY, num2, alpha);
	}

	private void DrawBrightnessHud(SKCanvas canvas, SKRect island, float alpha, BrightnessSnapshot brightness)
	{
		byte alpha2 = (byte)(255f * alpha);
		float midY = island.MidY;
		float cx = island.Left + 27f;
		float level = (float)Math.Clamp(brightness.Percent, 0, 100) / 100f;
		Lucide.Draw(canvas, LucideIcon.Sun, cx, midY, 22f, Paper.WithAlpha(alpha2));
		DrawLevelBar(canvas, island.Left + 50f, island.Right - 16f, midY, level, alpha);
	}

	private void DrawLevelBar(SKCanvas canvas, float left, float right, float cy, float level, float alpha)
	{
		SKRect rect = new SKRect(left, cy - 3f, right, cy + 3f);
		_fill.Color = TrackColor.WithAlpha((byte)(51f * alpha));
		canvas.DrawRoundRect(rect, 3f, _fill);
		if (level > 0f)
		{
			_fill.Color = Accent.WithAlpha((byte)(255f * alpha));
			canvas.DrawRoundRect(new SKRect(left, rect.Top, left + rect.Width * level, rect.Bottom), 3f, _fill);
		}
	}

	private static SKImage? LoadLogo()
	{
		try
		{
			using Stream stream = typeof(IslandRenderer).Assembly.GetManifestResourceStream("Moku.Assets.logo-128.png");
			if (stream == null)
			{
				return null;
			}
			using SKData data = SKData.Create(stream);
			return SKImage.FromEncodedData(data);
		}
		catch (Exception ex)
		{
			Log.Write("Welcome logo: " + ex.Message);
			return null;
		}
	}

	private void DrawWelcome(SKCanvas canvas, SKRect island, float alpha)
	{
		byte alpha2 = (byte)(255f * alpha);
		SKRect dest = SKRect.Create(island.Left + 16f, island.MidY - 20f, 40f, 40f);
		SKImage value = Logo.Value;
		if (value != null)
		{
			canvas.DrawImage(value, dest, ArtSampling, ImagePaint(Paper.WithAlpha(alpha2)));
		}
		float num = dest.Right + 12f;
		float maxWidth = island.Right - 18f - num;
		_text.Color = Paper.WithAlpha(alpha2);
		Text(canvas, Ellipsize(Loc.T("Moku is running"), _titleFont, maxWidth), num, island.MidY - 4f, SKTextAlign.Left, _titleFont, _text);
		_text.Color = Secondary(153, alpha);
		Text(canvas, Ellipsize(Loc.T("Play music and hover here. Settings: tray icon."), _subtitleFont, maxWidth), num, island.MidY + 16f, SKTextAlign.Left, _subtitleFont, _text);
	}

	private void DrawNotification(SKCanvas canvas, SKRect island, float alpha, HudContent hud)
	{
		NotificationItem notification = hud.Notification;
		if ((object)notification != null)
		{
			AddHit(IslandHit.Notification, island);
			bool flag = hud.StackCount > 1;
			int num = Math.Clamp(hud.StackIndex, 0, Math.Max(0, hud.StackCount - 1));
			if ((object)notification != _noticeDrawn)
			{
				bool flag2 = (object)_noticeDrawn != null && alpha > 0.5f;
				_noticeSlide = ((!flag2) ? 0f : ((num > _noticeDrawnIndex) ? 1f : (-1f)));
				_noticeDrawn = notification;
			}
			_noticeDrawnIndex = num;
			_noticeSlide = Ease(_noticeSlide, 0f, 16f, _frameDt);
			if (MathF.Abs(_noticeSlide) > 0.01f)
			{
				Animating = true;
			}
			else
			{
				_noticeSlide = 0f;
			}
			if (flag)
			{
				DrawNoticePeek(canvas, island, alpha, hud.StackCount - 1 - num);
				DrawStackPosition(canvas, island, alpha, num, hud.StackCount);
			}
			canvas.Save();
			canvas.Translate(0f, _noticeSlide * 18f);
			DrawNotificationContent(canvas, island, alpha * (1f - MathF.Abs(_noticeSlide) * 0.8f), notification, flag ? StackColumnWidth(hud.StackCount) : 0f);
			canvas.Restore();
		}
	}

	private float StackColumnWidth(int count)
	{
		if (count > 5)
		{
			return Measure(_monoFont, "9/9") + 6f;
		}
		return 12f;
	}

	private void DrawStackPosition(SKCanvas canvas, SKRect island, float alpha, int index, int count)
	{
		float num = island.Right - 16f;
		if (count > 5)
		{
			_text.Color = Secondary(153, alpha);
			Text(canvas, $"{index + 1}/{count}", num + 2f, island.MidY + 4f, SKTextAlign.Right, _monoFont, _text);
			return;
		}
		float num2 = (float)(count - 1) * 8f + 10f;
		float num3 = island.MidY - num2 / 2f;
		for (int i = 0; i < count; i++)
		{
			float num4 = ((i == index) ? 10f : 4f);
			_fill.Color = ((i == index) ? Accent.WithAlpha((byte)(230f * alpha)) : Paper.WithAlpha((byte)(76f * alpha)));
			canvas.DrawRoundRect(SKRect.Create(num - 2f, num3, 4f, num4), 2f, _fill);
			num3 += num4 + 4f;
		}
	}

	private void DrawNoticePeek(SKCanvas canvas, SKRect island, float alpha, int behind)
	{
		if (behind > 0)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)(28f * alpha));
			canvas.DrawRoundRect(new SKRect(island.Left + 44f, island.Bottom - 7f, island.Right - 44f, island.Bottom + 6f), Round(6f), _fill);
		}
	}

	private void DrawNotificationContent(SKCanvas canvas, SKRect island, float alpha, NotificationItem item, float reserve)
	{
		// 16 dip padding, the 36-dip icon on the left, then a one-line 13-dip title and up to two 12-dip
		// body lines (line height 16) that never run under the icon or past the right edge. The pop-up
		// takes the height of that text.
		byte alpha2 = (byte)(255f * alpha);
		float num = 36f;
		float num2 = island.Left + 16f + num + 12f;
		float maxWidth = island.Right - 16f - reserve - num2;
		string text2 = ((item.Body.Length > 0) ? item.Body.Replace('\n', ' ') : item.AppName);
		string[] body = ((text2.Length > 0) ? Wrap(text2, _noticeBodyFont, maxWidth, 2) : Array.Empty<string>());
		float textHeight = 16f + (float)body.Length * 16f;
		float height = MathF.Max(36f, textHeight) + 32f;
		_noticeFitHeight = height;
		float top = island.Top + 16f + MathF.Max(0f, (36f - textHeight) / 2f);
		SKRect sKRect = SKRect.Create(island.Left + 16f, island.Top + 16f, num, num);
		using SKRoundRect rect = new SKRoundRect(sKRect, Round(9f));
		if (item.Icon != null)
		{
			canvas.Save();
			canvas.ClipRoundRect(rect, SKClipOperation.Intersect, antialias: true);
			canvas.DrawImage(item.Icon, CoverFit(item.Icon, sKRect), ArtSampling, ImagePaint(Paper.WithAlpha(alpha2)));
			canvas.Restore();
		}
		else
		{
			_fill.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(31f * alpha));
			canvas.DrawRoundRect(rect, _fill);
			if (item.Glyph != 0)
			{
				DrawNoticeGlyph(canvas, item.Glyph, sKRect.MidX, sKRect.MidY, num * 0.5f, Paper.WithAlpha((byte)(224f * alpha)));
			}
			else
			{
				_text.Color = Paper.WithAlpha((byte)(204f * alpha));
				string text = ((item.AppName.Length > 0) ? item.AppName.Substring(0, 1).ToUpperInvariant() : "•");
				Text(canvas, text, sKRect.MidX, sKRect.MidY + 6f, SKTextAlign.Center, _titleFont, _text);
			}
		}
		_text.Color = Paper.WithAlpha(alpha2);
		string title = ((item.Title.Length > 0) ? item.Title : item.AppName);
		Text(canvas, Ellipsize(title, _noticeTitleFont, maxWidth), num2, top + 12f, SKTextAlign.Left, _noticeTitleFont, _text);
		_text.Color = Secondary(160, alpha);
		for (int i = 0; i < body.Length; i++)
		{
			Text(canvas, body[i], num2, top + 12f + 17f + (float)i * 16f, SKTextAlign.Left, _noticeBodyFont, _text);
		}
	}

	// Height the last drawn notification needs (read back by DrawFrame for the model).
	private float _noticeFitHeight = float.NaN;

	private void DrawMessageHud(SKCanvas canvas, SKRect island, float alpha, HudContent hud)
	{
		byte alpha2 = (byte)(255f * alpha);
		float midY = island.MidY;
		float num = island.Left + 22f;
		_fill.Color = Accent.WithAlpha(alpha2);
		canvas.DrawCircle(num, midY, 8f, _fill);
		_stroke.StrokeWidth = 2f;
		_stroke.Color = Theme.Pill.WithAlpha(alpha2);
		canvas.DrawLine(num - 3.5f, midY, num - 1f, midY + 2.8f, _stroke);
		canvas.DrawLine(num - 1f, midY + 2.8f, num + 4f, midY - 2.8f, _stroke);
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		Text(canvas, Ellipsize(hud.Message, _subtitleFont, island.Right - 16f - (num + 16f)), num + 16f, midY + 5f, SKTextAlign.Left, _subtitleFont, _text);
	}

	private void DrawMicHud(SKCanvas canvas, SKRect island, float alpha, bool muted)
	{
		float midY = island.MidY;
		float num = island.Left + 24f;
		DrawMicGlyph(canvas, num, midY, 11f, muted, alpha);
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		Text(canvas, muted ? Loc.T("Microphone muted") : Loc.T("Microphone on"), num + 20f, midY + 5f, SKTextAlign.Left, _subtitleFont, _text);
	}

	private void DrawLockKeyHud(SKCanvas canvas, SKRect island, float alpha, LockChange change)
	{
		byte alpha2 = (byte)(255f * alpha);
		float midY = island.MidY;
		float num = island.Left + 24f;
		Lucide.Draw(canvas, change.Key switch
		{
			LockKey.CapsLock => LucideIcon.ArrowBigUpDash, 
			LockKey.NumLock => LucideIcon.Hash, 
			_ => LucideIcon.ArrowDownUp, 
		}, num, midY, 22f, change.On ? Accent.WithAlpha(alpha2) : Paper.WithAlpha((byte)(160f * alpha)));
		LockKey key = change.Key;
		bool on = change.On;
		string text = key switch
		{
			LockKey.CapsLock => (!on) ? Loc.T("Caps Lock off") : Loc.T("Caps Lock on"), 
			LockKey.NumLock => (!on) ? Loc.T("Num Lock off") : Loc.T("Num Lock on"), 
			_ => (!on) ? Loc.T("Scroll Lock off") : Loc.T("Scroll Lock on"), 
		};
		float num2 = island.Right - 20f;
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		Text(canvas, Ellipsize(text, _subtitleFont, num2 - 12f - (num + 20f)), num + 20f, midY + 5f, SKTextAlign.Left, _subtitleFont, _text);
		if (change.On)
		{
			_fill.Color = Accent.WithAlpha(alpha2);
			canvas.DrawCircle(num2, midY, 4f, _fill);
		}
		else
		{
			_stroke.StrokeWidth = 1.5f;
			_stroke.Color = Paper.WithAlpha((byte)(102f * alpha));
			canvas.DrawCircle(num2, midY, 3.5f, _stroke);
		}
	}

	private void DrawDeviceHud(SKCanvas canvas, SKRect island, float alpha, HudContent hud)
	{
		byte alpha2 = (byte)(255f * alpha);
		float midY = island.MidY;
		bool flag = hud.Kind == HudKind.DeviceConnected;
		// Every HUD leads with one 22-dip glyph at the same spot, as the volume and brightness HUDs do.
		Lucide.Draw(canvas, LucideIcon.Bluetooth, island.Left + 27f, midY, HudGlyphSize, (flag ? BluetoothBlue : Paper).WithAlpha(alpha2));
		float num = island.Right - 16f;
		string name = hud.Device.Name;
		string text = (flag ? "" : ("  " + Loc.T("disconnected")));
		string percent = ((flag && hud.Device.BatteryPercent.HasValue) ? $"{hud.Device.BatteryPercent.GetValueOrDefault()}%" : "");
		float maxWidth = num - HudTextLeft(island) - ((percent.Length > 0) ? (Measure(_valueMonoFont, percent) + 10f) : 0f);
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		Text(canvas, Ellipsize(name + text, _subtitleFont, maxWidth), HudTextLeft(island), midY + 5f, SKTextAlign.Left, _subtitleFont, _text);
		if (percent.Length > 0)
		{
			SKColor sKColor = BatteryColor(hud.Device.BatteryPercent.GetValueOrDefault(), charging: false);
			_text.Color = sKColor.WithAlpha(alpha2);
			Text(canvas, percent, num, midY + 5f, SKTextAlign.Right, _valueMonoFont, _text);
		}
	}

	private const float HudGlyphSize = 22f;

	private static float HudTextLeft(SKRect island)
	{
		return island.Left + 48f;
	}

	// A plain battery: rounded body, cap, level inside; charging adds a bolt cut out of the body.
	private void DrawBatteryGlyph(SKCanvas canvas, float cx, float cy, float level, SKColor tint, bool charging, float alpha)
	{
		SKRect body = SKRect.Create(cx - 11f, cy - 6f, 19f, 12f);
		_stroke.StrokeWidth = 1.5f;
		_stroke.Color = Paper.WithAlpha((byte)(170f * alpha));
		canvas.DrawRoundRect(SKRect.Inflate(body, -0.75f, -0.75f), 3f, _stroke);
		_fill.Color = Paper.WithAlpha((byte)(170f * alpha));
		canvas.DrawRoundRect(SKRect.Create(body.Right + 1.25f, cy - 2.25f, 1.75f, 4.5f), 0.9f, _fill);
		SKRect inner = SKRect.Inflate(body, -3f, -3f);
		float width = inner.Width * Math.Clamp(level, 0f, 1f);
		if (width > 0.5f)
		{
			_fill.Color = tint.WithAlpha((byte)(255f * alpha));
			canvas.DrawRoundRect(SKRect.Create(inner.Left, inner.Top, MathF.Max(1.5f, width), inner.Height), 1.25f, _fill);
		}
		if (charging)
		{
			using SKPath bolt = new SKPath();
			bolt.MoveTo(body.MidX + 1.2f, body.Top - 1.5f);
			bolt.LineTo(body.MidX - 3.2f, cy + 0.8f);
			bolt.LineTo(body.MidX - 0.2f, cy + 0.8f);
			bolt.LineTo(body.MidX - 1.2f, body.Bottom + 1.5f);
			bolt.LineTo(body.MidX + 3.2f, cy - 0.8f);
			bolt.LineTo(body.MidX + 0.2f, cy - 0.8f);
			bolt.Close();
			_stroke.StrokeWidth = 2f;
			_stroke.Color = Theme.Pill.WithAlpha((byte)(255f * alpha));
			canvas.DrawPath(bolt, _stroke);
			_fill.Color = Paper.WithAlpha((byte)(255f * alpha));
			canvas.DrawPath(bolt, _fill);
		}
	}

	private void DrawBatteryHud(SKCanvas canvas, SKRect island, float alpha, HudContent hud)
	{
		byte alpha2 = (byte)(255f * alpha);
		float midY = island.MidY;
		int num = Math.Clamp(hud.Power.Percent, 0, 100);
		SKColor sKColor = BatteryColor(num, hud.Kind == HudKind.Charging);
		bool flag = hud.Kind == HudKind.Charging;
		DrawBatteryGlyph(canvas, island.Left + 27f, midY, (float)num / 100f, sKColor, flag, alpha);
		string text = hud.Kind switch
		{
			HudKind.Charging => Loc.T("Charging"), 
			HudKind.Unplugged => Loc.T("On battery"), 
			HudKind.LowBattery => (num <= 10) ? Loc.T("Battery critical") : Loc.T("Low battery"), 
			_ => "", 
		};
		if (hud.Message.Length > 0)
		{
			text = ((text.Length > 0) ? (text + ", " + hud.Message) : hud.Message);
		}
		string text2 = $"{num}%";
		float num4 = Measure(_valueMonoFont, text2);
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		Text(canvas, Ellipsize(text, _subtitleFont, island.Right - 16f - num4 - 10f - HudTextLeft(island)), HudTextLeft(island), midY + 5f, SKTextAlign.Left, _subtitleFont, _text);
		_text.Color = sKColor.WithAlpha(alpha2);
		Text(canvas, text2, island.Right - 16f, midY + 5f, SKTextAlign.Right, _valueMonoFont, _text);
	}

	private void DrawRestingFace(SKCanvas canvas, SKRect island, float alpha, PanelContent panels, DateTimeOffset now)
	{
		if (Vertical)
		{
			DrawIdleFaceUpright(canvas, island, alpha, panels, now);
		}
		else
		{
			DrawIdleFace(canvas, island, alpha, panels, now);
		}
	}

	private void DrawIdleFace(SKCanvas canvas, SKRect island, float alpha, PanelContent panels, DateTimeOffset now)
	{
		float num = island.Left + 14f;
		float num2 = island.Right - 14f;
		float num3 = (num + num2) / 2f;
		float num4 = island.MidY + 4.5f;
		byte alpha2 = (byte)(255f * alpha);
		switch (panels.Idle.Face)
		{
		case IdleFaceKind.Time:
			DrawIdleTime(canvas, num3, num4, SKTextAlign.Center, now, alpha);
			break;
		case IdleFaceKind.Date:
			_text.Color = Paper.WithAlpha(alpha2);
			Text(canvas, IdleDate(now), num3, num4, SKTextAlign.Center, _clockFont, _text);
			break;
		case IdleFaceKind.Weather:
			DrawIdleWeather(canvas, num3, island.MidY, num4, panels.Weather, now, alpha, centred: true);
			break;
		case IdleFaceKind.TimeWeather:
			DrawIdleTime(canvas, num + 2f, num4, SKTextAlign.Left, now, alpha);
			DrawIdleWeather(canvas, num2 - 2f, island.MidY, num4, panels.Weather, now, alpha, centred: false);
			break;
		case IdleFaceKind.Battery:
			DrawIdleBattery(canvas, num3, island.MidY, num4, panels, now, alpha);
			break;
		case IdleFaceKind.Computer:
			DrawIdleComputer(canvas, num + 2f, num2 - 2f, num4, panels.Stats, alpha);
			break;
		case IdleFaceKind.NextEvent:
			DrawIdleEvent(canvas, num, num2, island.MidY, num4, panels.Events, now, alpha);
			break;
		case IdleFaceKind.Pet:
			DrawPet(canvas, island, panels.Idle, alpha);
			break;
		}
	}

	private void DrawIdleFaceUpright(SKCanvas canvas, SKRect island, float alpha, PanelContent panels, DateTimeOffset now)
	{
		float midX = island.MidX;
		float cy = island.Top + island.Width / 2f;
		byte alpha2 = (byte)(255f * alpha);
		switch (panels.Idle.Face)
		{
		case IdleFaceKind.Time:
		case IdleFaceKind.TimeWeather:
			DrawUprightTime(canvas, island, ClockFormat.Parts(now).Digits, alpha);
			break;
		case IdleFaceKind.Date:
			Lucide.Draw(canvas, LucideIcon.Calendar, midX, cy, 16f, Paper.WithAlpha(alpha2));
			DrawUprightLines(canvas, island, now.Day.ToString(), ShortDay(now), alpha);
			break;
		case IdleFaceKind.Weather:
			if (panels.Weather.HasData)
			{
				Lucide.Draw(canvas, MinimalGlyph(panels.Weather.IconAt(now)), midX, cy, 16f, Paper.WithAlpha(alpha2));
				DrawUprightLines(canvas, island, Degrees(panels.Weather.Temperature), "", alpha);
			}
			break;
		case IdleFaceKind.Battery:
			if (panels.Controls.Power.HasBattery)
			{
				PowerSnapshot power = panels.Controls.Power;
				Lucide.Draw(canvas, power.IsCharging ? LucideIcon.BatteryCharging : LucideIcon.Battery, midX, cy, 16f, Paper.WithAlpha(alpha2));
				DrawUprightLines(canvas, island, power.Percent.ToString(), "%", alpha);
			}
			break;
		case IdleFaceKind.Computer:
			Lucide.Draw(canvas, LucideIcon.Cpu, midX, cy, 16f, Paper.WithAlpha(alpha2));
			DrawUprightLines(canvas, island, $"{panels.Stats.Cpu:0}", "%", alpha);
			break;
		case IdleFaceKind.NextEvent:
		{
			CalendarEvent calendarEvent = NextEvent(panels.Events, now);
			if ((object)calendarEvent != null)
			{
				Lucide.Draw(canvas, LucideIcon.Calendar, midX, cy, 16f, Accent.WithAlpha(alpha2));
				DrawUprightLines(canvas, island, Until(calendarEvent.Start, now), "", alpha);
			}
			break;
		}
		case IdleFaceKind.Pet:
			DrawPetUpright(canvas, island, panels.Idle, alpha);
			break;
		}
	}

	private void DrawUprightLines(SKCanvas canvas, SKRect island, string big, string small, float alpha)
	{
		float num = island.MidY + 10f;
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, big, island.MidX, num, SKTextAlign.Center, _monoFont, _text);
		if (small.Length != 0)
		{
			_text.Color = Secondary(153, alpha);
			Text(canvas, small, island.MidX, num + 15f, SKTextAlign.Center, _clockFont, _text);
		}
	}

	private void DrawIdleTime(SKCanvas canvas, float x, float baseline, SKTextAlign align, DateTimeOffset now, float alpha)
	{
		(string Digits, string Suffix) tuple = ClockFormat.Parts(now);
		string item = tuple.Digits;
		string item2 = tuple.Suffix;
		float num = Measure(_monoFont, item);
		float num2 = ((item2.Length > 0) ? (3f + Measure(_clockFont, item2)) : 0f);
		float num3 = align switch
		{
			SKTextAlign.Center => x - (num + num2) / 2f, 
			SKTextAlign.Right => x - num - num2, 
			_ => x, 
		};
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, item, num3, baseline, SKTextAlign.Left, _monoFont, _text);
		if (item2.Length != 0)
		{
			_text.Color = Secondary(153, alpha);
			Text(canvas, item2, num3 + num + 3f, baseline, SKTextAlign.Left, _clockFont, _text);
		}
	}

	private static string IdleDate(DateTimeOffset now)
	{
		CultureInfo currentCulture = UiCulture;
		string text = currentCulture.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM");
		return (ShortDay(now) + " " + now.ToString(text, currentCulture)).ToUpper(currentCulture);
	}

	private static string Degrees(double temperature)
	{
		return $"{Whole(temperature)}°";
	}

	// Network speed with its unit in the island's language («8 КБ/с»), as NetworkRate.Format counts it.
	private static string Rate(double bytesPerSecond, bool inBits)
	{
		CultureInfo culture = UiCulture;
		if (!inBits)
		{
			if (bytesPerSecond >= 1048576.0)
			{
				return Loc.T("{0} MB/s", (bytesPerSecond / 1048576.0).ToString("0.0", culture));
			}
			if (bytesPerSecond >= 1024.0)
			{
				return Loc.T("{0} KB/s", (bytesPerSecond / 1024.0).ToString("0", culture));
			}
			return Loc.T("{0} B/s", bytesPerSecond.ToString("0", culture));
		}
		double bits = bytesPerSecond * 8.0;
		if (bits >= 1000000.0)
		{
			return Loc.T("{0} Mbps", (bits / 1000000.0).ToString("0.0", culture));
		}
		if (bits >= 1000.0)
		{
			return Loc.T("{0} Kbps", (bits / 1000.0).ToString("0", culture));
		}
		return Loc.T("{0} bps", bits.ToString("0", culture));
	}

	// Rounded to a whole number first, so -0.3° reads "0°", never "−0°".
	private static int Whole(double value)
	{
		return double.IsFinite(value) ? ((int)Math.Round(value, MidpointRounding.AwayFromZero)) : 0;
	}

	private void DrawIdleWeather(SKCanvas canvas, float x, float cy, float baseline, WeatherSnapshot weather, DateTimeOffset now, float alpha, bool centred)
	{
		if (!weather.HasData)
		{
			Lucide.Draw(canvas, LucideIcon.Cloud, centred ? x : (x - 8f), cy, 15f, Secondary(128, alpha));
			return;
		}
		string text = Degrees(weather.Temperature);
		float num = Measure(_monoFont, text);
		float num2 = (centred ? (x - (20f + num) / 2f) : (x - 15f - 5f - num));
		Lucide.Draw(canvas, MinimalGlyph(weather.IconAt(now)), num2 + 7.5f, cy, 15f, Paper.WithAlpha((byte)(230f * alpha)));
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, text, num2 + 15f + 5f, baseline, SKTextAlign.Left, _monoFont, _text);
	}

	private void DrawIdleBattery(SKCanvas canvas, float mid, float cy, float baseline, PanelContent panels, DateTimeOffset now, float alpha)
	{
		PowerSnapshot power = panels.Controls.Power;
		if (!power.HasBattery)
		{
			DrawIdleTime(canvas, mid, baseline, SKTextAlign.Center, now, alpha);
			return;
		}
		string text = $"{power.Percent}%";
		float num = Measure(_monoFont, text);
		float num2 = mid - (27f + num) / 2f;
		SKColor sKColor = (power.IsCharging ? ChargeGreen : ((power.Percent <= 20) ? DangerRed : Paper));
		DrawBatteryGlyph(canvas, num2 + 10f, cy, (float)power.Percent / 100f, sKColor, power.IsCharging, alpha);
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, text, num2 + 22f + 5f, baseline, SKTextAlign.Left, _monoFont, _text);
	}

	private void DrawIdleComputer(SKCanvas canvas, float left, float right, float baseline, StatsSnapshot stats, float alpha)
	{
		_text.Color = Secondary(153, alpha);
		Text(canvas, "CPU", left, baseline, SKTextAlign.Left, _clockFont, _text);
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, $"{stats.Cpu:0}%", left + Measure(_clockFont, "CPU") + 5f, baseline, SKTextAlign.Left, _monoFont, _text);
		float? cpuTemp = stats.CpuTemp;
		string text2;
		string text3;
		if (cpuTemp.HasValue)
		{
			float valueOrDefault = cpuTemp.GetValueOrDefault();
			string text = Temperatures.Format(valueOrDefault, TemperatureInFahrenheit);
			text2 = text;
			text3 = "";
		}
		else
		{
			string text = $"{stats.Memory:0}%";
			text2 = text;
			text3 = "RAM";
		}
		Text(canvas, text2, right, baseline, SKTextAlign.Right, _monoFont, _text);
		if (text3.Length != 0)
		{
			_text.Color = Secondary(153, alpha);
			Text(canvas, text3, right - Measure(_monoFont, text2) - 5f, baseline, SKTextAlign.Right, _clockFont, _text);
		}
	}

	private void DrawIdleEvent(SKCanvas canvas, float left, float right, float cy, float baseline, IReadOnlyList<CalendarEvent> events, DateTimeOffset now, float alpha)
	{
		CalendarEvent calendarEvent = NextEvent(events, now);
		if ((object)calendarEvent == null)
		{
			_text.Color = Secondary(128, alpha);
			Text(canvas, Ellipsize(Loc.T("Nothing else today"), _clockFont, right - left), (left + right) / 2f, baseline, SKTextAlign.Center, _clockFont, _text);
			return;
		}
		string text = ((calendarEvent.Start <= now) ? Loc.T("now") : Until(calendarEvent.Start, now));
		float num = Measure(_monoFont, text);
		_fill.Color = Accent.WithAlpha((byte)(255f * alpha));
		canvas.DrawCircle(left + 3f, cy, 3f, _fill);
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, Ellipsize(calendarEvent.Title, _clockFont, right - left - num - 18f), left + 11f, baseline, SKTextAlign.Left, _clockFont, _text);
		_text.Color = Accent.WithAlpha((byte)(255f * alpha));
		Text(canvas, text, right, baseline, SKTextAlign.Right, _monoFont, _text);
	}

	private static CalendarEvent? NextEvent(IReadOnlyList<CalendarEvent> events, DateTimeOffset now)
	{
		return (from e in events
			where !e.AllDay && e.End > now && e.Start.Date == now.Date
			orderby e.Start
			select e).FirstOrDefault();
	}

	private static string Until(DateTimeOffset start, DateTimeOffset now)
	{
		TimeSpan timeSpan = start - now;
		if (timeSpan <= TimeSpan.Zero)
		{
			return Loc.T("now");
		}
		if (timeSpan.TotalMinutes < 60.0)
		{
			return Loc.T("{0}m", (int)Math.Ceiling(timeSpan.TotalMinutes));
		}
		return Loc.T("{0}h", (int)Math.Round(timeSpan.TotalHours));
	}

	private SKColor IconTint(SKImage? icon, SKColor fallback)
	{
		if (icon == null)
		{
			return fallback;
		}
		if (_iconTints.TryGetValue(icon, out StrongBox<SKColor> value))
		{
			return value.Value;
		}
		SKColor sKColor = fallback;
		try
		{
			using SKBitmap sKBitmap = new SKBitmap(12, 12, SKColorType.Rgba8888, SKAlphaType.Unpremul);
			using (SKCanvas sKCanvas = new SKCanvas(sKBitmap))
			{
				sKCanvas.Clear(SKColors.Transparent);
				sKCanvas.DrawImage(icon, new SKRect(0f, 0f, 12f, 12f), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
			}
			List<Rgb> list = new List<Rgb>();
			for (int i = 0; i < 12; i++)
			{
				for (int j = 0; j < 12; j++)
				{
					SKColor pixel = sKBitmap.GetPixel(j, i);
					if (pixel.Alpha > 160)
					{
						list.Add(new Rgb(pixel.Red, pixel.Green, pixel.Blue));
					}
				}
			}
			AlbumTint? albumTint = AlbumTint.From(list);
			if (albumTint.HasValue)
			{
				AlbumTint valueOrDefault = albumTint.GetValueOrDefault();
				sKColor = new SKColor(valueOrDefault.Strong.R, valueOrDefault.Strong.G, valueOrDefault.Strong.B);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Icon colour: " + ex.Message);
		}
		_iconTints.AddOrUpdate(icon, new StrongBox<SKColor>(sKColor));
		return sKColor;
	}

	private void DrawLauncher(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		SKRect sKRect = new SKRect(island.Left + 16f, island.Top + 28f, island.Right - 16f, island.Bottom - 12f);
		LauncherState launcher = panels.Launcher;
		SKPoint? layoutPointer = LayoutPointer;
		float num = (sKRect.Width - 16f) / 3f;
		DrawCaptureButton(canvas, SKRect.Create(sKRect.Left, sKRect.Top, num, 36f), LucideIcon.Camera, Loc.T("Screenshot"), IslandHit.Screenshot, enabled: true, live: false, alpha, layoutPointer);
		DrawCaptureButton(canvas, SKRect.Create(sKRect.Left + num + 8f, sKRect.Top, num, 36f), LucideIcon.Scissors, Loc.T("Snip"), IslandHit.Snip, enabled: true, live: false, alpha, layoutPointer);
		DrawCaptureButton(canvas, SKRect.Create(sKRect.Left + (num + 8f) * 2f, sKRect.Top, num, 36f), null, launcher.Recording ? Loc.T("Stop") : Loc.T("Record"), IslandHit.ScreenRecord, launcher.RecordingSupported, launcher.Recording, alpha, layoutPointer);
		float num2 = sKRect.Top + 36f + 12f;
		float num3 = (sKRect.Width - 30f) / 6f;
		int filled = 0;
		int firstEmpty = -1;
		for (int i = 0; i < 6; i++)
		{
			bool empty = i >= launcher.Slots.Count || launcher.Slots[i].IsEmpty;
			if (!empty)
			{
				filled++;
			}
			else if (firstEmpty < 0)
			{
				firstEmpty = i;
			}
		}
		if (filled == 0)
		{
			// No pinned apps: one quiet "+ Add app", not six dashed placeholders or a sentence about it.
			FitTo(island, num2 + 24f);
			string add = Loc.T("Add app");
			DrawQuietButton(canvas, sKRect.Left - 4f, num2 + 12f, add, LucideIcon.Plus, on: false, IslandHit.LaunchSlot, alpha, layoutPointer, Math.Max(0, firstEmpty));
			return;
		}
		// Pinned apps in order, then one "+" where the next one would go.
		FitTo(island, num2 + 66f);
		int column = 0;
		for (int j = 0; j < 6; j++)
		{
			LaunchSlot slot = ((j < launcher.Slots.Count) ? launcher.Slots[j] : LaunchSlot.Empty);
			if (slot.IsEmpty && j != firstEmpty)
			{
				continue;
			}
			DrawDockSlot(canvas, SKRect.Create(sKRect.Left + (float)column * (num3 + 6f), num2, num3, sKRect.Bottom - num2), slot, j, alpha, layoutPointer);
			column++;
		}
	}

	private void DrawCaptureButton(SKCanvas canvas, SKRect rect, LucideIcon? icon, string label, IslandHit hit, bool enabled, bool live, float alpha, SKPoint? pointer)
	{
		float num = (enabled ? 1f : 0.35f);
		float num2 = (enabled ? HoverK(hit, Over(pointer, rect)) : 0f);
		float num3 = (enabled ? PressK(hit, Pressed(hit, pointer, rect)) : 0f);
		canvas.Save();
		float num4 = 1f - 0.05f * num3;
		canvas.Scale(num4, num4, rect.MidX, rect.MidY);
		using SKRoundRect rect2 = new SKRoundRect(rect, Round(13f));
		_fill.Color = (live ? MutedRed.WithAlpha((byte)(64f * alpha)) : SKColors.White.WithAlpha((byte)((18f + 12f * num2) * alpha * num)));
		canvas.DrawRoundRect(rect2, _fill);
		float num5 = Measure(_clockFont, label);
		float num6 = rect.MidX - num5 / 2f - 9f;
		if (icon.HasValue)
		{
			LucideIcon valueOrDefault = icon.GetValueOrDefault();
			Lucide.Draw(canvas, valueOrDefault, num6, rect.MidY, 15f, Paper.WithAlpha((byte)(230f * alpha * num)));
		}
		else
		{
			if (live && !ReduceMotion)
			{
				float num7 = (float)(_frameSeconds % 1.2 / 1.2);
				_fill.Color = MutedRed.WithAlpha((byte)(128f * (1f - num7) * alpha));
				canvas.DrawCircle(num6, rect.MidY, 5f + 6f * num7, _fill);
				KeepLive();
			}
			_fill.Color = (live ? Paper : MutedRed).WithAlpha((byte)(255f * alpha * num));
			if (live)
			{
				canvas.DrawRoundRect(SKRect.Create(num6 - 4f, rect.MidY - 4f, 8f, 8f), 1.5f, _fill);
			}
			else
			{
				canvas.DrawCircle(num6, rect.MidY, 5f, _fill);
			}
		}
		_text.Color = Paper.WithAlpha((byte)(240f * alpha * num));
		Text(canvas, label, num6 + 11f, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
		canvas.Restore();
		if (enabled)
		{
			AddHit(hit, rect);
		}
	}

	private void DrawDockSlot(SKCanvas canvas, SKRect rect, LaunchSlot slot, int index, float alpha, SKPoint? pointer)
	{
		float num = HoverK(IslandHit.LaunchSlot, Over(pointer, rect), index);
		float num2 = PressK(IslandHit.LaunchSlot, Pressed(IslandHit.LaunchSlot, pointer, rect, index), index);
		SKRect rect2 = SKRect.Create(rect.MidX - 21f, rect.Top + 4f - 3f * num, 42f, 42f);
		canvas.Save();
		float num3 = 1f + 0.06f * num - 0.1f * num2;
		canvas.Scale(num3, num3, rect2.MidX, rect2.MidY);
		if (slot.IsEmpty)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)((14f + 16f * num) * alpha));
			canvas.DrawRoundRect(rect2, Round(12f), _fill);
			Lucide.Draw(canvas, LucideIcon.Plus, rect2.MidX, rect2.MidY, 16f, Paper.WithAlpha((byte)((140f + 80f * num) * alpha)));
		}
		else
		{
			// Flat tile behind the icon; hover lifts it a little, no coloured glow.
			_fill.Color = SKColors.White.WithAlpha((byte)((18f + 14f * num) * alpha));
			canvas.DrawRoundRect(rect2, Round(12f), _fill);
			SKRect dest = SKRect.Inflate(rect2, -8f, -8f);
			SKImage icon = slot.Icon;
			if (icon != null)
			{
				using SKPaint paint2 = new SKPaint
				{
					IsAntialias = true,
					Color = SKColors.White.WithAlpha((byte)(255f * alpha))
				};
				canvas.DrawImage(icon, dest, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), paint2);
			}
			else
			{
				Lucide.Draw(canvas, LucideIcon.AppWindow, rect2.MidX, rect2.MidY, 20f, Paper.WithAlpha((byte)(224f * alpha)));
			}
		}
		canvas.Restore();
		string text = (slot.IsEmpty ? Loc.T("Add") : slot.Label);
		float num4 = rect.Width - 4f;
		if (!slot.IsEmpty || Measure(_clockFont, text) <= num4)
		{
			_text.Color = (slot.IsEmpty ? Secondary(128, alpha) : Paper.WithAlpha((byte)((176f + 79f * num) * alpha)));
			Text(canvas, Ellipsize(text, _clockFont, num4), rect.MidX, rect.Top + 42f + 20f, SKTextAlign.Center, _clockFont, _text);
		}
		AddHit(IslandHit.LaunchSlot, rect, index);
	}

	private void DrawClockTile(SKCanvas canvas, SKRect tile, float alpha, WidgetExtras extras, DateTimeOffset now)
	{
		byte alpha2 = (byte)(255f * alpha);
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		var (text, text2) = ClockFormat.Parts(now);
		_text.Color = Paper.WithAlpha(alpha2);
		Text(canvas, text, num, tile.Top + 31f, SKTextAlign.Left, _bigFont, _text);
		if (text2.Length > 0)
		{
			_text.Color = Secondary(153, alpha);
			Text(canvas, text2, num + Measure(_bigFont, text) + 4f, tile.Top + 31f, SKTextAlign.Left, _clockFont, _text);
		}
		_text.Color = Accent.WithAlpha(alpha2);
		Text(canvas, ShortDay(now), num2, tile.Top + 19f, SKTextAlign.Right, _clockFont, _text);
		ClockCity clockCity = extras.City ?? WorldClock.DefaultCity(now.Offset);
		DateTimeOffset at = WorldClock.TimeIn(clockCity, now);
		float num3 = tile.Bottom - 14f;
		string text3 = ClockFormat.Time(at);
		string text4 = Ahead(at.Offset - now.Offset, at.Date.CompareTo(now.Date));
		float num4 = Measure(_clockFont, text3);
		float num5 = Measure(_clockFont, text4) + 8f;
		bool num6 = num2 - (num + 16f) - num4 - num5 >= 56f;
		float num7 = (num6 ? (num2 - num5) : num2);
		Lucide.Draw(canvas, LucideIcon.Globe, num + 5f, num3 - 4f, 11f, Secondary(176, alpha));
		_text.Color = Secondary(176, alpha);
		Text(canvas, Ellipsize(Loc.T(clockCity.City), _clockFont, num7 - num4 - 6f - (num + 16f)), num + 16f, num3, SKTextAlign.Left, _clockFont, _text);
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		Text(canvas, text3, num7, num3, SKTextAlign.Right, _clockFont, _text);
		if (num6)
		{
			_text.Color = Secondary(128, alpha);
			Text(canvas, text4, num2, num3, SKTextAlign.Right, _clockFont, _text);
		}
	}

	private static string Ahead(TimeSpan offset, int dayCompare)
	{
		if (dayCompare > 0)
		{
			return Loc.T("tomorrow");
		}
		if (dayCompare < 0)
		{
			return Loc.T("yesterday");
		}
		if (offset == TimeSpan.Zero)
		{
			return Loc.T("same time");
		}
		string value = ((offset < TimeSpan.Zero) ? "-" : "+");
		TimeSpan timeSpan = offset.Duration();
		if (timeSpan.Minutes == 0)
		{
			return $"{value}{(int)timeSpan.TotalHours}h";
		}
		return $"{value}{(int)timeSpan.TotalHours}h {timeSpan.Minutes}m";
	}

	private void DrawTodoTile(SKCanvas canvas, SKRect tile, float alpha, WidgetExtras extras, SKPoint? pointer)
	{
		byte alpha2 = (byte)(255f * alpha);
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		IReadOnlyList<TodoItem> readOnlyList = TodoList.ForDisplay(extras.Todos ?? Array.Empty<TodoItem>());
		int num3 = readOnlyList.Count((TodoItem i) => !i.Done);
		_text.Color = Paper.WithAlpha(alpha2);
		Text(canvas, Loc.T("To do"), num, tile.Top + 19f, SKTextAlign.Left, _clockFont, _text);
		if (num3 > 0)
		{
			_text.Color = Accent.WithAlpha(alpha2);
			Text(canvas, num3.ToString(), num + Measure(_clockFont, Loc.T("To do")) + 6f, tile.Top + 19f, SKTextAlign.Left, _clockFont, _text);
		}
		SKRect sKRect = SKRect.Create(num2 - 20f, tile.Top + 6f, 20f, 20f);
		float num4 = HoverK(IslandHit.TodoAdd, Over(pointer, sKRect));
		_fill.Color = SKColors.White.WithAlpha((byte)((20f + 24f * num4) * alpha));
		canvas.DrawCircle(sKRect.MidX, sKRect.MidY, 10f, _fill);
		Lucide.Draw(canvas, LucideIcon.Plus, sKRect.MidX, sKRect.MidY, 12f, Paper.WithAlpha((byte)(208f * alpha)));
		AddHit(IslandHit.TodoAdd, SKRect.Inflate(sKRect, 4f, 4f));
		if (readOnlyList.Count > 0)
		{
			DrawTodoExpand(canvas, sKRect, readOnlyList.Count - 2, alpha, pointer);
		}
		if (readOnlyList.Count == 0)
		{
			_text.Color = Secondary(128, alpha);
			Text(canvas, Ellipsize(Loc.T("Nothing to do. + adds one."), _clockFont, num2 - num), num, tile.Top + 48f, SKTextAlign.Left, _clockFont, _text);
			return;
		}
		for (int j = 0; j < Math.Min(2, readOnlyList.Count); j++)
		{
			TodoItem todoItem = readOnlyList[j];
			float num5 = tile.Top + 38f + (float)j * 18f;
			SKRect rect = new SKRect(num - 4f, num5 - 9f, num2 + 4f, num5 + 9f);
			float num6 = HoverK(IslandHit.TodoToggle, Over(pointer, rect), j);
			_stroke.StrokeWidth = 1.4f;
			_stroke.Color = (todoItem.Done ? Accent : Paper).WithAlpha((byte)((todoItem.Done ? 255f : (144f + 80f * num6)) * alpha));
			canvas.DrawCircle(num + 6f, num5, 5.5f, _stroke);
			if (todoItem.Done)
			{
				_fill.Color = Accent.WithAlpha(alpha2);
				canvas.DrawCircle(num + 6f, num5, 5.5f, _fill);
				Lucide.Draw(canvas, LucideIcon.Check, num + 6f, num5, 8f, Theme.OnAccent.WithAlpha(alpha2));
			}
			_text.Color = (todoItem.Done ? Secondary(112, alpha) : Paper.WithAlpha((byte)(230f * alpha)));
			string text = Ellipsize(todoItem.Text, _clockFont, num2 - num - 18f);
			Text(canvas, text, num + 17f, num5 + 4f, SKTextAlign.Left, _clockFont, _text);
			if (todoItem.Done)
			{
				_fill.Color = Secondary(112, alpha);
				canvas.DrawRect(SKRect.Create(num + 17f, num5, Measure(_clockFont, text), 1f), _fill);
			}
			AddHit(IslandHit.TodoToggle, rect, j);
		}
	}

	private void DrawTodoExpand(SKCanvas canvas, SKRect add, int hidden, float alpha, SKPoint? pointer)
	{
		string text = ((hidden > 0) ? $"+{hidden}" : Loc.T("All"));
		SKRect rect = SKRect.Create(add.Left - 8f - (Measure(_clockFont, text) + 24f), add.Top, Measure(_clockFont, text) + 24f, add.Height);
		float num = HoverK(IslandHit.TodoAdd, Over(pointer, rect), 1);
		_fill.Color = SKColors.White.WithAlpha((byte)((20f + 24f * num) * alpha));
		canvas.DrawRoundRect(rect, rect.Height / 2f, _fill);
		_text.Color = ((hidden > 0) ? Accent : Paper).WithAlpha((byte)(224f * alpha));
		Text(canvas, text, rect.Left + 9f, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
		Lucide.Draw(canvas, LucideIcon.ChevronDown, rect.Right - 9f, rect.MidY, 10f, Paper.WithAlpha((byte)(192f * alpha)));
		AddHit(IslandHit.TodoAdd, SKRect.Inflate(rect, 2f, 4f));
	}

	private void DrawPhotosTile(SKCanvas canvas, SKRect tile, float alpha, WidgetExtras extras)
	{
		SKImage photo = extras.Photo;
		if (photo == null)
		{
			Lucide.Draw(canvas, LucideIcon.Image, tile.MidX, tile.MidY - 8f, 18f, Secondary(153, alpha));
			_text.Color = Secondary(153, alpha);
			string text = ((extras.PhotoStatus.Length > 0) ? extras.PhotoStatus : Loc.T("Looking for pictures"));
			Text(canvas, Ellipsize(text, _clockFont, tile.Width - 20f), tile.MidX, tile.MidY + 16f, SKTextAlign.Center, _clockFont, _text);
			return;
		}
		SKImage sKImage = PhotoForTile(photo, tile, canvas.TotalMatrix.ScaleX);
		if (sKImage != null)
		{
			canvas.DrawImage(sKImage, tile, TileSampling, ImagePaint(SKColors.White.WithAlpha((byte)(255f * alpha))));
		}
		AddHit(IslandHit.PhotoOpen, tile, 64);
	}

	private SKImage? PhotoForTile(SKImage photo, SKRect tile, float pixelsPerDip)
	{
		int num = (_offscreen ? 1 : 0);
		int num2 = Math.Max(32, (int)MathF.Ceiling(tile.Width * pixelsPerDip / 32f) * 32);
		int num3 = Math.Max(32, (int)MathF.Ceiling(tile.Height * pixelsPerDip / 32f) * 32);
		(SKImage, int, int) tuple = _photoFittedFor[num];
		SKImage sKImage = _photoFitted[num];
		if (sKImage != null && tuple.Item1 == photo && tuple.Item2 == num2 && tuple.Item3 == num3)
		{
			return sKImage;
		}
		using SKSurface sKSurface = SKSurface.Create(new SKImageInfo(num2, num3, SKColorType.Bgra8888, SKAlphaType.Premul));
		if (sKSurface == null)
		{
			return _photoFitted[num];
		}
		SKRect sKRect = SKRect.Create(0f, 0f, num2, num3);
		SKCanvas canvas = sKSurface.Canvas;
		canvas.Clear(SKColors.Transparent);
		canvas.ClipRoundRect(sKRect, Round(16f * (float)num2 / tile.Width), SKClipOperation.Intersect, antialias: true);
		canvas.DrawImage(photo, CoverFit(photo, sKRect), new SKSamplingOptions(SKCubicResampler.Mitchell));
		_photoFitted[num]?.Dispose();
		_photoFitted[num] = sKSurface.Snapshot();
		_photoFittedFor[num] = (Source: photo, Width: num2, Height: num3);
		return _photoFitted[num];
	}

	private void DrawBatteryTile(SKCanvas canvas, SKRect tile, float alpha, PanelContent panels)
	{
		List<(LucideIcon, string, int, bool)> list = new List<(LucideIcon, string, int, bool)>();
		PowerSnapshot power = panels.Controls.Power;
		if (power.HasBattery)
		{
			list.Add((power.IsCharging ? LucideIcon.BatteryCharging : LucideIcon.Battery, Loc.T("This PC"), power.Percent, power.IsCharging));
		}
		foreach (BluetoothDeviceInfo item5 in panels.Extras.Devices ?? Array.Empty<BluetoothDeviceInfo>())
		{
			int? batteryPercent = item5.BatteryPercent;
			if (batteryPercent.HasValue)
			{
				int valueOrDefault = batteryPercent.GetValueOrDefault();
				list.Add((item5.IsAudio ? LucideIcon.Headphones : LucideIcon.Bluetooth, item5.Name, valueOrDefault, false));
			}
		}
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		if (list.Count == 0)
		{
			Lucide.Draw(canvas, LucideIcon.Battery, tile.MidX, tile.MidY - 8f, 18f, Secondary(153, alpha));
			_text.Color = Secondary(153, alpha);
			Text(canvas, Ellipsize(Loc.T("No batteries to show"), _clockFont, tile.Width - 20f), tile.MidX, tile.MidY + 16f, SKTextAlign.Center, _clockFont, _text);
			return;
		}
		int num3 = Math.Min(3, list.Count);
		float num4 = ((list.Count == 1) ? 0f : MathF.Min(20f, (tile.Height - 22f) / (float)(num3 - 1)));
		float num5 = tile.MidY - num4 * (float)(num3 - 1) / 2f;
		for (int i = 0; i < num3; i++)
		{
			(LucideIcon, string, int, bool) tuple = list[i];
			LucideIcon item = tuple.Item1;
			string item2 = tuple.Item2;
			int item3 = tuple.Item3;
			bool item4 = tuple.Item4;
			float num6 = num5 + (float)i * num4;
			SKColor sKColor = BatteryColor(item3, item4);
			Lucide.Draw(canvas, item, num + 6f, num6, 12f, Paper.WithAlpha((byte)(192f * alpha)));
			string text = $"{item3}%";
			float num7 = Measure(_clockFont, text);
			float num8 = MathF.Min(46f, (num2 - num) * 0.25f);
			SKRect rect = new SKRect(num2 - num7 - 8f - num8, num6 - 2f, num2 - num7 - 8f, num6 + 2f);
			_fill.Color = SKColors.White.WithAlpha((byte)(26f * alpha));
			canvas.DrawRoundRect(rect, 2f, _fill);
			_fill.Color = sKColor.WithAlpha((byte)(255f * alpha));
			canvas.DrawRoundRect(new SKRect(rect.Left, rect.Top, rect.Left + rect.Width * (float)Math.Clamp(item3, 0, 100) / 100f, rect.Bottom), 2f, _fill);
			_text.Color = Paper.WithAlpha((byte)(230f * alpha));
			Text(canvas, Ellipsize(item2, _clockFont, rect.Left - 8f - (num + 18f)), num + 18f, num6 + 4f, SKTextAlign.Left, _clockFont, _text);
			_text.Color = sKColor.WithAlpha((byte)(255f * alpha));
			Text(canvas, text, num2, num6 + 4f, SKTextAlign.Right, _clockFont, _text);
		}
	}

	public SKSize TileSize()
	{
		float width = (_m.ExpandedWidth - 32f - 8f) / 2f;
		float height = (_m.WidgetsHeight - 12f - 28f - 8f) / 2f;
		return new SKSize(width, height);
	}

	public unsafe TilePicture? RenderTile(WidgetTiles tile, PanelContent panels, DateTimeOffset now, float scale, float zoom = 1f)
	{
		SKSize sKSize = TileSize();
		float num = sKSize.Width * zoom;
		float num2 = sKSize.Height * zoom;
		SKImageInfo sKImageInfo = new SKImageInfo(Math.Max(1, (int)MathF.Ceiling(num * scale)), Math.Max(1, (int)MathF.Ceiling(num2 * scale)), SKColorType.Bgra8888, SKAlphaType.Premul);
		bool flag = (Theme.Glass ? ((object)TileBackdrop != null) : (Theme.Pill.Alpha == byte.MaxValue));
		SKSurface sKSurface = TileSurface(sKImageInfo, flag ? TextPixels.Geometry : SKPixelGeometry.Unknown);
		if (sKSurface == null)
		{
			return null;
		}
		SKCanvas canvas = sKSurface.Canvas;
		canvas.Clear(SKColors.Transparent);
		int count = canvas.Save();
		canvas.Scale(scale * zoom);
		int count2 = _hits.Count;
		SKPoint? pointer = Pointer;
		double frameSeconds = _frameSeconds;
		Pointer = null;
		_offscreen = true;
		_frameSeconds = Math.Max(_frameSeconds, panels.TimerNow);
		List<TileHit> list = new List<TileHit>();
		try
		{
			SKRect rect = SKRect.Create(0f, 0f, sKSize.Width, sKSize.Height);
			DrawTileSurface(canvas, rect);
			DrawTile(canvas, tile, rect, 1f, panels, now, null);
			DrawTileEdge(canvas, rect);
			for (int i = count2; i < _hits.Count; i++)
			{
				var (hit, sKRect) = _hits[i];
				list.Add(new TileHit(hit, new SKRect(sKRect.Left * zoom, sKRect.Top * zoom, sKRect.Right * zoom, sKRect.Bottom * zoom)));
			}
		}
		finally
		{
			canvas.RestoreToCount(count);
			_offscreen = false;
			Pointer = pointer;
			_frameSeconds = frameSeconds;
			if (_hits.Count > count2)
			{
				_hits.RemoveRange(count2, _hits.Count - count2);
			}
		}
		byte[] array = ArrayPool<byte>.Shared.Rent(sKImageInfo.BytesSize);
		fixed (byte* dstPixels = array)
		{
			if (!sKSurface.ReadPixels(sKImageInfo, (nint)dstPixels, sKImageInfo.RowBytes, 0, 0))
			{
				ArrayPool<byte>.Shared.Return(array);
				return null;
			}
		}
		return new TilePicture(array, sKImageInfo.Width, sKImageInfo.Height, num, num2, list);
	}

	private SKSurface? TileSurface(SKImageInfo info, SKPixelGeometry stripes)
	{
		if (_tileSurfaces.TryGetValue((info.Width, info.Height, stripes), out SKSurface value))
		{
			return value;
		}
		if (_tileSurfaces.Count >= 4)
		{
			DisposeTileSurfaces();
		}
		SKSurface sKSurface = SKSurface.Create(info, new SKSurfaceProperties(stripes));
		if (sKSurface != null)
		{
			_tileSurfaces[(info.Width, info.Height, stripes)] = sKSurface;
		}
		return sKSurface;
	}

	private void DisposeTileSurfaces()
	{
		foreach (SKSurface value in _tileSurfaces.Values)
		{
			value.Dispose();
		}
		_tileSurfaces.Clear();
	}

	private void DisposePhotos()
	{
		for (int i = 0; i < _photoFitted.Length; i++)
		{
			_photoFitted[i]?.Dispose();
			_photoFitted[i] = null;
		}
	}

	private void DrawTileSurface(SKCanvas canvas, SKRect rect)
	{
		using SKRoundRect rect2 = new SKRoundRect(rect, Round(16f));
		if (Theme.Glass && DrawTileGlass(canvas, rect))
		{
			return;
		}
		SKColor pill = Theme.Pill;
		_fill.Color = (Theme.Glass ? pill.WithAlpha(Math.Max(pill.Alpha, (byte)192)) : ((Theme.Name == "black") ? new SKColor(22, 22, 24) : pill));
		canvas.DrawRoundRect(rect2, _fill);
		if (Theme.Glass)
		{
			using SKPath sKPath = new SKPath();
			sKPath.AddRoundRect(rect2);
			DrawGlassSheen(canvas, sKPath, rect, fromTop: true);
		}
		_fill.Color = TileColor;
		canvas.DrawRoundRect(rect2, _fill);
	}

	private bool DrawTileGlass(SKCanvas canvas, SKRect rect)
	{
		GlassBackdrop tileBackdrop = TileBackdrop;
		if ((object)tileBackdrop == null)
		{
			return false;
		}
		SKMatrix totalMatrix = canvas.TotalMatrix;
		SKRect card = totalMatrix.MapRect(rect);
		float scaleX = totalMatrix.ScaleX;
		canvas.Save();
		canvas.ResetMatrix();
		bool result = LiquidGlass.FillOnCpu(canvas, card, Round(16f) * scaleX, scaleX, tileBackdrop, Theme.Pill, TileOnScreen);
		canvas.Restore();
		return result;
	}

	private void DrawTileEdge(SKCanvas canvas, SKRect rect)
	{
		if (!Theme.Glass || (object)TileBackdrop == null || Theme.Edge.HasValue)
		{
			_stroke.StrokeWidth = 1f;
			_stroke.Color = Theme.Edge?.WithAlpha((byte)(Theme.Glass ? 102 : 76)) ?? SKColors.White.WithAlpha((byte)(Theme.Glass ? 46 : 31));
			canvas.DrawRoundRect(SKRect.Inflate(rect, -0.5f, -0.5f), Round(15.5f), _stroke);
		}
	}

	private void DrawTile(SKCanvas canvas, WidgetTiles tile, SKRect rect, float alpha, PanelContent panels, DateTimeOffset now, SKPoint? pointer)
	{
		switch (tile)
		{
		case WidgetTiles.Date:
			DrawCalendarTile(canvas, rect, alpha, panels, now);
			break;
		case WidgetTiles.Timer:
			DrawTimerTile(canvas, rect, alpha, panels, pointer);
			break;
		case WidgetTiles.Weather:
			DrawWeatherTile(canvas, rect, alpha, panels.Weather);
			break;
		case WidgetTiles.Stats:
			DrawStatsTile(canvas, rect, alpha, panels);
			break;
		case WidgetTiles.Clock:
		{
			IReadOnlyList<ClockCity> cities = panels.Extras.Cities;
			if (cities != null && cities.Count > 1)
			{
				DrawCitiesClockTile(canvas, rect, alpha, cities, now);
			}
			else
			{
				DrawClockTile(canvas, rect, alpha, panels.Extras, now);
			}
			break;
		}
		case WidgetTiles.Todo:
			DrawTodoTile(canvas, rect, alpha, panels.Extras, pointer);
			break;
		case WidgetTiles.Photos:
			DrawPhotosTile(canvas, rect, alpha, panels.Extras);
			break;
		case WidgetTiles.Battery:
			DrawBatteryTile(canvas, rect, alpha, panels);
			break;
		case WidgetTiles.DayClock:
			DrawDayClockTile(canvas, rect, alpha, now);
			break;
		case WidgetTiles.Note:
			DrawNoteTile(canvas, rect, alpha, panels.Extras);
			break;
		case WidgetTiles.Countdown:
			DrawCountdownTile(canvas, rect, alpha, panels.Extras, now);
			break;
		case WidgetTiles.Calculator:
			DrawCalculatorTile(canvas, rect, alpha, panels.Extras);
			break;
		case WidgetTiles.Currency:
			DrawCurrencyTile(canvas, rect, alpha, panels.Extras);
			break;
		case WidgetTiles.Website:
			DrawWebsiteTile(canvas, rect, alpha, panels.Extras);
			break;
		case WidgetTiles.Ping:
			DrawPingTile(canvas, rect, alpha, panels.Extras);
			break;
		case WidgetTiles.PlayTime:
			DrawPlayTimeTile(canvas, rect, alpha, panels.Extras);
			break;
		case WidgetTiles.ScreenTime:
			DrawScreenTimeTile(canvas, rect, alpha, panels.Extras);
			break;
		case WidgetTiles.Air:
			DrawAirTile(canvas, rect, alpha, panels.Weather);
			break;
		case WidgetTiles.Sun:
			DrawSunTile(canvas, rect, alpha, panels.Weather, now);
			break;
		case WidgetTiles.Progress:
			DrawProgressTile(canvas, rect, alpha, now);
			break;
		default:
			_text.Color = Secondary(153, alpha);
			Text(canvas, Ellipsize(Loc.T("Pick widgets in Settings > Widgets"), _clockFont, rect.Width - 24f), rect.MidX, rect.MidY + 4f, SKTextAlign.Center, _clockFont, _text);
			break;
		}
	}

	public void SkipDirection(int direction)
	{
		_skipDirection = direction;
		_skipAt = _frameSeconds;
	}

	public void Kick(IslandHit hit)
	{
		_kicks[hit] = _frameSeconds;
	}

	private void SyncMusic(IslandModel model, MediaSnapshot media, SKImage? artwork)
	{
		float frameDt = _frameDt;
		bool flag = model.ExpandedContentAlpha > 0.001f;
		if (!_hasTrack || !string.Equals(media.AppId, _trackApp, StringComparison.Ordinal) || !string.Equals(media.Title, _trackTitle, StringComparison.Ordinal) || !string.Equals(media.Artist, _trackArtist, StringComparison.Ordinal))
		{
			if (_hasTrack && flag && !ReduceMotion)
			{
				_swapAt = _frameSeconds;
				_swapDirection = ((!(_frameSeconds - _skipAt < 4.0)) ? 1 : _skipDirection);
			}
			_skipAt = double.NegativeInfinity;
			_marqueeClock = 0.0;
			string appId = media.AppId;
			string title = media.Title;
			string artist = media.Artist;
			_trackApp = appId;
			_trackTitle = title;
			_trackArtist = artist;
			_hasTrack = true;
		}
		if (_frameSeconds - _swapAt >= 0.2)
		{
			_oldTitle = media.Title;
			_oldArtist = media.Artist;
		}
		SyncLook(artwork);
		// The cover's colours tint the card only with the "Album colours" background; with Plain the card
		// keeps the island's own look, so the visualizer and progress take the accent, as its setting says.
		AlbumTint? albumTint = (AlbumBackground ? _look?.Tint : null);
		SKColor sKColor;
		if (albumTint.HasValue)
		{
			AlbumTint valueOrDefault = albumTint.GetValueOrDefault();
			sKColor = new SKColor(valueOrDefault.Text.R, valueOrDefault.Text.G, valueOrDefault.Text.B);
		}
		else
		{
			sKColor = Secondary(153, 1f);
		}
		SKColor sKColor2 = sKColor;
		if (albumTint.HasValue && AlbumBackground)
		{
			sKColor2 = Mix(sKColor2, Paper, 0.5f);
		}
		SKColor sKColor3;
		if (albumTint.HasValue)
		{
			AlbumTint valueOrDefault2 = albumTint.GetValueOrDefault();
			sKColor3 = new SKColor(valueOrDefault2.Strong.R, valueOrDefault2.Strong.G, valueOrDefault2.Strong.B);
		}
		else
		{
			sKColor3 = Accent;
		}
		SKColor sKColor4 = sKColor3;
		if (!_tintSet || ReduceMotion)
		{
			_tintText = sKColor2;
			_tintStrong = sKColor4;
			_tintSet = true;
		}
		else
		{
			float k = 1f - MathF.Exp((0f - frameDt) * 8f);
			_tintText = Lerp(_tintText, sKColor2, k);
			_tintStrong = Lerp(_tintStrong, sKColor4, k);
		}
		bool isPlaying = media.IsPlaying;
		_playK = Ease(_playK, isPlaying ? 1f : 0f, 8f, frameDt);
		_morph = Ease(_morph, isPlaying ? 0f : 1f, 14f, frameDt);
		_bgK = Ease(_bgK, AlbumBackground ? 1f : 0f, 5f, frameDt);
		if (isPlaying)
		{
			_marqueeClock += frameDt;
			_ambientClock += frameDt;
		}
		if (flag && (Unsettled(_playK, isPlaying ? 1f : 0f) || Unsettled(_morph, isPlaying ? 0f : 1f) || Unsettled(_bgK, AlbumBackground ? 1f : 0f) || _tintText != sKColor2 || _tintStrong != sKColor4 || _frameSeconds - _swapAt < 0.52))
		{
			Animating = true;
		}
	}

	private void SyncLook(SKImage? artwork)
	{
		if (artwork != _lookArt)
		{
			_lookArt = artwork;
			_lookBuilding?.ContinueWith(delegate(Task<MusicLook> t)
			{
				if (t.Status == TaskStatus.RanToCompletion)
				{
					t.Result.Dispose();
				}
			}, TaskScheduler.Default);
			_lookBuilding = null;
			if (artwork == null)
			{
				_look?.Dispose();
				_look = null;
			}
			else
			{
				SKImage copy = MusicLook.Copy(artwork);
				if (copy != null)
				{
					_lookBuilding = Task.Run(delegate
					{
						using (copy)
						{
							return MusicLook.Build(copy);
						}
					});
				}
			}
		}
		Task<MusicLook> lookBuilding = _lookBuilding;
		if (lookBuilding != null && lookBuilding.IsCompleted)
		{
			_lookBuilding = null;
			if (lookBuilding.Status == TaskStatus.RanToCompletion)
			{
				_look?.Dispose();
				_look = lookBuilding.Result;
			}
		}
		if (_lookBuilding != null)
		{
			WaitLive();
		}
	}

	private float Ease(float value, float target, float rate, float dt)
	{
		if (!ReduceMotion)
		{
			return value + (target - value) * (1f - MathF.Exp((0f - dt) * rate));
		}
		return target;
	}

	private static bool Unsettled(float value, float target)
	{
		return MathF.Abs(value - target) > 0.004f;
	}

	private static SKColor Lerp(SKColor a, SKColor b, float k)
	{
		return new SKColor(Mix(a.Red, b.Red, k), Mix(a.Green, b.Green, k), Mix(a.Blue, b.Blue, k), Mix(a.Alpha, b.Alpha, k));
	}

	private static byte Mix(byte from, byte to, float k)
	{
		if (from == to)
		{
			return to;
		}
		int num = (int)MathF.Round((float)(int)from + (float)(to - from) * k);
		if (num == from)
		{
			num += Math.Sign(to - from);
		}
		return (byte)Math.Clamp(num, 0, 255);
	}

	private float Nudge(IslandHit kind)
	{
		if (ReduceMotion || !_kicks.TryGetValue(kind, out var value))
		{
			return 0f;
		}
		float num = (float)(_frameSeconds - value);
		if (num < 0f || num > 0.45f)
		{
			return 0f;
		}
		Animating = true;
		if (!(num < 0.06f))
		{
			return MathF.Exp((0f - (num - 0.06f)) / 0.09f) * MathF.Cos((num - 0.06f) * 18f);
		}
		return num / 0.06f;
	}

	private void DrawMusicBackdrop(SKCanvas canvas, SKRect island, IslandModel model, bool card, bool faceOnPill = false)
	{
		if (_look == null)
		{
			return;
		}
		float num = (card ? model.ExpandedContentAlpha : 0f);
		float num2 = (faceOnPill ? 0f : model.CompactContentAlpha);
		float num3 = MathF.Max(num, num2);
		if (num3 <= 0.001f)
		{
			return;
		}
		float num4 = num3 * _bgK;
		float num5 = num * 0.55f * _playK * _bgK;
		if (num4 <= 0.003f && num5 <= 0.003f)
		{
			return;
		}
		float num6 = NotchFlare(model);
		SKRect rect = (Vertical ? SKRect.Inflate(island, num6 + 6f, num6 + 2f) : new SKRect(island.Left - num6 - 2f, island.Top - 6f, island.Right + num6 + 2f, island.Bottom));
		canvas.Save();
		if (num4 > 0.003f)
		{
			SKImage ambient = _look.Ambient;
			if (ambient != null)
			{
				float num7 = (ReduceMotion ? 0f : (MathF.Sin((float)(_ambientClock / 2.6)) * 0.8f));
				float num8 = (island.Width + 40f) / 5.4f;
				float num9 = island.Left - 20f - (0.2f + num7 * 0.3f) * num8;
				SKRect dest = new SKRect(num9, island.Top - 20f, num9 + 6f * num8, island.Bottom + 20f);
				canvas.DrawImage(ambient, dest, new SKSamplingOptions(SKFilterMode.Linear), ImagePaint(SKColors.White.WithAlpha((byte)(255f * num4))));
				SyncBackdropShades(island);
				_shade.Color = SKColors.White.WithAlpha((byte)(255f * num4));
				_shade.Shader = _shadeAcross;
				canvas.DrawRect(rect, _shade);
				_shade.Shader = _shadeUp;
				canvas.DrawRect(rect, _shade);
				_shade.Shader = null;
				float num10 = num2 / (num + num2 + 0.0001f);
				if (num10 > 0.003f)
				{
					_shade.Color = SKColors.Black.WithAlpha((byte)(80f * num10 * num4));
					canvas.DrawRect(rect, _shade);
				}
			}
		}
		if (num5 > 0.003f)
		{
			SKImage glow = _look.Glow;
			if (glow != null)
			{
				SKRect sKRect = ArtRect(island, model);
				float num11 = 260f * sKRect.Width / 74f;
				canvas.DrawImage(glow, SKRect.Create(sKRect.MidX - num11 / 2f, sKRect.MidY - num11 / 2f, num11, num11), new SKSamplingOptions(SKFilterMode.Linear), ImagePaint(SKColors.White.WithAlpha((byte)(255f * num5))));
			}
		}
		canvas.Restore();
	}

	private void SyncBackdropShades(SKRect island)
	{
		if (_shadeAcross == null || _shadeUp == null || !(_shadesFor == island))
		{
			_shadeAcross?.Dispose();
			_shadeUp?.Dispose();
			_shadeAcross = SKShader.CreateLinearGradient(new SKPoint(island.Left, 0f), new SKPoint(island.Right, 0f), new SKColor[3]
			{
				new SKColor(0, 0, 0, 176),
				new SKColor(0, 0, 0, 96),
				new SKColor(0, 0, 0, 133)
			}, new float[3] { 0f, 0.45f, 1f }, SKShaderTileMode.Clamp);
			_shadeUp = SKShader.CreateLinearGradient(new SKPoint(0f, island.Bottom), new SKPoint(0f, island.Bottom - island.Height * 0.45f), new SKColor[2]
			{
				new SKColor(0, 0, 0, 160),
				new SKColor(0, 0, 0, 0)
			}, SKShaderTileMode.Clamp);
			_shadesFor = island;
		}
	}

	private void DisposeBackdropShades()
	{
		_shade.Dispose();
		_shadeAcross?.Dispose();
		_shadeUp?.Dispose();
	}

	private static SKRect ArtRect(SKRect island, IslandModel model)
	{
		Vec2 artOrigin = model.ArtOrigin;
		return SKRect.Create(island.Left + artOrigin.X, island.Top + artOrigin.Y, model.ArtSize, model.ArtSize);
	}

	private void TransformCover(SKCanvas canvas, SKRect artRect, IslandModel model)
	{
		float num = ((model.Panel == CardPanel.Media) ? model.ExpandedContentAlpha : 0f);
		if (!(num <= 0.001f))
		{
			float num2 = 1f - 0.14f * (1f - _playK) * num;
			float num3 = FlipAngle() * num;
			float midX = artRect.MidX;
			float midY = artRect.MidY;
			float x = num3 * (float)Math.PI / 180f;
			SKMatrix matrix = new SKMatrix(MathF.Cos(x), 0f, 0f, 0f, 1f, 0f, (0f - MathF.Sin(x)) / 260f, 0f, 1f);
			canvas.Concat(SKMatrix.CreateTranslation(midX, midY).PreConcat(matrix).PreConcat(SKMatrix.CreateScale(num2, num2))
				.PreConcat(SKMatrix.CreateTranslation(0f - midX, 0f - midY)));
		}
	}

	private float CoverDim(IslandModel model)
	{
		if (model.Panel != 0)
		{
			return 0f;
		}
		return 0.45f * (1f - _playK) * model.ExpandedContentAlpha;
	}

	private float FlipAngle()
	{
		double num = _frameSeconds - _swapAt;
		if (num < 0.0 || num >= 0.44)
		{
			return 0f;
		}
		if (num < 0.18)
		{
			float num2 = (float)(num / 0.18);
			return (float)_swapDirection * 90f * num2 * num2;
		}
		float u = (float)((num - 0.18) / 0.26);
		return (float)(-_swapDirection) * 90f * (1f - EaseOutBack(u));
	}

	private static float EaseOutBack(float u)
	{
		float num = u - 1f;
		return 1f + 2.1f * num * num * num + 1.1f * num * num;
	}

	private void DrawExpanded(SKCanvas canvas, SKRect island, IslandModel model, MediaSnapshot media, DateTimeOffset now)
	{
		float expandedContentAlpha = model.ExpandedContentAlpha;
		SKPoint? layoutPointer = LayoutPointer;
		SKRect sKRect = ArtRect(island, model);
		DrawSourceBadge(canvas, sKRect, expandedContentAlpha);
		AddHit(IslandHit.MusicSource, sKRect);
		DrawMeta(canvas, island, media, expandedContentAlpha);
		DrawTransport(canvas, island, media, expandedContentAlpha, layoutPointer);
		DrawMusicProgress(canvas, island, media, now, expandedContentAlpha, layoutPointer);
		DrawMusicVolume(canvas, island, media, expandedContentAlpha, layoutPointer);
		// The music-background toggle lives in the tab row's "•••" overflow now, not in this corner.
		if (!model.TabsExpanded)
		{
			DrawHeadsetBadge(canvas, island, expandedContentAlpha, island.Right - 22f);
		}
	}

	private void DrawSourceBadge(SKCanvas canvas, SKRect art, float alpha)
	{
		float num = (1f - 0.15f * (1f - _playK)) * (art.Width / _m.ExpandedArtSize);
		float num2 = 24f * num;
		SKRect rect = SKRect.Create(art.Right + 7f * num - num2, art.Bottom + 7f * num - num2, num2, num2);
		byte alpha2 = (byte)(255f * alpha);
		_fill.Color = Theme.Pill.WithAlpha((byte)((float)Math.Max((int)Theme.Pill.Alpha, 224) * alpha));
		canvas.DrawRoundRect(SKRect.Inflate(rect, 2.5f, 2.5f), Round(8f * num + 2.5f), _fill);
		using SKRoundRect rect2 = new SKRoundRect(rect, Round(8f * num));
		SKImage sourceIcon = SourceIcon;
		if (sourceIcon != null)
		{
			_fill.Color = new SKColor(38, 38, 42, alpha2);
			canvas.DrawRoundRect(rect2, _fill);
			canvas.DrawImage(sourceIcon, SKRect.Inflate(rect, -3f * num, -3f * num), ArtSampling, ImagePaint(SKColors.White.WithAlpha(alpha2)));
		}
		else
		{
			_fill.Color = BarTint.WithAlpha(alpha2);
			canvas.DrawRoundRect(rect2, _fill);
			Lucide.Draw(canvas, LucideIcon.Music, rect.MidX, rect.MidY, 14f * num, Ink.WithAlpha(alpha2));
		}
	}

	private void DrawMeta(SKCanvas canvas, SKRect island, MediaSnapshot media, float alpha)
	{
		float num = island.Left + 112f;
		float num2 = ControlsLeft(island) - 6f - num;
		AddHit(IslandHit.MusicSource, SKRect.Create(num, island.Top + 44f - 2f, num2, 42f));
		float num3 = (float)(_frameSeconds - _swapAt);
		int num4;
		float value;
		float num7;
		if (num3 >= 0f)
		{
			num4 = (((double)num3 < 0.2) ? 1 : 0);
			if (num4 != 0)
			{
				float num5 = -10f * (num3 / 0.2f) * (num3 / 0.2f);
				float num6 = 1f - num3 / 0.2f;
				value = num6;
				num7 = num5;
				goto IL_00fd;
			}
		}
		else
		{
			num4 = 0;
		}
		if (!((double)num3 >= 0.2) || !((double)num3 < 0.52))
		{
			float num6 = 1f;
			value = num6;
			num7 = 0f;
		}
		else
		{
			float num8 = 12f * (1f - EaseOutBack((num3 - 0.2f) / 0.32f));
			float num6 = (num3 - 0.2f) / 0.32f;
			value = num6;
			num7 = num8;
		}
		goto IL_00fd;
		IL_00fd:
		string text = ((num4 != 0) ? _oldTitle : media.Title);
		string text2 = ((num4 != 0) ? _oldArtist : media.Artist);
		if (text.Length == 0)
		{
			text = Loc.T("Not playing");
		}
		float num9 = alpha * Math.Clamp(value, 0f, 1f);
		_text.Color = TextPrimary.WithAlpha((byte)(255f * num9));
		DrawTitle(canvas, text, num, island.Top + 44f + 16f + num7, num2, num9);
		_text.Color = _tintText.WithAlpha((byte)((float)(int)_tintText.Alpha * num9));
		Text(canvas, Ellipsize(text2, _subtitleFont, num2), num, island.Top + 44f + 36f + num7, SKTextAlign.Left, _subtitleFont, _text);
	}

	private void DrawTitle(SKCanvas canvas, string title, float left, float baseline, float width, float alpha)
	{
		if (title != _measuredTitle)
		{
			_measuredTitle = title;
			_measuredWidth = Measure(_titleFont, title);
		}
		float measuredWidth = _measuredWidth;
		if (measuredWidth <= width || ReduceMotion)
		{
			Text(canvas, Ellipsize(title, _titleFont, width), left, baseline, SKTextAlign.Left, _titleFont, _text);
			return;
		}
		float num = (measuredWidth + 22f) / 30f;
		float num2 = (float)(_marqueeClock % (double)(3f + num));
		float num3 = ((num2 < 3f) ? 0f : ((num2 - 3f) * 30f));
		SKRect sKRect = new SKRect(left, baseline - 20f, left + width, baseline + 8f);
		canvas.SaveLayer(sKRect, null);
		Text(canvas, title, left - num3, baseline, SKTextAlign.Left, _titleFont, _text);
		Text(canvas, title, left - num3 + measuredWidth + 22f, baseline, SKTextAlign.Left, _titleFont, _text);
		float num4 = Math.Clamp(num3 / 10f, 0f, 1f);
		byte fadeAlpha = (byte)(255f * (1f - num4));
		(float Left, float Width, byte FadeAlpha) marqueeKey = (sKRect.Left, width, fadeAlpha);
		if (_marqueeShader == null || _marqueeFor != marqueeKey)
		{
			_marqueeShader?.Dispose();
			_colors4[0] = SKColors.Black.WithAlpha(fadeAlpha);
			_colors4[1] = SKColors.Black;
			_colors4[2] = SKColors.Black;
			_colors4[3] = SKColors.Transparent;
			_stops4[0] = 0f;
			_stops4[1] = 10f / width;
			_stops4[2] = 1f - 12f / width;
			_stops4[3] = 1f;
			_marqueeShader = SKShader.CreateLinearGradient(new SKPoint(sKRect.Left, 0f), new SKPoint(sKRect.Right, 0f), _colors4, _stops4, SKShaderTileMode.Clamp);
			_marqueeFor = marqueeKey;
		}
		_dstInPaint.Shader = _marqueeShader;
		try
		{
			canvas.DrawRect(sKRect, _dstInPaint);
		}
		finally
		{
			_dstInPaint.Shader = null;
		}
		canvas.Restore();
	}

	private static float ControlsLeft(SKRect island)
	{
		return island.Right - 18f - 128f;
	}

	private void DrawTransport(SKCanvas canvas, SKRect island, MediaSnapshot media, float alpha, SKPoint? pointer)
	{
		float num = island.Top + 46f + 24f;
		SKRect box = SKRect.Create(ControlsLeft(island), num - 18f, 36f, 36f);
		SKRect sKRect = SKRect.Create(box.Right + 4f, num - 24f, 48f, 48f);
		SKRect box2 = SKRect.Create(sKRect.Right + 4f, num - 18f, 36f, 36f);
		DrawSkip(canvas, box, IslandHit.Previous, media.CanSkipPrevious, -1, alpha, pointer);
		DrawSkip(canvas, box2, IslandHit.Next, media.CanSkipNext, 1, alpha, pointer);
		float hover = HoverK(IslandHit.PlayPause, Over(pointer, sKRect));
		float num2 = PressK(IslandHit.PlayPause, Pressed(IslandHit.PlayPause, pointer, sKRect) || Nudge(IslandHit.PlayPause) > 0.3f);
		DrawHoverSquare(canvas, sKRect, 16f, hover, alpha);
		canvas.Save();
		float num3 = 1f - 0.12f * num2;
		canvas.Scale(num3, num3, sKRect.MidX, sKRect.MidY);
		DrawPlayMorph(canvas, sKRect.MidX, sKRect.MidY, 30f, Paper.WithAlpha((byte)(255f * alpha)));
		canvas.Restore();
		AddHit(IslandHit.PlayPause, sKRect);
	}

	private void DrawSkip(SKCanvas canvas, SKRect box, IslandHit kind, bool enabled, int direction, float alpha, SKPoint? pointer)
	{
		float hover = (enabled ? HoverK(kind, Over(pointer, box)) : HoverK(kind, over: false));
		DrawHoverSquare(canvas, box, 12f, hover, alpha);
		float num = Nudge(kind) * 7f * (float)direction;
		SKColor color = Paper.WithAlpha((byte)((float)(enabled ? 255 : 90) * alpha));
		DrawSolidIcon(canvas, (direction < 0) ? SkipBackPath.Value : SkipNextPath.Value, box.MidX + num, box.MidY, 20f, color);
		AddHit(kind, box);
	}

	private void DrawSolidIcon(SKCanvas canvas, SKPath path, float cx, float cy, float size, SKColor color)
	{
		canvas.Save();
		canvas.Translate(cx - size / 2f, cy - size / 2f);
		canvas.Scale(size / 24f);
		using SKPaint paint = new SKPaint
		{
			IsAntialias = true,
			Color = color,
			Style = SKPaintStyle.StrokeAndFill,
			StrokeWidth = 1.2f,
			StrokeJoin = SKStrokeJoin.Round
		};
		canvas.DrawPath(path, paint);
		canvas.Restore();
	}

	private void DrawPlayMorph(SKCanvas canvas, float cx, float cy, float size, SKColor color)
	{
		float num = _morph * _morph * (3f - 2f * _morph);
		float num2 = size / 24f;
		using SKPath sKPath = new SKPath();
		for (int i = 0; i < 2; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				SKPoint sKPoint = PauseShape[i][j];
				SKPoint sKPoint2 = PlayShape[i][j];
				SKPoint point = new SKPoint(cx + (sKPoint.X + (sKPoint2.X - sKPoint.X) * num - 12f) * num2, cy + (sKPoint.Y + (sKPoint2.Y - sKPoint.Y) * num - 12f) * num2);
				if (j == 0)
				{
					sKPath.MoveTo(point);
				}
				else
				{
					sKPath.LineTo(point);
				}
			}
			sKPath.Close();
		}
		using SKPaint paint = new SKPaint
		{
			IsAntialias = true,
			Color = color,
			Style = SKPaintStyle.StrokeAndFill,
			StrokeWidth = 1.2f * num2,
			StrokeJoin = SKStrokeJoin.Round
		};
		canvas.DrawPath(sKPath, paint);
	}

	private void DrawMusicVolume(SKCanvas canvas, SKRect island, MediaSnapshot media, float alpha, SKPoint? pointer)
	{
		MusicVolume musicVolume = MusicVolume;
		bool flag = media.HasSession && (LyricsAvailable || LyricsOpen);
		float num = island.Top + 153f - 4f;
		float num2 = (flag ? (24f + (musicVolume.Available ? 10f : 0f)) : 0f) + (musicVolume.Available ? 108f : 0f);
		if (num2 <= 0f)
		{
			return;
		}
		float num3 = island.MidX - num2 / 2f;
		if (flag)
		{
			SKRect rect = SKRect.Create(num3, num - 11f, 24f, 22f);
			float num4 = HoverK(IslandHit.Lyrics, Over(pointer, rect));
			_fill.Color = (LyricsOpen ? Accent.WithAlpha((byte)(56f * alpha)) : SKColors.White.WithAlpha((byte)(46f * num4 * alpha)));
			if (LyricsOpen || num4 > 0.003f)
			{
				canvas.DrawRoundRect(rect, Round(7f), _fill);
			}
			DrawLyricsGlyph(canvas, rect.MidX, rect.MidY + 0.5f, alpha);
			AddHit(IslandHit.Lyrics, SKRect.Inflate(rect, 2f, 2f));
			num3 = rect.Right + 10f;
		}
		if (musicVolume.Available)
		{
			SKRect rect2 = SKRect.Create(num3, num - 9f, 18f, 18f);
			SKRect sKRect = new SKRect(num3 + 24f, num - 7f, num3 + 108f, num + 7f);
			float num5 = (musicVolume.Muted ? 0f : Math.Clamp(musicVolume.Level, 0f, 1f));
			float num6 = HoverK(IslandHit.MusicMute, Over(pointer, SKRect.Inflate(rect2, 3f, 2f)));
			LucideIcon icon = ((num5 <= 0.001f) ? LucideIcon.VolumeX : ((num5 > 0.5f) ? LucideIcon.Volume : LucideIcon.Volume1));
			Lucide.Draw(canvas, icon, rect2.MidX, rect2.MidY, 15f, Paper.WithAlpha((byte)((176f + 79f * num6) * alpha)));
			AddHit(IslandHit.MusicMute, SKRect.Inflate(rect2, 3f, 2f));
			SKRect rect3 = new SKRect(sKRect.Left - 7f, num - 9f, sKRect.Right + 7f, num + 9f);
			bool flag2 = PressedHit.Kind == IslandHit.MusicVolume;
			float num7 = HoverK(IslandHit.MusicVolume, flag2 || Over(pointer, rect3));
			float num8 = 3f + 3f * num7;
			SKRect rect4 = new SKRect(sKRect.Left, num - num8 / 2f, sKRect.Right, num + num8 / 2f);
			_fill.Color = SKColors.White.WithAlpha((byte)(38f * alpha));
			canvas.DrawRoundRect(rect4, num8 / 2f, _fill);
			if (num5 > 0f)
			{
				_fill.Color = Paper.WithAlpha((byte)(255f * alpha));
				canvas.DrawRoundRect(new SKRect(rect4.Left, rect4.Top, rect4.Left + MathF.Max(num8, rect4.Width * num5), rect4.Bottom), num8 / 2f, _fill);
			}
			AddHit(IslandHit.MusicVolume, rect3);
			bool flag3 = flag2 || musicVolume.ShownUntil > _frameSeconds;
			float num9 = HoverK(IslandHit.None, flag3);
			if (num9 > 0.01f)
			{
				string text = (musicVolume.Muted ? Loc.T("Muted") : $"{(int)MathF.Round(musicVolume.Level * 100f)}%");
				_text.Color = Paper.WithAlpha((byte)(230f * num9 * alpha));
				float y = island.Right - 22f - Measure(_monoFont, "-00:00") - 8f - (sKRect.Right + 8f);
				Text(canvas, Ellipsize(text, _monoFont, MathF.Max(24f, y)), sKRect.Right + 8f, num + 4f, SKTextAlign.Left, _monoFont, _text);
			}
			if (flag3)
			{
				WaitLive();
			}
		}
	}

	private void DrawBubble(SKCanvas canvas, string words, float cx, float bottom, float alpha)
	{
		float num = Measure(_monoFont, words) + 12f;
		SKRect rect = new SKRect(cx - num / 2f, bottom - 17f, cx + num / 2f, bottom);
		_fill.Color = Paper.WithAlpha((byte)(255f * alpha));
		canvas.DrawRoundRect(rect, Round(6f), _fill);
		_text.Color = Ink.WithAlpha((byte)(255f * alpha));
		Text(canvas, words, rect.MidX, rect.Bottom - 5f, SKTextAlign.Center, _monoFont, _text);
	}

	private void DrawPaletteGlyph(SKCanvas canvas, float cx, float cy, float size, bool on, float alpha)
	{
		SKColor color = Paper.WithAlpha((byte)((float)(on ? 255 : 128) * alpha));
		Lucide.Draw(canvas, LucideIcon.Palette, cx, cy, size, color);
		float num = size / 24f;
		_fill.Color = (on ? BarTint : Paper.WithAlpha(128)).WithAlpha((byte)((float)(on ? 255 : 128) * alpha));
		(float, float)[] dots = Dots;
		for (int i = 0; i < dots.Length; i++)
		{
			var (num2, num3) = dots[i];
			canvas.DrawCircle(cx + (num2 - 12f) * num, cy + (num3 - 12f) * num, 1.7f * num, _fill);
		}
	}

	private void DrawLyricsGlyph(SKCanvas canvas, float cx, float cy, float alpha)
	{
		SKColor color = (LyricsOpen ? Accent : Paper).WithAlpha((byte)((float)(LyricsOpen ? 255 : 192) * alpha));
		SKRect rect = SKRect.Create(cx - 7f, cy - 6f, 14f, 10f);
		_stroke.StrokeWidth = 1.4f;
		_stroke.Color = color;
		canvas.DrawRoundRect(rect, 3f, 3f, _stroke);
		canvas.DrawLine(cx - 3f, rect.Bottom, cx - 5f, rect.Bottom + 3f, _stroke);
		canvas.DrawLine(cx - 4f, cy - 2.6f, cx + 4f, cy - 2.6f, _stroke);
		canvas.DrawLine(cx - 4f, cy + 0.6f, cx + 1.5f, cy + 0.6f, _stroke);
	}

	private void DrawHeadsetBadge(SKCanvas canvas, SKRect island, float alpha, float right)
	{
		BluetoothDeviceInfo? headsetBadge = HeadsetBadge;
		if (headsetBadge.HasValue)
		{
			int? batteryPercent = headsetBadge.GetValueOrDefault().BatteryPercent;
			if (batteryPercent.HasValue)
			{
				int valueOrDefault = batteryPercent.GetValueOrDefault();
				byte alpha2 = (byte)(255f * alpha);
				float num = island.Top + 7f + 12f;
				_text.Color = ((valueOrDefault <= 20) ? WarnAmber.WithAlpha(alpha2) : Secondary(153, alpha));
				Text(canvas, $"{valueOrDefault}%", right, num + 4f, SKTextAlign.Right, _clockFont, _text);
				float cx = right - Measure(_clockFont, $"{valueOrDefault}%") - 8f;
				DrawBluetoothRune(canvas, cx, num, 0.8f, BluetoothBlue.WithAlpha(alpha2));
			}
		}
	}

	private void DrawBluetoothRune(SKCanvas canvas, float cx, float cy, float s, SKColor color)
	{
		_stroke.StrokeWidth = 1.6f;
		_stroke.Color = color;
		using SKPathBuilder sKPathBuilder = new SKPathBuilder();
		sKPathBuilder.MoveTo(cx - 4f * s, cy - 4.5f * s);
		sKPathBuilder.LineTo(cx + 4f * s, cy + 4f * s);
		sKPathBuilder.LineTo(cx, cy + 8f * s);
		sKPathBuilder.LineTo(cx, cy - 8f * s);
		sKPathBuilder.LineTo(cx + 4f * s, cy - 4f * s);
		sKPathBuilder.LineTo(cx - 4f * s, cy + 4.5f * s);
		using SKPath path = sKPathBuilder.Detach();
		canvas.DrawPath(path, _stroke);
	}

	private void DrawMusicProgress(SKCanvas canvas, SKRect island, MediaSnapshot media, DateTimeOffset now, float alpha, SKPoint? pointer)
	{
		float num = island.Left + 22f;
		float num2 = island.Width - 44f;
		float num3 = island.Top + 126f;
		SKRect rect = new SKRect(num, num3 - 8f, num + num2, num3 + 7f);
		AddHit(IslandHit.Progress, rect);
		MediaTimeline timeline = media.Timeline;
		bool flag = PressedHit.Kind == IslandHit.Progress && pointer.HasValue;
		float num4 = HoverK(IslandHit.Progress, flag || Over(pointer, rect));
		float num5 = (flag ? Math.Clamp((pointer.Value.X - num) / num2, 0f, 1f) : ((float)timeline.ProgressAt(now)));
		float head = num + num2 * num5;
		float num6 = ((Over(pointer, rect) || flag) ? (pointer.Value.X - num) : (-1f));
		SKColor color = _tintStrong.WithAlpha((byte)(255f * alpha));
		float seconds = (ReduceMotion ? 0f : ((float)_frameSeconds));
		BarFrame b = new BarFrame(canvas, num, num2, num3, num5, head, color, seconds, num4, num6, alpha);
		switch (MusicCardStyle.Bar(ProgressBar))
		{
		case "pixels":
			DrawPixelBar(b);
			break;
		case "comet":
			DrawCometBar(b, media.IsPlaying);
			break;
		case "shape":
			DrawShapeBar(b, media.Title);
			break;
		case "simple":
			DrawSimpleBar(b);
			break;
		case "hearts":
			DrawHeartBar(b);
			break;
		default:
			DrawWaveBar(b);
			break;
		}
		_text.Color = Secondary(160, alpha);
		TimeSpan timeSpan = ((flag && timeline.HasDuration) ? (timeline.Duration * num5) : timeline.PositionAt(now));
		Text(canvas, MediaTimeline.FormatClock(timeSpan), num, island.Top + 153f, SKTextAlign.Left, _monoFont, _text);
		if (timeline.HasDuration)
		{
			Text(canvas, "-" + MediaTimeline.FormatClock(timeline.Duration - timeSpan), num + num2, island.Top + 153f, SKTextAlign.Right, _monoFont, _text);
		}
		if (num4 > 0.01f && num6 >= 0f && timeline.HasDuration)
		{
			float cx = num + Math.Clamp(num6, 0f, num2);
			DrawBubble(canvas, MediaTimeline.FormatClock(timeline.Duration * Math.Clamp(num6 / num2, 0f, 1f)), cx, num3 - 9f, num4 * alpha);
		}
	}

	private void Pill(SKCanvas canvas, float x, float y, float w, float h, SKColor color)
	{
		_fill.Color = color;
		_fill.Shader = null;
		canvas.DrawRoundRect(SKRect.Create(x, y, w, h), MathF.Min(w, h) / 2f, _fill);
	}

	private SKColor Track(byte level, float alpha)
	{
		return SKColors.White.WithAlpha((byte)((float)(int)level * alpha));
	}

	private void DrawSimpleBar(BarFrame b)
	{
		float num = 4f + 4f * b.Hover;
		Pill(b.Canvas, b.Left, b.Cy - num / 2f, b.Width, num, Track(38, b.Alpha));
		if (b.Progress > 0f)
		{
			Pill(b.Canvas, b.Left, b.Cy - num / 2f, MathF.Max(num, b.Head - b.Left), num, b.Color);
		}
	}

	private void DrawWaveBar(BarFrame b)
	{
		SKCanvas canvas = b.Canvas;
		float strokeWidth = 2.6f + 1.4f * b.Hover;
		float num = 2.8f * _playK;
		_stroke.StrokeWidth = strokeWidth;
		if (b.Head + 7f < b.Right)
		{
			_stroke.Color = Track(46, b.Alpha);
			canvas.DrawLine(b.Head + 7f, b.Cy, b.Right, b.Cy, _stroke);
		}
		if (b.Head > b.Left + 1f)
		{
			using SKPath sKPath = new SKPath();
			for (float num2 = b.Left; num2 <= b.Head; num2 += 0.75f)
			{
				float num3 = MathF.Min(1f, (b.Head - num2) / 10f);
				float y = b.Cy + MathF.Sin((num2 - b.Left) / 20f * (float)Math.PI * 2f - b.Seconds * 4.4f) * num * num3;
				if (num2 == b.Left)
				{
					sKPath.MoveTo(num2, y);
				}
				else
				{
					sKPath.LineTo(num2, y);
				}
			}
			sKPath.LineTo(b.Head, b.Cy);
			_stroke.Color = b.Color;
			canvas.DrawPath(sKPath, _stroke);
		}
		float num4 = 11f + 3f * b.Hover;
		float num5 = 3.4f + b.Hover;
		Pill(canvas, b.Head - num5 / 2f, b.Cy - num4 / 2f, num5, num4, Paper.WithAlpha((byte)(255f * b.Alpha)));
	}

	private void DrawPixelBar(BarFrame b)
	{
		SKCanvas canvas = b.Canvas;
		int num = (int)(b.Width / 4.5f) + 1;
		int num2 = -1;
		int num3 = 1;
		for (int i = 0; i < num; i++)
		{
			float num4 = b.Left + (float)i * 4.5f;
			float num5 = num4 + 1.5f;
			bool flag = num5 <= b.Head;
			float num6 = ((b.HoverX >= 0f) ? (MathF.Exp(0f - MathF.Pow((num5 - b.Left - b.HoverX) / 15f, 2f)) * b.Hover) : 0f);
			int num7 = 1 + (int)MathF.Round(num6 * 2.4f);
			if (flag && num5 + 4.5f > b.Head)
			{
				num2 = i;
				num3 = num7;
				continue;
			}
			float value = (flag ? (0.62f + 0.38f * (0.5f + 0.5f * MathF.Sin(b.Seconds * 5f - (float)i * 0.45f)) * _playK + 0.2f * (1f - _playK)) : (0.17f + num6 * 0.3f));
			_fill.Color = (flag ? b.Color : SKColors.White.WithAlpha((byte)(255f * b.Alpha))).WithAlpha((byte)(Math.Clamp(value, 0f, 1f) * (flag ? ((float)(int)b.Color.Alpha) : (255f * b.Alpha))));
			for (int j = 0; j < num7; j++)
			{
				canvas.DrawRect(SKRect.Create(num4, b.Cy + 1.5f - 3f - (float)j * 4.5f, 3f, 3f), _fill);
			}
		}
		if (num2 >= 0)
		{
			float x = b.Left + (float)num2 * 4.5f - 0.5f;
			float num8 = 7f + 4f * (0.5f + 0.5f * MathF.Sin(b.Seconds * 4f)) * _playK;
			SKPaint paint = BlurPaint(num8 / 2f, GlowColor(b));
			for (int k = 0; k < num3; k++)
			{
				canvas.DrawRect(SKRect.Create(x, b.Cy + 2f - 4f - (float)k * 4.5f, 4f, 4f), paint);
			}
			_fill.Color = Paper.WithAlpha((byte)(255f * b.Alpha));
			for (int l = 0; l < num3; l++)
			{
				canvas.DrawRect(SKRect.Create(x, b.Cy + 2f - 4f - (float)l * 4.5f, 4f, 4f), _fill);
			}
		}
	}

	private static SKColor GlowColor(BarFrame b)
	{
		return b.Color.WithAlpha((byte)((float)(int)b.Color.Alpha * b.Alpha));
	}

	private void DrawCometBar(BarFrame b, bool playing)
	{
		SKCanvas canvas = b.Canvas;
		float num = 3f + 3f * b.Hover;
		Pill(canvas, b.Left, b.Cy - num / 2f, b.Width, num, Track(31, b.Alpha));
		if (b.Head > b.Left + 1f)
		{
			(float Left, float Head, SKColor Color, float Alpha) cometKey = (b.Left, b.Head, b.Color, b.Alpha);
			if (_cometShader == null || _cometFor != cometKey)
			{
				_cometShader?.Dispose();
				_colors3[0] = b.Color.WithAlpha((byte)(20f * b.Alpha));
				_colors3[1] = b.Color.WithAlpha((byte)(144f * b.Alpha));
				_colors3[2] = b.Color;
				_cometShader = SKShader.CreateLinearGradient(new SKPoint(b.Left, 0f), new SKPoint(b.Head, 0f), _colors3, CometStops, SKShaderTileMode.Clamp);
				_cometFor = cometKey;
			}
			_fill.Color = SKColors.White;
			_fill.Shader = _cometShader;
			canvas.DrawRoundRect(new SKRect(b.Left, b.Cy - num / 2f, b.Head, b.Cy + num / 2f), num / 2f, _fill);
			_fill.Shader = null;
		}
		float frameDt = _frameDt;
		if (playing && !ReduceMotion)
		{
			_sparkDue += frameDt * 24f;
			while (_sparkDue > 1f)
			{
				_sparkDue -= 1f;
				_sparks.Add(new Spark
				{
					X = b.Head - b.Left,
					Y = 0f,
					Vx = 0f - (8f + Random.Shared.NextSingle() * 24f),
					Vy = (Random.Shared.NextSingle() - 0.5f) * 18f,
					Life = 1f
				});
			}
		}
		for (int num2 = _sparks.Count - 1; num2 >= 0; num2--)
		{
			Spark value = _sparks[num2];
			value.Life -= frameDt * 1.5f;
			if (value.Life <= 0f)
			{
				_sparks.RemoveAt(num2);
			}
			else
			{
				value.X += value.Vx * frameDt;
				value.Y += value.Vy * frameDt;
				value.Vy *= 0.95f;
				_sparks[num2] = value;
				float num3 = 0.5f + 1.6f * value.Life;
				_fill.Color = b.Color.WithAlpha((byte)((float)(int)b.Color.Alpha * value.Life * 0.9f));
				canvas.DrawRect(SKRect.Create(b.Left + value.X - num3 / 2f, b.Cy + value.Y - num3 / 2f, num3, num3), _fill);
			}
		}
		if (!playing && _sparks.Count > 0)
		{
			Animating = true;
		}
		float num4 = (ReduceMotion ? 0f : (MathF.Pow(MathF.Max(0f, MathF.Sin(b.Seconds * (float)Math.PI * 2f)), 10f) * _playK));
		float radius = (3.4f + 1.6f * b.Hover) * (1f + 0.3f * num4);
		float sigma = (10f + 8f * num4) / 2f;
		canvas.DrawCircle(b.Head, b.Cy, radius, BlurPaint(sigma, GlowColor(b)));
		_fill.Shader = null;
		_fill.Color = SKColors.White.WithAlpha((byte)(255f * b.Alpha));
		canvas.DrawCircle(b.Head, b.Cy, radius, _fill);
	}

	private void DrawShapeBar(BarFrame b, string title)
	{
		if (_shapeKey != title || _shape.Length != 96)
		{
			_shapeKey = title;
			_shape = MusicCardStyle.SongShape(title, 96);
		}
		float num = b.Width / 96f;
		float num2 = MathF.Max(1.6f, num - 1.4f);
		float num3 = ((b.HoverX >= 0f) ? (b.Left + b.HoverX) : (-1f));
		for (int i = 0; i < 96; i++)
		{
			float num4 = b.Left + (float)i * num;
			float num5 = num4 + num2 / 2f;
			float num6 = MathF.Max(0f, 1f - MathF.Abs(num5 - b.Head) / 9f) * 0.4f * MathF.Abs(MathF.Sin(b.Seconds * 9f + (float)i)) * _playK;
			float num7 = MathF.Max(2.2f, (_shape[i] + num6) * (12f + 4f * b.Hover));
			SKColor color = ((num5 <= b.Head) ? b.Color : ((num5 <= num3) ? b.Color.WithAlpha((byte)(112f * b.Alpha)) : Track(56, b.Alpha)));
			Pill(b.Canvas, num4, b.Cy - num7 / 2f, num2, num7, color);
		}
	}

	private void DrawNoticeGlyph(SKCanvas canvas, NoticeGlyph glyph, float cx, float cy, float s, SKColor color)
	{
		LucideIcon? lucideIcon = glyph switch
		{
			NoticeGlyph.Files => LucideIcon.Folder, 
			NoticeGlyph.Phone => LucideIcon.Smartphone, 
			NoticeGlyph.Message => LucideIcon.Message, 
			NoticeGlyph.Script => LucideIcon.Terminal, 
			NoticeGlyph.Media => LucideIcon.Video, 
			NoticeGlyph.Chart => LucideIcon.TrendingUp, 
			NoticeGlyph.Audio => LucideIcon.Volume, 
			NoticeGlyph.Power => LucideIcon.Zap, 
			NoticeGlyph.Colour => LucideIcon.Palette, 
			NoticeGlyph.Reminder => LucideIcon.Bell, 
			NoticeGlyph.Camera => LucideIcon.Camera, 
			NoticeGlyph.Download => LucideIcon.Download, 
			NoticeGlyph.Web => LucideIcon.Globe, 
			NoticeGlyph.Warning => LucideIcon.AlertTriangle, 
			_ => null, 
		};
		if (lucideIcon.HasValue)
		{
			LucideIcon valueOrDefault = lucideIcon.GetValueOrDefault();
			Lucide.Draw(canvas, valueOrDefault, cx, cy, s, color);
		}
	}

	private void DrawNotices(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		SKRect area = new SKRect(island.Left + 16f, island.Top + 28f, island.Right - 16f, island.Bottom - 12f);
		if (_frameSeconds - _noticesShownAt > 0.5)
		{
			_noticesSeenBefore = _noticesSeen;
			_noticeOffset = float.NaN;
			_noticeHeights.Clear();
		}
		_noticesShownAt = _frameSeconds;
		_noticesSeen = DateTimeOffset.Now;
		_noticeCards.Clear();
		_noticePeeks.Clear();
		_noticeCut.Clear();
		if (panels.Notices.Count == 0)
		{
			FitTo(island, island.Top + 120f);
			NoticeExtent = default((float, float));
			_noticeTrack = SKRect.Empty;
			Lucide.Draw(canvas, LucideIcon.Bell, area.MidX, area.MidY - 14f, 20f, Paper.WithAlpha((byte)(128f * alpha)));
			_text.Color = Secondary(170, alpha);
			Text(canvas, Loc.T("Nothing yet"), area.MidX, area.MidY + 16f, SKTextAlign.Center, _subtitleFont, _text);
			return;
		}
		List<(int, int)> list = new List<(int, int)>();
		for (int i = 0; i < panels.Notices.Count; i++)
		{
			if (list.Count > 0)
			{
				if (SameNotice(panels.Notices[list[list.Count - 1].Item1], panels.Notices[i]))
				{
					list[list.Count - 1] = (list[list.Count - 1].Item1, list[list.Count - 1].Item2 + 1);
					continue;
				}
			}
			list.Add((i, 0));
		}
		SKRect list2 = new SKRect(area.Left, area.Top, area.Right, area.Bottom - 26f);
		_noticeWidth = list2.Width;
		float[] array = new float[list.Count];
		float[] array2 = new float[list.Count];
		OpenNotice?[] array3 = new OpenNotice?[list.Count];
		float num = 0f;
		float num2 = 0f;
		for (int j = 0; j < list.Count; j++)
		{
			NoticeEntry noticeEntry = panels.Notices[list[j].Item1];
			_noticeCards.Add(noticeEntry);
			if ((object)noticeEntry == panels.NoticeOpen)
			{
				array3[j] = LayOutOpen(noticeEntry, list2.Width, list2.Height);
			}
			float num3 = array3[j]?.Height ?? 44f;
			array[j] = num;
			array2[j] = EaseNoticeHeight(noticeEntry, num3);
			float num4 = StackPeek(list[j].Item2);
			_noticePeeks.Add(num4);
			num += array2[j] + num4 + 7f;
			num2 += num3 + num4 + 7f;
		}
		if (_noticeHeights.Count > list.Count * 2)
		{
			ForgetGoneNotices();
		}
		float content = num - 7f;
		NoticeExtent = (Content: num2 - 7f, Viewport: list2.Height);
		// The card fits the list and the foot row; a longer list scrolls under a fade.
		FitTo(island, list2.Top + (num2 - 7f) + 38f - 16f + 2f);
		bool flag = PressedHit.Kind == IslandHit.NoticeScrollbar;
		float num5 = ListScroll.Clamp(panels.NoticesScroll, content, list2.Height);
		float num6 = (flag ? (_noticeOffset = num5) : EaseStrip(ref _noticeOffset, num5));
		bool flag2 = ListScroll.Overflows(content, list2.Height);
		SKPoint? layoutPointer = LayoutPointer;
		SKRect sKRect = new SKRect(list2.Left - 4f, list2.Top - 2f, list2.Right + 4f, list2.Bottom + 3f);
		canvas.Save();
		canvas.ClipRect(sKRect);
		if (flag2)
		{
			canvas.SaveLayer(sKRect, null);
		}
		for (int k = 0; k < list.Count; k++)
		{
			float num7 = list2.Top + array[k] - num6;
			if (!(num7 > sKRect.Bottom) && !(num7 + array2[k] + 8f < sKRect.Top))
			{
				SKRect row = SKRect.Create(list2.Left, num7, list2.Width, array2[k]);
				var (index, more) = list[k];
				DrawNoticeCard(canvas, row, list2, panels.Notices[index], index, more, alpha, layoutPointer, array3[k]);
			}
		}
		if (flag2)
		{
			FadeListEdges(canvas, sKRect, num6 > 1f, num6 < ListScroll.Max(content, list2.Height) - 1f);
			canvas.Restore();
		}
		canvas.Restore();
		_noticeTrack = SKRect.Empty;
		if (flag2)
		{
			DrawNoticeScrollbar(canvas, list2, num6, content, alpha, layoutPointer, flag);
		}
		int num8 = panels.Notices.Count((NoticeEntry n) => n.At > _noticesSeenBefore);
		(int First, int Last) tuple2 = ListScroll.Shown(array, array2, num6, list2.Height);
		int item = tuple2.First;
		int item2 = tuple2.Last;
		// No "scroll for more": the fade and the scrollbar say it. The count on the left, a quiet
		// "Clear all" on the right.
		_ = item;
		_ = item2;
		string note = ((panels.Notices.Count != 1) ? ((num8 > 0) ? Loc.T("{0} notices · {1} new", panels.Notices.Count, num8) : Loc.T("{0} notices", panels.Notices.Count)) : ((num8 > 0) ? Loc.T("1 notice · 1 new") : Loc.T("1 notice")));
		float footCy = island.Bottom - 22f;
		string clear = Loc.T("Clear all");
		float clearLeft = DrawQuietButtonRight(canvas, area.Right + 6f, footCy, clear, IslandHit.NoticeClear, alpha, layoutPointer);
		_text.Color = Secondary(128, alpha);
		Text(canvas, Ellipsize(note, _clockFont, clearLeft - 8f - area.Left), area.Left + 2f, footCy + 4f, SKTextAlign.Left, _clockFont, _text);
	}

	private float DrawQuietButtonRight(SKCanvas canvas, float right, float cy, string label, IslandHit hit, float alpha, SKPoint? pointer)
	{
		float left = right - (Measure(_clockFont, label) + 20f);
		DrawQuietButton(canvas, left, cy, label, null, on: false, hit, alpha, pointer);
		return left;
	}

	private static float StackPeek(int more)
	{
		if (more <= 1)
		{
			if (more <= 0)
			{
				return 0f;
			}
			return 4f;
		}
		return 7f;
	}

	private static bool SameNotice(NoticeEntry a, NoticeEntry b)
	{
		if (a.Item.AppName == b.Item.AppName && a.Item.Title == b.Item.Title)
		{
			return a.Item.Title.Length > 0;
		}
		return false;
	}

	private float EaseNoticeHeight(NoticeEntry entry, float target)
	{
		if (!_noticeHeights.TryGetValue(entry, out var value) || ReduceMotion)
		{
			value = target;
		}
		value = Ease(value, target, 16f, _frameDt);
		if (MathF.Abs(value - target) > 0.25f)
		{
			Animating = true;
		}
		else
		{
			value = target;
		}
		_noticeHeights[entry] = value;
		return value;
	}

	private void ForgetGoneNotices()
	{
		HashSet<NoticeEntry> live = new HashSet<NoticeEntry>(_noticeCards, ReferenceEqualityComparer.Instance);
		NoticeEntry[] array = _noticeHeights.Keys.Where((NoticeEntry k) => !live.Contains(k)).ToArray();
		foreach (NoticeEntry key in array)
		{
			_noticeHeights.Remove(key);
		}
	}

	private OpenNotice LayOutOpen(NoticeEntry entry, float width, float viewport)
	{
		NotificationItem item = entry.Item;
		(float Title, float Body) tuple = NoticeTextWidths(entry, width);
		float item2 = tuple.Title;
		float item3 = tuple.Body;
		IReadOnlyList<string> readOnlyList = WrapLines(TitleOf(item), _subtitleFont, item2, 2);
		int num = Math.Clamp((int)((viewport - (18f + 16f * (float)(readOnlyList.Count - 1)) - 6f - 20f - 8f) / 15f), 1, 6);
		List<string> list = new List<string>(num);
		IReadOnlyList<string> bodyLines = item.BodyLines;
		bool flag = false;
		for (int i = 0; i < bodyLines.Count; i++)
		{
			if (list.Count == num)
			{
				flag = true;
				break;
			}
			list.AddRange(WrapLines(bodyLines[i], _clockFont, item3, num - list.Count));
		}
		if (flag)
		{
			if (!list[list.Count - 1].EndsWith('…'))
			{
				list[list.Count - 1] = Ellipsize(list[list.Count - 1] + "…", _clockFont, item3);
			}
		}
		float num2 = 18f + 16f * (float)(readOnlyList.Count - 1) + 15f * (float)list.Count;
		return new OpenNotice(readOnlyList, list, MathF.Max(44f, num2 + 6f + 20f + 8f));
	}

	private static string TitleOf(NotificationItem item)
	{
		if (item.Title.Length <= 0)
		{
			return item.AppName;
		}
		return item.Title;
	}

	private static string CollapsedBody(NotificationItem item)
	{
		string text = ((item.Lines == null) ? item.Body.Replace('\n', ' ') : item.Body);
		if (text.Length <= 0)
		{
			return item.AppName;
		}
		return text;
	}

	private (float Title, float Body) NoticeTextWidths(NoticeEntry entry, float width)
	{
		float num = width - 46f - 10f;
		return (Title: num - Measure(_monoFont, Age(entry.At)) - 10f, Body: num - 26f);
	}

	private void DrawNoticeCard(SKCanvas canvas, SKRect row, SKRect list, NoticeEntry entry, int index, int more, float alpha, SKPoint? pointer, OpenNotice? open)
	{
		byte alpha2 = (byte)(255f * alpha);
		SKRect rect = SKRect.Intersect(row, list);
		bool flag = !rect.IsEmpty && Over(pointer, rect);
		float num = HoverK(IslandHit.NoticeItem, flag, index);
		if (more > 0)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)(10f * alpha));
			canvas.DrawRoundRect(new SKRect(row.Left + 8f, row.Bottom - 8f, row.Right - 8f, row.Bottom + 4f), Round(10f), _fill);
			if (more > 1)
			{
				canvas.DrawRoundRect(new SKRect(row.Left + 16f, row.Bottom - 6f, row.Right - 16f, row.Bottom + 7f), Round(9f), _fill);
			}
		}
		_fill.Color = Theme.Pill.WithAlpha(alpha2);
		using SKRoundRect rect2 = new SKRoundRect(row, Round(14f));
		canvas.DrawRoundRect(rect2, _fill);
		_fill.Color = SKColors.White.WithAlpha((byte)((20f + 10f * num) * alpha));
		canvas.DrawRoundRect(rect2, _fill);
		if (!rect.IsEmpty)
		{
			AddHit(IslandHit.NoticeItem, rect, index);
		}
		canvas.Save();
		canvas.ClipRoundRect(rect2, SKClipOperation.Intersect, antialias: true);
		NotificationItem item = entry.Item;
		SKRect iconRect = SKRect.Create(row.Left + 8f, row.Top + 8f, 28f, 28f);
		DrawNoticeIcon(canvas, iconRect, item, alpha);
		if (CanOpen(entry) && !rect.IsEmpty)
		{
			DrawNoticeIconOpen(canvas, iconRect, list, index, alpha, pointer);
		}
		if (entry.At > _noticesSeenBefore)
		{
			_fill.Color = Theme.Pill.WithAlpha(alpha2);
			canvas.DrawCircle(iconRect.Right - 1f, iconRect.Top + 1f, 5.5f, _fill);
			_fill.Color = Accent.WithAlpha(alpha2);
			canvas.DrawCircle(iconRect.Right - 1f, iconRect.Top + 1f, 3.8f, _fill);
		}
		float num2 = row.Right - 10f;
		string text = Age(entry.At);
		_text.Color = Secondary(115, alpha);
		Text(canvas, text, num2, row.Top + 17f, SKTextAlign.Right, _monoFont, _text);
		float num3 = row.Left + 46f;
		var (maxWidth, num4) = NoticeTextWidths(entry, row.Width);
		if (open.HasValue)
		{
			OpenNotice valueOrDefault = open.GetValueOrDefault();
			DrawOpenNoticeText(canvas, row, num3, valueOrDefault, entry, index, alpha, pointer, list);
			goto IL_049e;
		}
		string text2 = TitleOf(item);
		string text3 = CollapsedBody(item);
		int num5;
		if (!(Ellipsize(text2, _subtitleFont, maxWidth) != text2))
		{
			num5 = ((Ellipsize(text3, _clockFont, num4) != text3) ? 1 : 0);
			if (num5 == 0)
			{
				goto IL_03bd;
			}
		}
		else
		{
			num5 = 1;
		}
		_noticeCut.Add(entry);
		num4 -= 14f;
		goto IL_03bd;
		IL_049e:
		canvas.Restore();
		if (more > 0 && !flag && !open.HasValue)
		{
			_text.Color = Accent.WithAlpha((byte)(230f * alpha));
			Text(canvas, $"+{more}", num2, row.Top + 32f, SKTextAlign.Right, _monoFont, _text);
		}
		else if (flag || num > 0.02f)
		{
			SKRect rect3 = SKRect.Create(num2 - 18f, row.Top + 21f, 18f, 18f);
			DrawCross(canvas, rect3.MidX, rect3.MidY, 2.6f, Paper.WithAlpha((byte)(176f * MathF.Max(num, 0.4f) * alpha)));
			SKRect rect4 = SKRect.Intersect(SKRect.Inflate(rect3, 3f, 3f), list);
			if (flag && !rect4.IsEmpty)
			{
				AddHit(IslandHit.NoticeRemove, rect4, index);
			}
		}
		return;
		IL_03bd:
		_text.Color = Paper.WithAlpha((byte)(240f * alpha));
		Text(canvas, Ellipsize(text2, _subtitleFont, maxWidth), num3, row.Top + 18f, SKTextAlign.Left, _subtitleFont, _text);
		_text.Color = Secondary(153, alpha);
		Text(canvas, Ellipsize(text3, _clockFont, num4), num3, row.Top + 33f, SKTextAlign.Left, _clockFont, _text);
		if (num5 != 0 && num > 0.02f)
		{
			Lucide.Draw(canvas, LucideIcon.ChevronDown, num3 + num4 + 8f, row.Top + 29f, 12f, Paper.WithAlpha((byte)(160f * num * alpha)));
		}
		goto IL_049e;
	}

	private static bool CanOpen(NoticeEntry entry)
	{
		if (entry.Action == null)
		{
			return entry.Item.Launch.CanOpen;
		}
		return true;
	}

	private void DrawNoticeIconOpen(SKCanvas canvas, SKRect iconRect, SKRect list, int index, float alpha, SKPoint? pointer)
	{
		SKRect rect = SKRect.Intersect(SKRect.Inflate(iconRect, 3f, 3f), list);
		float num = HoverK(IslandHit.NoticeIcon, !rect.IsEmpty && Over(pointer, rect), index);
		if (num > 0.02f)
		{
			float num2 = PressK(IslandHit.NoticeIcon, Pressed(IslandHit.NoticeIcon, pointer, rect, index), index);
			_fill.Color = SKColors.Black.WithAlpha((byte)((128f + 32f * num2) * num * alpha));
			canvas.DrawRoundRect(iconRect, Round(8f), _fill);
			Lucide.Draw(canvas, LucideIcon.ExternalLink, iconRect.MidX, iconRect.MidY, 14f - num2, Paper.WithAlpha((byte)(240f * num * alpha)));
		}
		if (!rect.IsEmpty)
		{
			AddHit(IslandHit.NoticeIcon, rect, index);
		}
	}

	private void DrawNoticeIcon(SKCanvas canvas, SKRect iconRect, NotificationItem item, float alpha)
	{
		byte alpha2 = (byte)(255f * alpha);
		SKImage icon = item.Icon;
		if (icon != null)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)(20f * alpha));
			canvas.DrawRoundRect(iconRect, Round(8f), _fill);
			canvas.Save();
			canvas.ClipRoundRect(SKRect.Inflate(iconRect, -3f, -3f), Round(6f), SKClipOperation.Intersect, antialias: true);
			canvas.DrawImage(icon, CoverFit(icon, SKRect.Inflate(iconRect, -3f, -3f)), ArtSampling, ImagePaint(SKColors.White.WithAlpha(alpha2)));
			canvas.Restore();
			return;
		}
		SKColor a = AppColours[(uint)StableHash(item.AppName) % (uint)AppColours.Length];
		using (SKShader shader = SKShader.CreateLinearGradient(new SKPoint(iconRect.Left, iconRect.Top), new SKPoint(iconRect.Right, iconRect.Bottom), new SKColor[2]
		{
			a.WithAlpha(alpha2),
			Mix(a, SKColors.Black, 0.35f).WithAlpha(alpha2)
		}, SKShaderTileMode.Clamp))
		{
			_fill.Color = SKColors.White;
			_fill.Shader = shader;
			canvas.DrawRoundRect(iconRect, Round(8f), _fill);
			_fill.Shader = null;
		}
		if (item.Glyph != 0)
		{
			DrawNoticeGlyph(canvas, item.Glyph, iconRect.MidX, iconRect.MidY, 15f, SKColors.White.WithAlpha(alpha2));
			return;
		}
		_text.Color = SKColors.White.WithAlpha(alpha2);
		Text(canvas, (item.AppName.Length > 0) ? item.AppName.Substring(0, 1).ToUpperInvariant() : "•", iconRect.MidX, iconRect.MidY + 5f, SKTextAlign.Center, _subtitleFont, _text);
	}

	private void DrawOpenNoticeText(SKCanvas canvas, SKRect row, float left, OpenNotice layout, NoticeEntry entry, int index, float alpha, SKPoint? pointer, SKRect list)
	{
		float num = row.Top + 18f;
		_text.Color = Paper.WithAlpha((byte)(240f * alpha));
		foreach (string item in layout.Title)
		{
			Text(canvas, item, left, num, SKTextAlign.Left, _subtitleFont, _text);
			num += 16f;
		}
		num += -1f;
		_text.Color = Secondary(184, alpha);
		foreach (string item2 in layout.Body)
		{
			Text(canvas, item2, left, num, SKTextAlign.Left, _clockFont, _text);
			num += 15f;
		}
		SKRect sKRect = SKRect.Create(left, row.Top + layout.Height - 8f - 20f, row.Right - 10f - left, 20f);
		bool flag = CanOpen(entry);
		float num2 = 0f;
		if (flag)
		{
			string text = Loc.T("Open");
			num2 = Measure(_clockFont, text) + 20f;
			SKRect sKRect2 = new SKRect(sKRect.Right - num2, sKRect.Top, sKRect.Right, sKRect.Bottom);
			SKRect rect = SKRect.Intersect(sKRect2, list);
			float num3 = HoverK(IslandHit.NoticeOpen, !rect.IsEmpty && Over(pointer, rect), index);
			float num4 = PressK(IslandHit.NoticeOpen, Pressed(IslandHit.NoticeOpen, pointer, sKRect2, index), index);
			canvas.Save();
			float num5 = 1f - 0.04f * num4;
			canvas.Scale(num5, num5, sKRect2.MidX, sKRect2.MidY);
			_fill.Color = Mix(Theme.Pill, SKColors.White, 0.16f + 0.08f * num3).WithAlpha((byte)(255f * alpha));
			canvas.DrawRoundRect(sKRect2, Round(sKRect2.Height / 2f), _fill);
			_text.Color = Paper.WithAlpha((byte)(255f * alpha));
			Text(canvas, text, sKRect2.MidX, sKRect2.MidY + 4f, SKTextAlign.Center, _clockFont, _text);
			canvas.Restore();
			if (!rect.IsEmpty)
			{
				AddHit(IslandHit.NoticeOpen, rect, index);
			}
		}
		Lucide.Draw(canvas, LucideIcon.ChevronUp, sKRect.Right - num2 - (flag ? 14f : 6f), sKRect.MidY, 12f, Paper.WithAlpha((byte)(128f * alpha)));
		_text.Color = Secondary(128, alpha);
		Text(canvas, Ellipsize(entry.Item.AppName, _clockFont, sKRect.Width - num2 - 30f), left, sKRect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
	}

	private void DrawNoticeScrollbar(SKCanvas canvas, SKRect list, float offset, float content, float alpha, SKPoint? pointer, bool dragging)
	{
		_noticeTrack = new SKRect(list.Right + 1f, list.Top + 4f, list.Right + 4f, list.Bottom - 14f);
		SKRect rect = new SKRect(list.Right - 3f, list.Top, list.Right + 9f, list.Bottom);
		float num = HoverK(IslandHit.NoticeScrollbar, dragging || Over(pointer, rect));
		ScrollThumb scrollThumb = ListScroll.Thumb(offset, content, list.Height, _noticeTrack.Height, 18f);
		float num2 = 3f + 2f * num;
		float x = _noticeTrack.MidX - num2 / 2f;
		if (num > 0.01f)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)(18f * num * alpha));
			canvas.DrawRoundRect(SKRect.Create(x, _noticeTrack.Top, num2, _noticeTrack.Height), num2 / 2f, _fill);
		}
		_fill.Color = Paper.WithAlpha((byte)((69f + 85f * num) * alpha));
		canvas.DrawRoundRect(SKRect.Create(x, _noticeTrack.Top + scrollThumb.Start, num2, scrollThumb.Length), num2 / 2f, _fill);
		AddHit(IslandHit.NoticeScrollbar, rect);
	}

	public bool NoticeIsCut(NoticeEntry entry)
	{
		return _noticeCut.Contains(entry);
	}

	public float? NoticeRevealFor(NoticeEntry open, float offset)
	{
		float item = NoticeExtent.Viewport;
		float num = 0f;
		float num2 = -1f;
		float bottom = 0f;
		for (int i = 0; i < _noticeCards.Count; i++)
		{
			NoticeEntry noticeEntry = _noticeCards[i];
			float num3 = (((object)noticeEntry == open) ? LayOutOpen(noticeEntry, _noticeWidth, item).Height : 44f);
			float num4 = ((i < _noticePeeks.Count) ? _noticePeeks[i] : 0f);
			if ((object)noticeEntry == open)
			{
				float num5 = num;
				bottom = num + num3 + num4;
				num2 = num5;
			}
			num += num3 + num4 + 7f;
		}
		if (!(num2 < 0f))
		{
			return ListScroll.Reveal(offset, num2, bottom, num - 7f, item);
		}
		return null;
	}

	public float NoticeScrollDrag(float pressY, float y, float startOffset)
	{
		(float Content, float Viewport) noticeExtent = NoticeExtent;
		float item = noticeExtent.Content;
		float item2 = noticeExtent.Viewport;
		float travel = Unzoom(0f, y).Y - Unzoom(0f, pressY).Y;
		return ListScroll.Drag(startOffset, travel, item, item2, _noticeTrack.Height, 18f);
	}

	public float NoticeScrollPage(float y, float offset)
	{
		var (content, viewport) = NoticeExtent;
		if (_noticeTrack.IsEmpty)
		{
			return offset;
		}
		float num = Unzoom(0f, y).Y - _noticeTrack.Top;
		ScrollThumb scrollThumb = ListScroll.Thumb(offset, content, viewport, _noticeTrack.Height, 18f);
		if (num < scrollThumb.Start)
		{
			return ListScroll.Page(offset, towardEnd: false, content, viewport);
		}
		if (num > scrollThumb.Start + scrollThumb.Length)
		{
			return ListScroll.Page(offset, towardEnd: true, content, viewport);
		}
		return ListScroll.Clamp(offset, content, viewport);
	}

	private static int StableHash(string text)
	{
		int num = 17;
		foreach (char c in text)
		{
			num = num * 31 + c;
		}
		return num;
	}

	private static SKColor Mix(SKColor a, SKColor b, float k)
	{
		return new SKColor((byte)((float)(int)a.Red + (float)(b.Red - a.Red) * k), (byte)((float)(int)a.Green + (float)(b.Green - a.Green) * k), (byte)((float)(int)a.Blue + (float)(b.Blue - a.Blue) * k), a.Alpha);
	}

	private void DrawCross(SKCanvas canvas, float cx, float cy, float r, SKColor color)
	{
		Lucide.Draw(canvas, LucideIcon.X, cx, cy, r * 3.6f, color);
	}

	private static string Age(DateTimeOffset at)
	{
		TimeSpan timeSpan = DateTimeOffset.Now - at;
		if (timeSpan.TotalMinutes < 1.0)
		{
			return Loc.T("now");
		}
		if (!(timeSpan.TotalHours < 1.0))
		{
			if (!(timeSpan.TotalDays < 1.0))
			{
				return Loc.T("{0}d", (int)timeSpan.TotalDays);
			}
			return Loc.T("{0}h", (int)timeSpan.TotalHours);
		}
		return Loc.T("{0}m", (int)timeSpan.TotalMinutes);
	}

	private void DrawTimerRing(SKCanvas canvas, float cx, float cy, float r, float progress, float alpha, bool isBreak)
	{
		_stroke.StrokeWidth = 3f;
		_stroke.Color = TrackColor.WithAlpha((byte)(51f * alpha));
		canvas.DrawCircle(cx, cy, r, _stroke);
		if (progress > 0.001f)
		{
			_stroke.Color = (isBreak ? ChargeGreen : Accent).WithAlpha((byte)(255f * alpha));
			canvas.DrawArc(SKRect.Create(cx - r, cy - r, r * 2f, r * 2f), -90f, 360f * Math.Clamp(progress, 0f, 1f), useCenter: false, _stroke);
		}
	}

	private void DrawMiniBar(SKCanvas canvas, float left, float right, float cy, float level, float alpha, bool unavailable)
	{
		SKRect rect = new SKRect(left, cy - 2f, right, cy + 2f);
		_fill.Color = TrackColor.WithAlpha((byte)(51f * alpha));
		canvas.DrawRoundRect(rect, 2f, _fill);
		if (!unavailable && !(level <= 0.005f))
		{
			SKColor sKColor = ((level > 0.9f) ? DangerRed : ((level > 0.7f) ? WarnAmber : Accent));
			_fill.Color = sKColor.WithAlpha((byte)(255f * alpha));
			canvas.DrawRoundRect(new SKRect(left, rect.Top, left + rect.Width * Math.Clamp(level, 0f, 1f), rect.Bottom), 2f, _fill);
		}
	}

	private void DrawTimerPill(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		PomodoroTimer timer = panels.Timer;
		float num = island.Left + 18f;
		DrawTimerRing(canvas, num, island.MidY, 9f, timer.Progress(panels.TimerNow), alpha, timer.Phase == TimerPhase.Break);
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, PomodoroTimer.Format(timer.Remaining(panels.TimerNow)), num + 18f, island.MidY + 5f, SKTextAlign.Left, _monoFont, _text);
		_text.Color = Secondary(153, alpha);
		Text(canvas, timer.IsPaused ? Loc.T("paused") : ((timer.Phase == TimerPhase.Break) ? Loc.T("break") : Loc.T("focus")), island.Right - 14f, island.MidY + 4f, SKTextAlign.Right, _clockFont, _text);
	}

	private void DrawTimerReadout(SKCanvas canvas, float right, float cy, float alpha, PanelContent panels, bool compact)
	{
		PomodoroTimer timer = panels.Timer;
		string text = PomodoroTimer.Format(timer.Remaining(panels.TimerNow));
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, text, right - 2f, cy + 4f, SKTextAlign.Right, _monoFont, _text);
		float num = Measure(_monoFont, text);
		DrawTimerRing(canvas, right - num - 12f, cy, 7f, timer.Progress(panels.TimerNow), alpha, timer.Phase == TimerPhase.Break);
	}

	private float TimerReadoutWidth(PanelContent panels)
	{
		return 2f + Measure(_monoFont, PomodoroTimer.Format(panels.Timer.Remaining(panels.TimerNow))) + 12f + 7f;
	}

	private float StripLabelWidth(string label)
	{
		return Measure(_clockFont, label) + 4f;
	}

	private float StripSlot(OverlayItem item, bool cpuTemperature, bool gpuTemperature)
	{
		string text = " · " + Temperatures.Format(100.0, TemperatureInFahrenheit);
		return item switch
		{
			OverlayItem.Fps => StripLabelWidth("FPS") + Measure(_monoFont, "999"), 
			OverlayItem.Cpu => StripLabelWidth("CPU") + Measure(_monoFont, cpuTemperature ? ("100%" + text) : "100%"), 
			OverlayItem.Gpu => StripLabelWidth("GPU") + Measure(_monoFont, gpuTemperature ? ("100%" + text) : "100%"), 
			OverlayItem.Ram => StripLabelWidth("RAM") + Measure(_monoFont, "100%"), 
			OverlayItem.Network => StripLabelWidth("↓") + Measure(_monoFont, Rate(104857600.0, NetworkInBits)), 
			OverlayItem.Upload => StripLabelWidth("↑") + Measure(_monoFont, Rate(104857600.0, NetworkInBits)), 
			OverlayItem.Clock => MathF.Max(Measure(_monoFont, ClockFormat.Time(ClockMorning)), Measure(_monoFont, ClockFormat.Time(ClockEvening))), 
			_ => 0f, 
		};
	}

	private float StripItemWidth(OverlayItem item, bool bar, PanelContent panels, StatsSnapshot stats, DateTimeOffset now)
	{
		if (item == OverlayItem.Clock)
		{
			return Measure(_monoFont, ClockFormat.Time(now));
		}
		var (label, value, _) = StripReading(item, panels, stats);
		return StripLabelWidth(label) + (bar ? 30f : 0f) + Measure(_monoFont, value);
	}

	private (string Label, string Value, float? Level) StripReading(OverlayItem item, PanelContent panels, StatsSnapshot stats)
	{
		bool flag = !stats.Equals(StatsSnapshot.Empty);
		switch (item)
		{
		case OverlayItem.Fps:
		{
			float? fps = panels.Fps;
			object item2;
			if (fps.HasValue)
			{
				float valueOrDefault = fps.GetValueOrDefault();
				item2 = $"{valueOrDefault:0}";
			}
			else
			{
				item2 = "–";
			}
			return (Label: "FPS", Value: (string)item2, Level: null);
		}
		case OverlayItem.Cpu:
			return (Label: "CPU", Value: flag ? WithTemperature(stats.Cpu, stats.CpuTemp) : "–", Level: flag ? new float?(stats.Cpu) : ((float?)null));
		case OverlayItem.Gpu:
		{
			float? fps = stats.Gpu;
			object item3;
			if (fps.HasValue)
			{
				float valueOrDefault2 = fps.GetValueOrDefault();
				item3 = WithTemperature(valueOrDefault2, stats.GpuTemp);
			}
			else
			{
				item3 = "–";
			}
			return (Label: "GPU", Value: (string)item3, Level: stats.Gpu);
		}
		case OverlayItem.Ram:
			return (Label: "RAM", Value: flag ? $"{stats.Memory:0}%" : "–", Level: flag ? new float?(stats.Memory) : ((float?)null));
		case OverlayItem.Network:
			return (Label: "↓", Value: flag ? Rate(stats.DownBytesPerSec, NetworkInBits) : "–", Level: null);
		case OverlayItem.Upload:
			return (Label: "↑", Value: flag ? Rate(stats.UpBytesPerSec, NetworkInBits) : "–", Level: null);
		default:
			return (Label: "", Value: "", Level: null);
		}
		string WithTemperature(float load, float? celsius)
		{
			if (!celsius.HasValue)
			{
				return $"{load:0}%";
			}
			float valueOrDefault3 = celsius.GetValueOrDefault();
			return $"{load:0}% · {Temperatures.Format(valueOrDefault3, TemperatureInFahrenheit)}";
		}
	}

	private void DrawOverlay(SKCanvas canvas, SKRect island, IslandModel model, PanelContent panels, DateTimeOffset now, float room)
	{
		float num = 1f - model.HudProgress;
		if (num <= 0.001f)
		{
			return;
		}
		StatsSnapshot stats = panels.Stats;
		if (!stats.Equals(StatsSnapshot.Empty) && !stats.Equals(_stripLastReading))
		{
			_stripLastReading = stats;
			StripTemperatures.Observe(stats.CpuTemp.HasValue, stats.GpuTemp.HasValue);
		}
		StripPlan stripPlan = OverlayLayout.Plan(panels.OverlayItems, StripBars, (OverlayItem item) => StripSlot(item, cpuTemperature: true, gpuTemperature: true), room);
		bool cpu = StripTemperatures.Cpu;
		bool gpu = StripTemperatures.Gpu;
		bool gpuTemperature = gpu;
		bool cpuTemperature = cpu;
		float num2 = OverlayLayout.Width(stripPlan.Items, stripPlan.Bars, Slot);
		OverlayPlan = stripPlan with
		{
			Width = num2
		};
		OverlayNeededWidth = num2;
		if (!OverlayLayout.ShowsAnything(stripPlan.Items))
		{
			return;
		}
		float num3 = Side switch
		{
			IslandSide.Left => island.Left, 
			IslandSide.Right => island.Right - num2, 
			_ => island.MidX - num2 / 2f, 
		};
		float midY = island.MidY;
		// Items sit at their real widths with equal 16-dip gaps, the row centred in the strip (the strip
		// itself keeps its steady, widest-case width).
		OverlayItem[] order = OverlayLayout.Order;
		float total = 0f;
		int shown = 0;
		foreach (OverlayItem overlayItem in order)
		{
			if (stripPlan.Items.HasFlag(overlayItem))
			{
				total += StripItemWidth(overlayItem, stripPlan.Bars && OverlayLayout.HasBar(overlayItem), panels, stats, now);
				shown++;
			}
		}
		total += 16f * (float)Math.Max(0, shown - 1);
		float num4 = Side switch
		{
			IslandSide.Left => num3 + 14f,
			IslandSide.Right => num3 + num2 - 14f - total,
			_ => island.MidX - total / 2f,
		};
		canvas.Save();
		canvas.ClipRect(_clearSurface ? SKRect.Inflate(island, 4f, 4f) : island);
		if (_clearSurface)
		{
			_text.ImageFilter = StripShadow;
		}
		byte level = (byte)(_clearSurface ? 208 : 153);
		foreach (OverlayItem overlayItem in order)
		{
			if (!stripPlan.Items.HasFlag(overlayItem))
			{
				continue;
			}
			bool flag = stripPlan.Bars && OverlayLayout.HasBar(overlayItem);
			float num5 = num4 + StripItemWidth(overlayItem, flag, panels, stats, now);
			if (overlayItem == OverlayItem.Clock)
			{
				_text.Color = Paper.WithAlpha((byte)(240f * num));
				Text(canvas, ClockFormat.Time(now), num4, midY + 4f, SKTextAlign.Left, _monoFont, _text);
			}
			else
			{
				var (text, text2, num6) = StripReading(overlayItem, panels, stats);
				_text.Color = Secondary(level, num);
				Text(canvas, text, num4, midY + 4f, SKTextAlign.Left, _clockFont, _text);
				num4 += StripLabelWidth(text);
				if (flag)
				{
					DrawMiniBar(canvas, num4, num4 + 30f - 4f, midY, num6.GetValueOrDefault() / 100f, num, !num6.HasValue);
					num4 += 30f;
				}
				_text.Color = Paper.WithAlpha((byte)(240f * num));
				Text(canvas, text2, num4, midY + 4f, SKTextAlign.Left, _monoFont, _text);
			}
			num4 = num5 + 16f;
		}
		_text.ImageFilter = null;
		canvas.Restore();
		float Slot(OverlayItem item)
		{
			return StripSlot(item, cpuTemperature, gpuTemperature);
		}
	}

	private static PetSprites SpritesOf(PetKind kind)
	{
		return kind switch
		{
			PetKind.Dog => Dog, 
			PetKind.Bunny => Bunny, 
			_ => Cat, 
		};
	}

	private void DrawPet(SKCanvas canvas, SKRect island, IdleShow idle, float alpha)
	{
		float num = 28f;
		float floor = island.Bottom - 5f;
		float num2 = island.Height / 2f;
		float num3 = Math.Max(0f, island.Width - num2 * 2f - num);
		float left = island.Left + num2 + num3 * idle.Pose.X;
		DrawPetAt(canvas, left, floor, idle.Pet, idle.Pose, alpha);
	}

	private void DrawPetUpright(SKCanvas canvas, SKRect island, IdleShow idle, float alpha)
	{
		PetPose pose = idle.Pose with
		{
			FacingRight = (Side == IslandSide.Left),
			Action = ((idle.Pose.Action != PetAction.Walk) ? idle.Pose.Action : PetAction.Sit)
		};
		DrawPetAt(canvas, island.MidX - 14f, island.MidY + 10f, idle.Pet, pose, alpha);
	}

	private void DrawPetAt(SKCanvas canvas, float left, float floor, PetKind kind, PetPose pose, float alpha)
	{
		PetSprites petSprites = SpritesOf(kind);
		int lift = 0;
		string[] array = pose.Action switch
		{
			PetAction.Walk => (kind != PetKind.Bunny) ? ((pose.Visual % 2 == 0) ? petSprites.StepA : petSprites.StepB) : HopSprite(petSprites, pose.Visual, out lift), 
			PetAction.Sleep => petSprites.Sleep, 
			_ => (pose.Visual == 1) ? petSprites.Blink : petSprites.Sit, 
		};
		float scaleX = canvas.TotalMatrix.ScaleX;
		float num = MathF.Max(1f, MathF.Round(2f * scaleX)) / scaleX;
		float num2 = MathF.Round(left * scaleX) / scaleX;
		float num3 = MathF.Round((floor - (float)(10 + lift) * num) * scaleX) / scaleX;
		_fill.Color = Paper.WithAlpha((byte)(240f * alpha));
		bool isAntialias = _fill.IsAntialias;
		_fill.IsAntialias = false;
		try
		{
			for (int i = 0; i < 10; i++)
			{
				string text = array[i];
				for (int j = 0; j < 14; j++)
				{
					if (text[pose.FacingRight ? j : (13 - j)] == '#')
					{
						canvas.DrawRect(num2 + (float)j * num, num3 + (float)i * num, num, num, _fill);
					}
				}
			}
			if (pose.Action == PetAction.Sleep)
			{
				DrawSleepZs(canvas, num2, num3, num, pose, alpha);
			}
		}
		finally
		{
			_fill.IsAntialias = isAntialias;
		}
	}

	private static string[] HopSprite(PetSprites sprites, int step, out int lift)
	{
		lift = HopHeights[step % HopHeights.Length];
		if (lift <= 0)
		{
			return sprites.StepA;
		}
		return sprites.StepB;
	}

	private void DrawSleepZs(SKCanvas canvas, float x0, float y0, float pixel, PetPose pose, float alpha)
	{
		int num = ((!pose.FacingRight) ? 1 : 12);
		float num2 = x0 + (float)num * pixel;
		float num3 = pixel * 0.5f;
		for (int i = 0; i < 2; i++)
		{
			int num4 = (pose.Visual + i * 2) % 3;
			_fill.Color = Paper.WithAlpha((byte)((float)(208 - num4 * 64) * alpha));
			float num5 = num2 + (float)((pose.FacingRight ? 1 : (-1)) * (i * 3 + num4)) * num3;
			float num6 = y0 + 2f * pixel - (float)num4 * pixel - (float)(i * 3) * num3;
			canvas.DrawRect(num5, num6, num3 * 3f, num3, _fill);
			canvas.DrawRect(num5 + num3, num6 + num3, num3, num3, _fill);
			canvas.DrawRect(num5, num6 + num3 * 2f, num3 * 3f, num3, _fill);
		}
	}

	private void DrawRemindersDial(SKCanvas canvas, float cx, float cy, float alpha, RemindersState reminders)
	{
		byte alpha2 = (byte)(255f * alpha);
		_fill.Color = Theme.Pill.WithAlpha(alpha2);
		canvas.DrawCircle(cx, cy, 21f, _fill);
		_fill.Color = TileColor.WithAlpha((byte)(31f * alpha));
		canvas.DrawCircle(cx, cy, 19.5f, _fill);
		_stroke.StrokeWidth = 1.2f;
		_stroke.Color = ((reminders.Items.Count > 0) ? Accent : Paper).WithAlpha((byte)((float)((reminders.Items.Count > 0) ? 204 : 51) * alpha));
		canvas.DrawCircle(cx, cy, 19.5f, _stroke);
		if (reminders.Items.Count == 0)
		{
			DrawBell(canvas, cx, cy, alpha);
		}
		else
		{
			TimeSpan left = reminders.Items[0].Due - reminders.Now;
			_text.Color = Paper.WithAlpha(alpha2);
			Text(canvas, ReminderList.Countdown(left), cx, cy + 4f, SKTextAlign.Center, _clockFont, _text);
			if (reminders.Items.Count > 1)
			{
				_text.Color = Secondary(204, alpha);
				Text(canvas, $"+{reminders.Items.Count - 1}", cx, cy + 15f, SKTextAlign.Center, _subtitleFont, _text);
			}
		}
		AddHit(IslandHit.RemindersOpen, SKRect.Create(cx - 21f, cy - 21f, 42f, 42f));
	}

	private void DrawRemindersBell(SKCanvas canvas, SKRect island, float alpha, RemindersState reminders, SKPoint? pointer)
	{
		float cy = island.Top + _m.TabsTop + _m.TabSize / 2f;
		string label = ((reminders.Items.Count > 0) ? ReminderList.Countdown(reminders.Items[0].Due - reminders.Now) : "");
		float width = 28f + ((label.Length > 0) ? (Measure(_monoFont, label) + 6f) : 0f);
		SKRect rect = SKRect.Create(island.Right - 16f - width, cy - 11f, width, 22f);
		if (_tabsRight > rect.Left - 4f)
		{
			return;
		}
		float hover = HoverK(IslandHit.RemindersOpen, Over(pointer, rect));
		DrawHoverSquare(canvas, rect, 11f, hover * 0.5f, alpha);
		bool any = reminders.Items.Count > 0;
		Lucide.Draw(canvas, LucideIcon.Bell, rect.Left + 14f, cy, 14f, (any ? Accent : Paper).WithAlpha((byte)((any ? 255f : (150f + 90f * hover)) * alpha)));
		if (label.Length > 0)
		{
			_text.Color = Paper.WithAlpha((byte)(220f * alpha));
			Text(canvas, label, rect.Left + 25f, cy + 4f, SKTextAlign.Left, _monoFont, _text);
		}
		AddHit(IslandHit.RemindersOpen, rect);
	}

	private void DrawBell(SKCanvas canvas, float cx, float cy, float alpha)
	{
		Lucide.Draw(canvas, LucideIcon.Bell, cx, cy, 15f, Paper.WithAlpha((byte)(204f * alpha)));
	}

	private void DrawRemindersPanel(SKCanvas canvas, SKRect island, SKRect area, float alpha, RemindersState reminders)
	{
		byte alpha2 = (byte)(255f * alpha);
		_text.Color = Paper.WithAlpha(alpha2);
		Text(canvas, Loc.T("Reminders"), area.Left, area.Top + 12f, SKTextAlign.Left, _titleFont, _text);
		string text = Loc.T("Close");
		float num = Measure(_clockFont, text);
		_text.Color = Secondary(153, alpha);
		Text(canvas, text, area.Right, area.Top + 12f, SKTextAlign.Right, _clockFont, _text);
		AddHit(IslandHit.RemindersClose, SKRect.Create(area.Right - num - 10f, area.Top, num + 20f, 20f));
		float num2 = area.Top + 22f;
		float num3 = island.Bottom - 22f - 4f;
		int num4 = (int)((num3 - 6f - num2) / 24f);
		if (reminders.Items.Count == 0)
		{
			_text.Color = Secondary(153, alpha);
			Text(canvas, Loc.T("Nothing to remember yet."), area.MidX, num2 + 30f, SKTextAlign.Center, _subtitleFont, _text);
		}
		for (int i = 0; i < reminders.Items.Count && i < num4; i++)
		{
			Reminder reminder = reminders.Items[i];
			SKRect rect = SKRect.Create(area.Left, num2 + (float)i * 24f, area.Width, 21f);
			_fill.Color = TileColor.WithAlpha((byte)(20f * alpha));
			canvas.DrawRoundRect(rect, Round(8f), _fill);
			string text2 = Due(reminder.Due, reminders.Now);
			float num5 = Measure(_clockFont, text2);
			_text.Color = ((reminder.Due - reminders.Now < TimeSpan.FromMinutes(15L)) ? Accent : Paper).WithAlpha(alpha2);
			Text(canvas, text2, rect.Left + 10f, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
			bool flag = reminder.Repeat != ReminderRepeat.None;
			if (flag)
			{
				Lucide.Draw(canvas, LucideIcon.Refresh, rect.Left + num5 + 19f, rect.MidY, 10f, Secondary(160, alpha));
			}
			float num6 = rect.Left + num5 + (flag ? 31f : 18f);
			_text.Color = Paper.WithAlpha((byte)(230f * alpha));
			Text(canvas, Ellipsize(reminder.Text, _clockFont, rect.Right - 34f - num6), num6, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
			SKPoint sKPoint = new SKPoint(rect.Right - 16f, rect.MidY);
			_stroke.StrokeWidth = 1.6f;
			_stroke.Color = Paper.WithAlpha((byte)(180f * alpha));
			canvas.DrawLine(sKPoint.X - 4f, sKPoint.Y, sKPoint.X - 1f, sKPoint.Y + 3.2f, _stroke);
			canvas.DrawLine(sKPoint.X - 1f, sKPoint.Y + 3.2f, sKPoint.X + 4.5f, sKPoint.Y - 3.5f, _stroke);
			AddHit(IslandHit.ReminderDone, SKRect.Create(rect.Right - 30f, rect.Top, 30f, rect.Height), i);
		}
		string text3 = Loc.T("New reminder");
		SKRect rect2 = SKRect.Create(area.Left, num3, Measure(_clockFont, text3) + 26f, 22f);
		_fill.Color = Accent.WithAlpha((byte)(255f * alpha));
		canvas.DrawRoundRect(rect2, Round(11f), _fill);
		_text.Color = Theme.OnAccent.WithAlpha((byte)(255f * alpha));
		Text(canvas, text3, rect2.MidX, rect2.MidY + 4f, SKTextAlign.Center, _clockFont, _text);
		AddHit(IslandHit.ReminderNew, rect2);
		float x = rect2.Right + 6f;
		for (int j = 0; j < ReminderPresets.Count; j++)
		{
			string text4 = ReminderPresets[j] switch
			{
				15 => Loc.T("+15 min"), 
				60 => Loc.T("+1 hour"), 
				_ => Loc.T("Tomorrow"), 
			};
			float width = Measure(_clockFont, text4) + 20f;
			if (!(x + width > area.Right))
			{
				// Quiet text buttons next to the one filled "New reminder", not a row of chips.
				x = DrawQuietButton(canvas, x, num3 + 11f, text4, null, on: false, IslandHit.ReminderAdd, alpha, LayoutPointer, j) + 2f;
				continue;
			}
			break;
		}
	}

	private void DrawReminderCard(SKCanvas canvas, SKRect island, float alpha, HudContent hud)
	{
		// Title alone on the first line at the card's full width; the detail, the quiet snooze and the one
		// filled button ("Done") share the second line.
		byte alpha2 = (byte)(255f * alpha);
		SKPoint? layoutPointer = LayoutPointer;
		SKRect rect = SKRect.Create(island.Left + 16f, island.Top + 16f, 36f, 36f);
		_fill.Color = SKColors.White.WithAlpha((byte)(20f * alpha));
		canvas.DrawRoundRect(rect, Round(10f), _fill);
		Lucide.Draw(canvas, LucideIcon.Bell, rect.MidX, rect.MidY, 18f, Accent.WithAlpha(alpha2));
		float num = rect.Right + 12f;
		_text.Color = Paper.WithAlpha(alpha2);
		Text(canvas, Ellipsize(hud.Message, _titleFont, island.Right - 16f - num), num, island.Top + 31f, SKTextAlign.Left, _titleFont, _text);
		float cy = island.Top + 60f;
		SKRect sKRect = DrawReminderButton(canvas, Loc.T("Done"), island.Right - 16f, cy, IslandHit.ReminderDismiss, primary: true, alpha, layoutPointer);
		SKRect sKRect2 = DrawReminderButton(canvas, Loc.T("Snooze 10 min"), sKRect.Left - 4f, cy, IslandHit.ReminderSnooze, primary: false, alpha, layoutPointer);
		_text.Color = Secondary(153, alpha);
		Text(canvas, Ellipsize((ReminderDetail.Length > 0) ? ReminderDetail : Loc.T("Reminder"), _subtitleFont, MathF.Max(0f, sKRect2.Left - 12f - num)), num, cy + 5f, SKTextAlign.Left, _subtitleFont, _text);
	}

	private SKRect DrawReminderButton(SKCanvas canvas, string label, float right, float cy, IslandHit hit, bool primary, float alpha, SKPoint? pointer)
	{
		float num = Measure(_clockFont, label) + (primary ? 28f : 20f);
		SKRect sKRect = SKRect.Create(right - num, cy - 13f, num, 26f);
		float num2 = HoverK(hit, Over(pointer, sKRect));
		if (primary)
		{
			_fill.Color = Accent.WithAlpha((byte)((230f + 25f * num2) * alpha));
			canvas.DrawRoundRect(sKRect, Round(sKRect.Height / 2f), _fill);
		}
		else
		{
			DrawHoverSquare(canvas, sKRect, sKRect.Height / 2f, num2 * 0.5f, alpha);
		}
		_text.Color = (primary ? Theme.OnAccent.WithAlpha((byte)(255f * alpha)) : Paper.WithAlpha((byte)((190f + 65f * num2) * alpha)));
		Text(canvas, label, sKRect.MidX, sKRect.MidY + 4f, SKTextAlign.Center, _clockFont, _text);
		AddHit(hit, SKRect.Inflate(sKRect, 2f, 6f));
		return sKRect;
	}

	private static string Due(DateTimeOffset due, DateTimeOffset now)
	{
		TimeSpan timeSpan = due - now;
		if (timeSpan < TimeSpan.FromHours(1))
		{
			return ReminderList.Countdown(timeSpan);
		}
		return ClockFormat.When(due.ToLocalTime(), now.ToLocalTime());
	}

	private float EaseStrip(ref float offset, float target)
	{
		if (float.IsNaN(offset) || ReduceMotion)
		{
			offset = target;
		}
		offset = Ease(offset, target, 14f, _frameDt);
		if (Unsettled(offset, target))
		{
			Animating = true;
		}
		else
		{
			offset = target;
		}
		return offset;
	}

	private void DrawStripArrows(SKCanvas canvas, SKRect strip, bool back, bool on, float alpha, SKPoint? pointer)
	{
		if (back)
		{
			DrawStripArrow(canvas, new SKPoint(strip.Left + 12f, strip.MidY), LucideIcon.ChevronLeft, IslandHit.StripPrevious, alpha, pointer);
		}
		if (on)
		{
			DrawStripArrow(canvas, new SKPoint(strip.Right - 12f, strip.MidY), LucideIcon.ChevronRight, IslandHit.StripNext, alpha, pointer);
		}
	}

	private void DrawStripArrow(SKCanvas canvas, SKPoint centre, LucideIcon icon, IslandHit hit, float alpha, SKPoint? pointer)
	{
		SKRect rect = SKRect.Create(centre.X - 13f - 4f, centre.Y - 13f - 4f, 34f, 34f);
		float num = HoverK(hit, Over(pointer, rect));
		float num2 = PressK(hit, Pressed(hit, pointer, rect));
		float num3 = 13f * (1f + 0.12f * num - 0.1f * num2);
		DrawSoftShadow(canvas, SKRect.Create(centre.X - num3, centre.Y - num3, num3 * 2f, num3 * 2f), num3, alpha, 0f);
		_fill.Color = Mix(Theme.Pill, SKColors.White, 0.1f + 0.08f * num).WithAlpha((byte)(242f * alpha));
		canvas.DrawCircle(centre, num3, _fill);
		_stroke.StrokeWidth = 1f;
		_stroke.Color = SKColors.White.WithAlpha((byte)((48f + 48f * num) * alpha));
		canvas.DrawCircle(centre, num3 - 0.5f, _stroke);
		Lucide.Draw(canvas, icon, centre.X, centre.Y, 15f, Paper.WithAlpha((byte)(255f * alpha)));
		AddHit(hit, rect);
	}

	private void FadeStripEdges(SKCanvas canvas, SKRect strip, bool left, bool right)
	{
		if (!left && !right)
		{
			return;
		}
		_colors4[0] = (left ? SKColors.Transparent : SKColors.Black);
		_colors4[1] = SKColors.Black;
		_colors4[2] = SKColors.Black;
		_colors4[3] = (right ? SKColors.Transparent : SKColors.Black);
		float edge = 18f / strip.Width;
		_stops4[0] = 0f;
		_stops4[1] = edge;
		_stops4[2] = 1f - edge;
		_stops4[3] = 1f;
		using SKShader shader = SKShader.CreateLinearGradient(new SKPoint(strip.Left, 0f), new SKPoint(strip.Right, 0f), _colors4, _stops4, SKShaderTileMode.Clamp);
		_dstInPaint.Shader = shader;
		try
		{
			canvas.DrawRect(strip, _dstInPaint);
		}
		finally
		{
			_dstInPaint.Shader = null;
		}
	}

	private void DrawStripTitle(SKCanvas canvas, float left, float baseline, string title, string count, float alpha)
	{
		_text.Color = Paper.WithAlpha((byte)(240f * alpha));
		Text(canvas, title, left, baseline, SKTextAlign.Left, _subtitleFont, _text);
		if (count.Length != 0)
		{
			_text.Color = Secondary(115, alpha);
			Text(canvas, "· " + count, left + Measure(_subtitleFont, title) + 6f, baseline, SKTextAlign.Left, _clockFont, _text);
		}
	}

	private void DrawSoftShadow(SKCanvas canvas, SKRect rect, float radius, float alpha, float lift)
	{
		SKPaint paint = BlurPaint(3f + 3f * lift, SKColors.Black.WithAlpha((byte)((112f + 48f * lift) * alpha)));
		canvas.DrawRoundRect(SKRect.Create(rect.Left + 2f, rect.Top + 3f + 2f * lift, rect.Width - 4f, rect.Height), Round(radius), paint);
	}

	private string EllipsizeMiddle(string name, SKFont font, float width)
	{
		if (Measure(font, name) <= width)
		{
			return name;
		}
		string extension = Path.GetExtension(name);
		int length = extension.Length;
		if ((length > 6 || length == 0) ? true : false)
		{
			return Ellipsize(name, font, width);
		}
		length = extension.Length;
		return Ellipsize(name.Substring(0, name.Length - length), font, width - Measure(font, extension)) + extension;
	}

	private string[] Wrap(string text, SKFont font, float width, int maxLines)
	{
		(string, int, int, SKFont) key = ((text.Length > 600) ? text.Substring(0, 600) : text, (int)width, maxLines, font);
		if (_wrapped.TryGetValue(key, out string[] value))
		{
			return value;
		}
		List<string> list = new List<string>();
		string[] array = key.Item1.Replace("\r", "").Replace('\t', ' ').Split('\n');
		foreach (string obj in array)
		{
			string text2 = "";
			string[] array2 = obj.Split(' ');
			foreach (string text3 in array2)
			{
				string text4 = ((text2.Length == 0) ? text3 : (text2 + " " + text3));
				if (Measure(font, text4) <= width)
				{
					text2 = text4;
					continue;
				}
				if (text2.Length > 0)
				{
					list.Add(text2);
				}
				text2 = text3;
				while (list.Count <= maxLines && text2.Length > 1 && Measure(font, text2) > width)
				{
					int num = 1;
					int num2 = text2.Length;
					while (num2 - num > 1)
					{
						int num3 = (num + num2) / 2;
						if (Measure(font, text2.Substring(0, num3)) <= width)
						{
							num = num3;
						}
						else
						{
							num2 = num3;
						}
					}
					int num4 = num;
					if (num4 > 1 && char.IsHighSurrogate(text2[num4 - 1]))
					{
						num4--;
					}
					int num5 = text2.LastIndexOfAny(new char[5] { '/', '\\', '-', '_', '.' }, num4 - 1);
					if (num5 >= num4 / 2)
					{
						num4 = num5 + 1;
					}
					list.Add(text2.Substring(0, num4));
					text2 = text2.Substring(num4);
				}
				if (list.Count > maxLines)
				{
					break;
				}
			}
			list.Add(text2);
			if (list.Count > maxLines)
			{
				break;
			}
		}
		while (list.Count > 0)
		{
			if (list[list.Count - 1].Length != 0)
			{
				break;
			}
			list.RemoveAt(list.Count - 1);
		}
		string[] array3;
		if (list.Count > maxLines)
		{
			array3 = list.Take(maxLines).ToArray();
			array3[^1] = Ellipsize(array3[^1] + " …", font, width);
		}
		else
		{
			array3 = list.ToArray();
		}
		if (_wrapped.Count > 256)
		{
			_wrapped.Clear();
		}
		_wrapped[key] = array3;
		return array3;
	}

	private void DrawShelf(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		SKPoint? layoutPointer = LayoutPointer;
		SKRect area = new SKRect(island.Left + 16f, island.Top + 28f - 2f, island.Right - 16f, island.Bottom - 12f);
		IReadOnlyList<ShelfItem> shelf = panels.Shelf;
		ShelfSelection shelfSelection = panels.ShelfSelect ?? ShelfSelection.None;
		float headerCy = area.Top + 11f;
		if (shelfSelection.Active)
		{
			DrawShelfSelectHeader(canvas, area, headerCy, shelf, shelfSelection, alpha, layoutPointer);
		}
		else
		{
			DrawShelfHeader(canvas, area, headerCy, shelf, panels, alpha, layoutPointer);
		}
		SKRect sKRect = new SKRect(area.Left, area.Top + 22f + 8f, area.Right, area.Bottom);
		if (shelf.Count == 0)
		{
			DrawShelfEmpty(canvas, sKRect, alpha, panels.ShelfDragOver);
			return;
		}
		float num = 76f;
		ShelfShown = Math.Max(1, (int)((sKRect.Width + 12f) / num));
		float num2 = Math.Clamp(panels.ShelfScroll, 0f, Math.Max(0, shelf.Count - ShelfShown));
		float num3 = EaseStrip(ref _shelfOffset, num2 * num);
		bool flag = (float)shelf.Count * num - num3 > sKRect.Width + 1f;
		bool needShelfFade = num3 > 1f || flag;
		SKRect sKRect2 = new SKRect(sKRect.Left - 4f, sKRect.Top - 8f, sKRect.Right + 4f, sKRect.Bottom + 2f);
		canvas.Save();
		canvas.ClipRect(sKRect2);
		if (needShelfFade)
		{
			canvas.SaveLayer(sKRect2, null);
		}
		_shelfRemoves.Clear();
		for (int i = 0; i < shelf.Count; i++)
		{
			float num4 = sKRect.Left + 4f + (float)i * num - num3;
			if (!(num4 > sKRect.Right) && !(num4 + 64f < sKRect.Left))
			{
				SKRect tile = SKRect.Create(num4, sKRect.Top + 2f, 64f, sKRect.Height - 2f);
				DrawShelfObject(canvas, tile, sKRect2, shelf[i], i, alpha, layoutPointer, panels.ShelfThumbnail, shelfSelection.Active ? new bool?(shelfSelection.IsSelected(shelf[i].Path)) : ((bool?)null));
			}
		}
		foreach (var (rect, index) in _shelfRemoves)
		{
			AddHit(IslandHit.ShelfRemove, rect, index);
		}
		if (panels.ShelfDragOver)
		{
			float x = sKRect.Left + 4f + (float)shelf.Count * num - num3;
			DrawLandingPlace(canvas, SKRect.Create(x, sKRect.Top + 2f, 64f, 64f), alpha);
		}
		if (needShelfFade)
		{
			FadeStripEdges(canvas, sKRect2, num3 > 1f, flag);
			canvas.Restore();
		}
		canvas.Restore();
		DrawStripArrows(canvas, new SKRect(sKRect.Left, sKRect.Top, sKRect.Right, sKRect.Top + 64f), num3 > 1f, flag, alpha, layoutPointer);
		if (panels.ShelfDragOver)
		{
			float num5 = (ReduceMotion ? 1f : (0.6f + 0.4f * MathF.Sin((float)_frameSeconds * 5.2f)));
			_stroke.StrokeWidth = 1.5f;
			_stroke.Color = Accent.WithAlpha((byte)(224f * num5 * alpha));
			canvas.DrawRoundRect(SKRect.Inflate(sKRect, 4f, 2f), Round(16f), _stroke);
			KeepLive();
		}
	}

	private void DrawShelfHeader(SKCanvas canvas, SKRect area, float headerCy, IReadOnlyList<ShelfItem> files, PanelContent panels, float alpha, SKPoint? pointer)
	{
		DrawStripTitle(canvas, area.Left + 2f, headerCy + 5f, Loc.T("Shelf"), (files.Count == 0) ? "" : Loc.Plural(files.Count, "1 file", "{0} files"), alpha);
		float num = area.Right;
		if (files.Count > 0)
		{
			num = DrawIconButton(canvas, num - 24f, headerCy, LucideIcon.Trash, IslandHit.ShelfClear, alpha, pointer) - 2f;
		}
		if (files.Count > 0 && ShareEnabled)
		{
			num = DrawIconButton(canvas, num - 24f, headerCy, LucideIcon.Upload, IslandHit.ShelfShare, alpha, pointer) - 2f;
		}
		if (files.Count > 1)
		{
			num = DrawIconButton(canvas, num - 24f, headerCy, LucideIcon.ListChecks, IslandHit.ShelfSelect, alpha, pointer) - 2f;
		}
		if (panels.PhoneTabAvailable)
		{
			bool flag = panels.Phone.Active && panels.Phone.Receiving;
			// Send to phone is an icon button like its neighbours, so it never covers the file count.
			num = DrawIconButton(canvas, num - 24f, headerCy, LucideIcon.Download, IslandHit.ShelfFromPhone, alpha, pointer, flag) - 2f;
			DrawIconButton(canvas, num - 24f, headerCy, LucideIcon.Smartphone, IslandHit.ShelfToPhone, alpha, pointer, panels.Phone.Active && !flag);
		}
	}

	private void DrawShelfSelectHeader(SKCanvas canvas, SKRect area, float headerCy, IReadOnlyList<ShelfItem> files, ShelfSelection select, float alpha, SKPoint? pointer)
	{
		int num = files.Count((ShelfItem f) => select.IsSelected(f.Path));
		// Selecting is a mode, so "Done" shows it by its tint, not by a white fill.
		string text = Loc.T("Done");
		float num2 = area.Right - (Measure(_clockFont, text) + 20f);
		DrawQuietButton(canvas, num2, headerCy, text, null, on: true, IslandHit.ShelfSelect, alpha, pointer);
		string text2 = ((num == files.Count) ? Loc.T("None") : Loc.T("All"));
		num2 -= Measure(_clockFont, text2) + 20f + 4f;
		DrawQuietButton(canvas, num2, headerCy, text2, null, on: false, IslandHit.ShelfSelectAll, alpha, pointer);
		num2 -= 4f;
		if (num > 0)
		{
			num2 = DrawIconButton(canvas, num2 - 24f, headerCy, LucideIcon.Trash, IslandHit.ShelfClear, alpha, pointer) - 2f;
			if (ShareEnabled)
			{
				num2 = DrawIconButton(canvas, num2 - 24f, headerCy, LucideIcon.Upload, IslandHit.ShelfShare, alpha, pointer) - 2f;
			}
		}
		string text3 = Loc.T("Shelf");
		float num3 = area.Left + 2f + Measure(_subtitleFont, text3) + 6f + Measure(_clockFont, "· ");
		string text4 = ((num == 0) ? Loc.T("Click files to select") : Loc.T("{0} selected", num));
		DrawStripTitle(canvas, area.Left + 2f, headerCy + 5f, text3, Ellipsize(text4, _clockFont, MathF.Max(0f, num2 - 8f - num3)), alpha);
	}

	private void DrawShelfEmpty(SKCanvas canvas, SKRect strip, float alpha, bool dragOver)
	{
		SKRect rect = SKRect.Inflate(strip, -2f, -2f);
		SKColor sKColor = (dragOver ? Accent : Paper);
		SKPathEffect? animatedDash = ((dragOver && !ReduceMotion) ? SKPathEffect.CreateDash(Dash6_5Intervals, (float)(_frameSeconds * 14.0 % 11.0)) : null);
		try
		{
			_stroke.StrokeWidth = 1.4f;
			_stroke.PathEffect = animatedDash ?? Dash6_5;
			_stroke.Color = sKColor.WithAlpha((byte)((float)(dragOver ? 240 : 64) * alpha));
			canvas.DrawRoundRect(rect, Round(16f), _stroke);
			_stroke.PathEffect = null;
		}
		finally
		{
			animatedDash?.Dispose();
		}
		if (dragOver)
		{
			_fill.Color = Accent.WithAlpha((byte)(20f * alpha));
			canvas.DrawRoundRect(rect, Round(16f), _fill);
			KeepLive();
		}
		// The drop zone and one short line; no illustration or pitch.
		string text = (dragOver ? Loc.T("Drop to keep it here") : Loc.T("Drop files here"));
		float width = 22f + Measure(_subtitleFont, text);
		float num4 = rect.MidX - width / 2f;
		Lucide.Draw(canvas, LucideIcon.Download, num4 + 8f, rect.MidY, 16f, sKColor.WithAlpha((byte)((float)(dragOver ? 255 : 150) * alpha)));
		_text.Color = (dragOver ? Paper.WithAlpha((byte)(240f * alpha)) : Secondary(170, alpha));
		Text(canvas, text, num4 + 22f, rect.MidY + 5f, SKTextAlign.Left, _subtitleFont, _text);
	}

	private void DrawGhost(SKCanvas canvas, float cx, float cy, float degrees, byte alpha, int kind)
	{
		canvas.Save();
		canvas.RotateDegrees(degrees, cx, cy);
		_stroke.StrokeWidth = 1.2f;
		_stroke.Color = Paper.WithAlpha(alpha);
		switch (kind)
		{
		case 0:
			canvas.DrawRoundRect(SKRect.Create(cx - 16f, cy - 20f, 32f, 38f), 3f, 3f, _stroke);
			canvas.DrawRect(SKRect.Create(cx - 12f, cy - 16f, 24f, 24f), _stroke);
			break;
		case 1:
		{
			using (SKPath sKPath2 = new SKPath())
			{
				sKPath2.MoveTo(cx - 14f, cy - 20f);
				sKPath2.LineTo(cx + 6f, cy - 20f);
				sKPath2.LineTo(cx + 14f, cy - 12f);
				sKPath2.LineTo(cx + 14f, cy + 18f);
				sKPath2.LineTo(cx - 14f, cy + 18f);
				sKPath2.Close();
				canvas.DrawPath(sKPath2, _stroke);
			}
			break;
		}
		default:
		{
			using (SKPath sKPath = new SKPath())
			{
				sKPath.MoveTo(cx - 17f, cy - 12f);
				sKPath.LineTo(cx - 5f, cy - 12f);
				sKPath.LineTo(cx - 1f, cy - 8f);
				sKPath.LineTo(cx + 17f, cy - 8f);
				sKPath.LineTo(cx + 17f, cy + 14f);
				sKPath.LineTo(cx - 17f, cy + 14f);
				sKPath.Close();
				canvas.DrawPath(sKPath, _stroke);
			}
			break;
		}
		}
		canvas.Restore();
	}

	private void DrawLandingPlace(SKCanvas canvas, SKRect place, float alpha)
	{
		SKPathEffect? animatedDash = (ReduceMotion ? null : SKPathEffect.CreateDash(Dash5_4Intervals, (float)(_frameSeconds * 14.0 % 9.0)));
		try
		{
			_fill.Color = Accent.WithAlpha((byte)(26f * alpha));
			canvas.DrawRoundRect(place, Round(12f), _fill);
			_stroke.StrokeWidth = 1.4f;
			_stroke.PathEffect = animatedDash ?? Dash5_4;
			_stroke.Color = Accent.WithAlpha((byte)(224f * alpha));
			canvas.DrawRoundRect(SKRect.Inflate(place, -0.7f, -0.7f), Round(11.3f), _stroke);
			_stroke.PathEffect = null;
		}
		finally
		{
			animatedDash?.Dispose();
		}
		Lucide.Draw(canvas, LucideIcon.Plus, place.MidX, place.MidY, 18f, Accent.WithAlpha((byte)(255f * alpha)));
	}

	private void DrawShelfObject(SKCanvas canvas, SKRect tile, SKRect bounds, ShelfItem item, int index, float alpha, SKPoint? pointer, Func<string, SKImage?>? thumbnail, bool? ticked = null)
	{
		SKRect sKRect = SKRect.Create(tile.Left, tile.Top, 64f, 64f);
		bool hasValue = ticked.HasValue;
		SKRect sKRect2 = ToSk(ShelfRemoveButton.Hit(sKRect.Right, sKRect.Top, new ShelfRect(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom)));
		bool flag = !hasValue && Over(pointer, sKRect2);
		bool flag2 = flag || Over(pointer, tile);
		float num = HoverK(IslandHit.ShelfItem, flag2, index);
		float num2 = PressK(IslandHit.ShelfItem, Pressed(IslandHit.ShelfItem, pointer, tile, index), index);
		AddHit(IslandHit.ShelfItem, tile, index);
		float degrees = (hasValue ? 0f : (((index % 3 == 0) ? (-3f) : ((index % 3 == 1) ? 2.2f : (-1.4f))) * (1f - num)));
		float num3 = 1f + 0.05f * num - 0.05f * num2;
		if (ticked == true)
		{
			SKRect rect = SKRect.Inflate(sKRect, 3f, 3f);
			_fill.Color = Accent.WithAlpha((byte)(46f * alpha));
			canvas.DrawRoundRect(rect, Round(12f), _fill);
			_stroke.StrokeWidth = 1.5f;
			_stroke.Color = Accent.WithAlpha((byte)(208f * alpha));
			canvas.DrawRoundRect(SKRect.Inflate(rect, -0.75f, -0.75f), Round(11.25f), _stroke);
		}
		canvas.Save();
		canvas.Translate(0f, -3f * num);
		canvas.RotateDegrees(degrees, sKRect.MidX, sKRect.MidY);
		canvas.Scale(num3, num3, sKRect.MidX, sKRect.MidY);
		SKImage sKImage = (item.IsDirectory ? null : thumbnail?.Invoke(item.Path));
		LucideIcon lucideIcon = FileIcon(item);
		if (item.IsDirectory)
		{
			DrawFolderObject(canvas, sKRect, alpha, num);
		}
		else if (lucideIcon == LucideIcon.Image && sKImage != null)
		{
			DrawPolaroid(canvas, sKRect, sKImage, alpha, num);
		}
		else
		{
			switch (lucideIcon)
			{
			case LucideIcon.Video:
				DrawFilmFrame(canvas, sKRect, sKImage, alpha, num);
				break;
			case LucideIcon.Music:
				DrawRecord(canvas, sKRect, item, alpha, num);
				break;
			default:
				DrawSheet(canvas, sKRect, item, sKImage, alpha, num);
				break;
			}
		}
		canvas.Restore();
		_text.Color = Paper.WithAlpha((byte)((200f + 55f * num) * alpha));
		Text(canvas, EllipsizeMiddle(item.Name, _clockFont, tile.Width + 6f), tile.MidX, sKRect.Bottom + 15f, SKTextAlign.Center, _clockFont, _text);
		if (ticked.HasValue)
		{
			bool valueOrDefault = ticked == true;
			DrawShelfTick(canvas, new SKPoint(sKRect.Left + 5f, sKRect.Top + 5f), valueOrDefault, num, alpha);
		}
		else if (flag2 || num > 0.02f)
		{
			SKRect rect2 = ToSk(ShelfRemoveButton.Disc(sKRect.Right, sKRect.Top, num));
			float num4 = HoverK(IslandHit.ShelfRemove, flag, index);
			float num5 = PressK(IslandHit.ShelfRemove, Pressed(IslandHit.ShelfRemove, pointer, sKRect2, index), index);
			canvas.Save();
			float num6 = 1f - 0.12f * num5;
			canvas.Scale(num6, num6, rect2.MidX, rect2.MidY);
			_fill.Color = Theme.Pill.WithAlpha((byte)(255f * alpha));
			canvas.DrawOval(SKRect.Inflate(rect2, 1.5f, 1.5f), _fill);
			_fill.Color = SKColors.White.WithAlpha((byte)((51f + 45f * num4) * alpha));
			canvas.DrawOval(rect2, _fill);
			DrawCross(canvas, rect2.MidX, rect2.MidY, 2.5f, Paper.WithAlpha((byte)(240f * MathF.Max(num, 0.5f) * alpha)));
			canvas.Restore();
			_shelfRemoves.Add((sKRect2, index));
		}
	}

	private void DrawShelfTick(SKCanvas canvas, SKPoint centre, bool on, float hover, float alpha)
	{
		_fill.Color = Theme.Pill.WithAlpha((byte)(255f * alpha));
		canvas.DrawCircle(centre, 10f, _fill);
		if (on)
		{
			_fill.Color = Accent.WithAlpha((byte)(255f * alpha));
			canvas.DrawCircle(centre, 8.5f, _fill);
			Lucide.Draw(canvas, LucideIcon.Check, centre.X, centre.Y, 11f, Theme.OnAccent.WithAlpha((byte)(255f * alpha)));
		}
		else
		{
			_fill.Color = SKColors.White.WithAlpha((byte)((20f + 28f * hover) * alpha));
			canvas.DrawCircle(centre, 8.5f, _fill);
			_stroke.StrokeWidth = 1.4f;
			_stroke.Color = Paper.WithAlpha((byte)((160f + 80f * hover) * alpha));
			canvas.DrawCircle(centre, 7.8f, _stroke);
		}
	}

	private static SKRect ToSk(ShelfRect r)
	{
		return new SKRect(r.Left, r.Top, r.Right, r.Bottom);
	}

	private void DrawPolaroid(SKCanvas canvas, SKRect face, SKImage image, float alpha, float hover)
	{
		SKRect rect = SKRect.Inflate(face, -4f, -2f);
		DrawSoftShadow(canvas, rect, 3f, alpha, hover);
		_fill.Color = new SKColor(244, 242, 236).WithAlpha((byte)(255f * alpha));
		canvas.DrawRoundRect(rect, 3f, _fill);
		SKRect sKRect = new SKRect(rect.Left + 4f, rect.Top + 4f, rect.Right - 4f, rect.Bottom - 12f);
		using SKPath sKPath = new SKPath();
		sKPath.AddRoundRect(sKRect, 1f);
		FillWithPicture(canvas, sKPath, image, sKRect, alpha);
	}

	private static void FillWithPicture(SKCanvas canvas, SKPath shape, SKImage image, SKRect fit, float alpha)
	{
		SKRect sKRect = CoverFit(image, fit);
		SKMatrix localMatrix = SKMatrix.CreateScaleTranslation(sKRect.Width / (float)image.Width, sKRect.Height / (float)image.Height, sKRect.Left, sKRect.Top);
		using SKShader shader = image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, ArtSampling, localMatrix);
		using SKPaint paint = new SKPaint
		{
			IsAntialias = true,
			Shader = shader,
			Color = SKColors.White.WithAlpha((byte)(255f * alpha))
		};
		canvas.DrawPath(shape, paint);
	}

	private void DrawFilmFrame(SKCanvas canvas, SKRect face, SKImage? image, float alpha, float hover)
	{
		SKRect rect = SKRect.Inflate(face, -1f, -8f);
		DrawSoftShadow(canvas, rect, 6f, alpha, hover);
		_fill.Color = new SKColor(21, 21, 24).WithAlpha((byte)(255f * alpha));
		canvas.DrawRoundRect(rect, 6f, _fill);
		SKRect sKRect = new SKRect(rect.Left + 3f, rect.Top + 8f, rect.Right - 3f, rect.Bottom - 8f);
		canvas.Save();
		canvas.ClipRoundRect(sKRect, 2f, SKClipOperation.Intersect, antialias: true);
		if (image != null)
		{
			using SKPath sKPath = new SKPath();
			sKPath.AddRoundRect(sKRect, 2f);
			FillWithPicture(canvas, sKPath, image, sKRect, alpha);
		}
		else
		{
			using SKShader shader = SKShader.CreateLinearGradient(new SKPoint(sKRect.Left, sKRect.Top), new SKPoint(sKRect.Right, sKRect.Bottom), new SKColor[2]
			{
				new SKColor(94, 92, 230).WithAlpha((byte)(255f * alpha)),
				new SKColor(10, 132, byte.MaxValue).WithAlpha((byte)(255f * alpha))
			}, SKShaderTileMode.Clamp);
			_fill.Color = SKColors.White;
			_fill.Shader = shader;
			canvas.DrawRect(sKRect, _fill);
			_fill.Shader = null;
		}
		canvas.Restore();
		_fill.Color = Paper.WithAlpha((byte)(140f * alpha));
		for (int i = 0; i < 6; i++)
		{
			float x = rect.Left + 5f + (float)i * (rect.Width - 10f) / 5.5f;
			canvas.DrawRoundRect(SKRect.Create(x, rect.Top + 2.5f, 4f, 3f), 0.8f, _fill);
			canvas.DrawRoundRect(SKRect.Create(x, rect.Bottom - 5.5f, 4f, 3f), 0.8f, _fill);
		}
		_fill.Color = SKColors.Black.WithAlpha((byte)(140f * alpha));
		canvas.DrawCircle(sKRect.MidX, sKRect.MidY, 10f, _fill);
		Lucide.Draw(canvas, LucideIcon.Play, sKRect.MidX + 1f, sKRect.MidY, 10f, SKColors.White.WithAlpha((byte)(255f * alpha)), filled: true);
	}

	private void DrawRecord(SKCanvas canvas, SKRect face, ShelfItem item, float alpha, float hover)
	{
		float num = face.Width / 2f - 4f;
		SKPoint sKPoint = new SKPoint(face.MidX, face.MidY);
		DrawSoftShadow(canvas, SKRect.Create(sKPoint.X - num, sKPoint.Y - num, num * 2f, num * 2f), num, alpha, hover);
		_fill.Color = new SKColor(16, 16, 18).WithAlpha((byte)(255f * alpha));
		canvas.DrawCircle(sKPoint, num, _fill);
		_stroke.StrokeWidth = 0.8f;
		_stroke.Color = SKColors.White.WithAlpha((byte)(28f * alpha));
		for (int i = 1; i <= 4; i++)
		{
			canvas.DrawCircle(sKPoint, num - 3f - (float)i * 3.2f, _stroke);
		}
		using (SKShader shader = SKShader.CreateSweepGradient(sKPoint, new SKColor[5]
		{
			SKColors.Transparent,
			SKColors.White.WithAlpha((byte)(48f * alpha)),
			SKColors.Transparent,
			SKColors.White.WithAlpha((byte)(32f * alpha)),
			SKColors.Transparent
		}, new float[5] { 0f, 0.15f, 0.3f, 0.65f, 0.8f }))
		{
			_fill.Color = SKColors.White;
			_fill.Shader = shader;
			canvas.DrawCircle(sKPoint, num - 2f, _fill);
			_fill.Shader = null;
		}
		SKColor item2 = KindColours(item).From;
		_fill.Color = item2.WithAlpha((byte)(255f * alpha));
		canvas.DrawCircle(sKPoint, num * 0.36f, _fill);
		_fill.Color = SKColors.Black.WithAlpha((byte)(255f * alpha));
		canvas.DrawCircle(sKPoint, 1.8f, _fill);
	}

	private void DrawFolderObject(SKCanvas canvas, SKRect face, float alpha, float hover)
	{
		SKRect rect = new SKRect(face.Left + 2f, face.Top + 12f, face.Right - 2f, face.Bottom - 6f);
		DrawSoftShadow(canvas, rect, 7f, alpha, hover);
		using (SKPath sKPath = new SKPath())
		{
			sKPath.AddRoundRect(new SKRect(rect.Left, rect.Top - 6f, rect.Left + 26f, rect.Top + 10f), 4f);
			sKPath.AddRoundRect(new SKRect(rect.Left, rect.Top - 1f, rect.Right, rect.Bottom), 7f);
			_fill.Color = new SKColor(232, 152, 26).WithAlpha((byte)(255f * alpha));
			canvas.DrawPath(sKPath, _fill);
		}
		SKRect rect2 = new SKRect(rect.Left, rect.Top + 7f, rect.Right, rect.Bottom);
		using SKShader shader = SKShader.CreateLinearGradient(new SKPoint(0f, rect2.Top), new SKPoint(0f, rect2.Bottom), new SKColor[2]
		{
			new SKColor(byte.MaxValue, 208, 92).WithAlpha((byte)(255f * alpha)),
			new SKColor(byte.MaxValue, 176, 46).WithAlpha((byte)(255f * alpha))
		}, SKShaderTileMode.Clamp);
		_fill.Color = SKColors.White;
		_fill.Shader = shader;
		canvas.DrawRoundRect(rect2, 7f, _fill);
		_fill.Shader = null;
	}

	private void DrawSheet(SKCanvas canvas, SKRect face, ShelfItem item, SKImage? page, float alpha, float hover)
	{
		SKRect sKRect = new SKRect(face.Left + 7f, face.Top, face.Right - 7f, face.Bottom);
		using SKPath sKPath = new SKPath();
		sKPath.MoveTo(sKRect.Left + 4f, sKRect.Top);
		sKPath.LineTo(sKRect.Right - 12f, sKRect.Top);
		sKPath.LineTo(sKRect.Right, sKRect.Top + 12f);
		sKPath.LineTo(sKRect.Right, sKRect.Bottom - 4f);
		sKPath.QuadTo(sKRect.Right, sKRect.Bottom, sKRect.Right - 4f, sKRect.Bottom);
		sKPath.LineTo(sKRect.Left + 4f, sKRect.Bottom);
		sKPath.QuadTo(sKRect.Left, sKRect.Bottom, sKRect.Left, sKRect.Bottom - 4f);
		sKPath.LineTo(sKRect.Left, sKRect.Top + 4f);
		sKPath.QuadTo(sKRect.Left, sKRect.Top, sKRect.Left + 4f, sKRect.Top);
		sKPath.Close();
		DrawSoftShadow(canvas, sKRect, 4f, alpha, hover);
		SKColor item2 = KindColours(item).From;
		if (page == null)
		{
			_fill.Color = new SKColor(242, 240, 234).WithAlpha((byte)(255f * alpha));
			canvas.DrawPath(sKPath, _fill);
		}
		if (page != null)
		{
			FillWithPicture(canvas, sKPath, page, sKRect, alpha);
		}
		else
		{
			_fill.Color = item2.WithAlpha((byte)(56f * alpha));
			canvas.DrawPath(sKPath, _fill);
			_fill.Color = SKColors.Black.WithAlpha((byte)(34f * alpha));
			for (int i = 0; i < 3; i++)
			{
				canvas.DrawRoundRect(SKRect.Create(sKRect.Left + 6f, sKRect.Top + 9f + (float)i * 6f, ((i == 2) ? 0.55f : 0.8f) * (sKRect.Width - 12f), 2.5f), 1.2f, _fill);
			}
		}
		using (SKPath sKPath2 = new SKPath())
		{
			sKPath2.MoveTo(sKRect.Right - 12f, sKRect.Top);
			sKPath2.LineTo(sKRect.Right - 12f, sKRect.Top + 12f - 2f);
			sKPath2.QuadTo(sKRect.Right - 12f, sKRect.Top + 12f, sKRect.Right - 12f + 2f, sKRect.Top + 12f);
			sKPath2.LineTo(sKRect.Right, sKRect.Top + 12f);
			sKPath2.Close();
			_fill.Color = Mix(item2, SKColors.White, 0.35f).WithAlpha((byte)(255f * alpha));
			canvas.DrawPath(sKPath2, _fill);
		}
		string text = item.Extension.ToUpperInvariant();
		if (text.Length > 4)
		{
			text = text.Substring(0, 4);
		}
		if (text.Length > 0)
		{
			SKRect rect = SKRect.Create(sKRect.Left + 4f, sKRect.Bottom - 20f, sKRect.Width - 8f, 14f);
			_fill.Color = item2.WithAlpha((byte)(255f * alpha));
			canvas.DrawRoundRect(rect, 4f, _fill);
			_text.Color = SKColors.White.WithAlpha((byte)(255f * alpha));
			Text(canvas, text, rect.MidX, rect.Bottom - 3.5f, SKTextAlign.Center, _monoFont, _text);
		}
	}

	private static LucideIcon FileIcon(ShelfItem item)
	{
		if (item.IsDirectory)
		{
			return LucideIcon.Folder;
		}
		string text = item.Extension.ToLowerInvariant();
		if (text != null)
		{
			int length = text.Length;
			if (length == 3)
			{
				switch (text[2])
				{
				case 'g':
					break;
				case 'e':
					goto IL_0113;
				case 'f':
					goto IL_0128;
				case 'p':
					goto IL_014d;
				case 'd':
					goto IL_0162;
				case '4':
					goto IL_0177;
				case 'v':
					goto IL_018c;
				case 'i':
					goto IL_01d1;
				case '3':
					goto IL_01e6;
				case 'a':
					goto IL_01fb;
				case 'c':
					goto IL_0210;
				default:
					goto IL_0292;
				}
				switch (text)
				{
				case "jpg":
				case "png":
				case "svg":
					break;
				case "ogg":
					goto IL_028e;
				default:
					goto IL_0292;
				}
				goto IL_0284;
			}
			if (length == 4)
			{
				switch (text[1])
				{
				case 'p':
					break;
				case 'f':
					goto IL_022e;
				case 'e':
					goto IL_023d;
				case 'i':
					goto IL_0266;
				case 'l':
					goto IL_0275;
				default:
					goto IL_0292;
				}
				if (text == "jpeg")
				{
					goto IL_0284;
				}
			}
		}
		goto IL_0292;
		IL_023d:
		switch (text)
		{
		case "webp":
		case "heic":
			break;
		case "webm":
			goto IL_0289;
		default:
			goto IL_0292;
		}
		goto IL_0284;
		IL_0289:
		return LucideIcon.Video;
		IL_0284:
		return LucideIcon.Image;
		IL_0292:
		return LucideIcon.File;
		IL_0113:
		if (text == "jpe")
		{
			goto IL_0284;
		}
		goto IL_0292;
		IL_0128:
		if (text == "gif" || text == "tif")
		{
			goto IL_0284;
		}
		goto IL_0292;
		IL_022e:
		if (text == "jfif")
		{
			goto IL_0284;
		}
		goto IL_0292;
		IL_014d:
		if (text == "bmp")
		{
			goto IL_0284;
		}
		goto IL_0292;
		IL_0162:
		if (text == "psd")
		{
			goto IL_0284;
		}
		goto IL_0292;
		IL_0177:
		if (text == "mp4")
		{
			goto IL_0289;
		}
		goto IL_0292;
		IL_018c:
		switch (text)
		{
		case "mov":
		case "mkv":
		case "m4v":
			break;
		case "wav":
			goto IL_028e;
		default:
			goto IL_0292;
		}
		goto IL_0289;
		IL_01d1:
		if (text == "avi")
		{
			goto IL_0289;
		}
		goto IL_0292;
		IL_01e6:
		if (text == "mp3")
		{
			goto IL_028e;
		}
		goto IL_0292;
		IL_01fb:
		if (text == "m4a")
		{
			goto IL_028e;
		}
		goto IL_0292;
		IL_0210:
		if (text == "aac")
		{
			goto IL_028e;
		}
		goto IL_0292;
		IL_0266:
		if (text == "tiff")
		{
			goto IL_0284;
		}
		goto IL_0292;
		IL_0275:
		if (text == "flac")
		{
			goto IL_028e;
		}
		goto IL_0292;
		IL_028e:
		return LucideIcon.Music;
	}

	private static (SKColor From, SKColor To) KindColours(ShelfItem item)
	{
		if (item.IsDirectory)
		{
			return (From: new SKColor(byte.MaxValue, 196, 61), To: new SKColor(byte.MaxValue, 138, 0));
		}
		switch (item.Extension.ToLowerInvariant())
		{
		case "jpg":
		case "png":
		case "svg":
		case "jpe":
		case "gif":
		case "tif":
		case "bmp":
		case "psd":
		case "jpeg":
		case "jfif":
		case "heic":
		case "webp":
		case "tiff":
			return (From: new SKColor(byte.MaxValue, 159, 10), To: new SKColor(byte.MaxValue, 45, 85));
		case "mp4":
		case "mov":
		case "mkv":
		case "m4v":
		case "avi":
		case "webm":
			return (From: new SKColor(94, 92, 230), To: new SKColor(10, 132, byte.MaxValue));
		case "ogg":
		case "wav":
		case "mp3":
		case "m4a":
		case "aac":
		case "flac":
			return (From: new SKColor(byte.MaxValue, 55, 95), To: new SKColor(191, 90, 242));
		case "pdf":
			return (From: new SKColor(229, 57, 53), To: new SKColor(194, 24, 91));
		case "zip":
		case "rar":
		case "tar":
		case "7z":
		case "gz":
			return (From: new SKColor(201, 139, 46), To: new SKColor(141, 90, 30));
		case "rtf":
		case "doc":
		case "txt":
		case "docx":
		case "md":
			return (From: new SKColor(43, 124, 233), To: new SKColor(26, 79, 160));
		case "csv":
		case "xls":
		case "xlsx":
			return (From: new SKColor(33, 163, 102), To: new SKColor(16, 107, 65));
		case "ppt":
		case "key":
		case "pptx":
			return (From: new SKColor(240, 106, 42), To: new SKColor(194, 59, 22));
		case "css":
		case "xml":
		case "ps1":
		case "json":
		case "html":
		case "py":
		case "ts":
		case "js":
		case "cs":
			return (From: new SKColor(48, 176, 106), To: new SKColor(29, 122, 72));
		default:
			return (From: new SKColor(122, 130, 146), To: new SKColor(74, 80, 92));
		}
	}

	private float DrawPillButton(SKCanvas canvas, float left, float cy, string label, LucideIcon? icon, bool lit, IslandHit hit, float alpha, SKPoint? pointer)
	{
		float width = Measure(_clockFont, label) + ((!icon.HasValue) ? 22f : 38f);
		SKRect rect = SKRect.Create(left, cy - 12f, width, 24f);
		float num = HoverK(hit, Over(pointer, rect));
		float num2 = PressK(hit, Pressed(hit, pointer, rect));
		canvas.Save();
		float num3 = 1f - 0.07f * num2;
		canvas.Scale(num3, num3, rect.MidX, rect.MidY);
		// Lit is the surface's one primary action: the accent fill. Everything else stays a faint secondary.
		_fill.Color = (lit ? Mix(Accent, SKColors.White, 0.1f * num).WithAlpha((byte)(255f * alpha)) : SKColors.White.WithAlpha((byte)((23f + 23f * num) * alpha)));
		canvas.DrawRoundRect(rect, Round(12f), _fill);
		SKColor sKColor = (lit ? Theme.OnAccent : Paper);
		float x = rect.Left + 11f;
		if (icon.HasValue)
		{
			LucideIcon valueOrDefault = icon.GetValueOrDefault();
			Lucide.Draw(canvas, valueOrDefault, rect.Left + 18f, cy, 13f, sKColor.WithAlpha((byte)(255f * alpha)));
			x = rect.Left + 28f;
		}
		_text.Color = sKColor.WithAlpha((byte)(255f * alpha));
		Text(canvas, label, x, cy + 4f, SKTextAlign.Left, _clockFont, _text);
		canvas.Restore();
		AddHit(hit, rect);
		return rect.Right;
	}

	private float DrawIconButton(SKCanvas canvas, float left, float cy, LucideIcon icon, IslandHit hit, float alpha, SKPoint? pointer, bool lit = false, int index = 0)
	{
		SKRect sKRect = SKRect.Create(left, cy - 12f, 24f, 24f);
		float num = HoverK(hit, Over(pointer, sKRect), index);
		float num2 = PressK(hit, Pressed(hit, pointer, sKRect, index), index);
		// On shows by the icon's tint over a faint wash, never by a white fill.
		if (lit)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)((30f + 14f * num) * alpha));
			canvas.DrawRoundRect(sKRect, Round(8f), _fill);
		}
		else
		{
			DrawHoverSquare(canvas, sKRect, 8f, num, alpha);
		}
		canvas.Save();
		float num3 = 1f - 0.15f * num2;
		canvas.Scale(num3, num3, sKRect.MidX, sKRect.MidY);
		Lucide.Draw(canvas, icon, sKRect.MidX, sKRect.MidY, 14f, (lit ? Accent : Paper).WithAlpha((byte)((lit ? 255f : (176f + 79f * num)) * alpha)));
		canvas.Restore();
		AddHit(hit, sKRect, index);
		return sKRect.Left;
	}

	// A quiet text button: no fill at rest, a faint wash on hover; "on" tints the icon and text.
	private float DrawQuietButton(SKCanvas canvas, float left, float cy, string label, LucideIcon? icon, bool on, IslandHit hit, float alpha, SKPoint? pointer, int index = 0)
	{
		float width = Measure(_clockFont, label) + (icon.HasValue ? 36f : 20f);
		SKRect rect = SKRect.Create(left, cy - 12f, width, 24f);
		float hover = HoverK(hit, Over(pointer, rect), index);
		float press = PressK(hit, Pressed(hit, pointer, rect, index), index);
		canvas.Save();
		float scale = 1f - 0.05f * press;
		canvas.Scale(scale, scale, rect.MidX, rect.MidY);
		if (on)
		{
			_fill.Color = SKColors.White.WithAlpha((byte)((26f + 14f * hover) * alpha));
			canvas.DrawRoundRect(rect, Round(12f), _fill);
		}
		else
		{
			DrawHoverSquare(canvas, rect, 12f, hover * 0.55f, alpha);
		}
		SKColor ink = (on ? Accent : Paper).WithAlpha((byte)((on ? 255f : (190f + 65f * hover)) * alpha));
		float x = rect.Left + 10f;
		if (icon.HasValue)
		{
			Lucide.Draw(canvas, icon.GetValueOrDefault(), rect.Left + 17f, cy, 14f, ink);
			x = rect.Left + 28f;
		}
		_text.Color = (on ? ink : Paper.WithAlpha((byte)((200f + 55f * hover) * alpha)));
		Text(canvas, label, x, cy + 4f, SKTextAlign.Left, _clockFont, _text);
		canvas.Restore();
		AddHit(hit, rect, index);
		return rect.Right;
	}

	// Segmented control: one faint track, short text labels, the chosen segment on a white 14% capsule.
	private void DrawSegments(SKCanvas canvas, SKRect track, IReadOnlyList<string> labels, int chosen, IslandHit hit, IReadOnlyList<int> indices, float alpha, SKPoint? pointer)
	{
		if (labels.Count == 0)
		{
			return;
		}
		_fill.Color = SKColors.White.WithAlpha((byte)(16f * alpha));
		canvas.DrawRoundRect(track, Round(track.Height / 2f), _fill);
		float total = 0f;
		for (int i = 0; i < labels.Count; i++)
		{
			total += Measure(_clockFont, labels[i]);
		}
		float pad = Math.Clamp((track.Width - 4f - total) / (float)labels.Count, 8f, 26f);
		// Too long for the track (a long language): every word gives up the same share.
		float squeeze = ((total + pad * (float)labels.Count > track.Width - 4f) ? MathF.Max(0.3f, (track.Width - 4f - pad * (float)labels.Count) / total) : 1f);
		float left = track.Left + 2f;
		for (int j = 0; j < labels.Count; j++)
		{
			float width = Measure(_clockFont, labels[j]) * squeeze + pad;
			SKRect seg = SKRect.Create(left, track.Top + 2f, width, track.Height - 4f);
			bool picked = j == chosen;
			float hover = HoverK(hit, Over(pointer, seg), indices[j]);
			if (picked)
			{
				_fill.Color = SKColors.White.WithAlpha((byte)(38f * alpha));
				canvas.DrawRoundRect(seg, Round(seg.Height / 2f), _fill);
			}
			else
			{
				DrawHoverSquare(canvas, seg, seg.Height / 2f, hover * 0.35f, alpha);
			}
			_text.Color = Paper.WithAlpha((byte)((picked ? 255f : (165f + 70f * hover)) * alpha));
			Text(canvas, Ellipsize(labels[j], _clockFont, width - 6f), seg.MidX, seg.MidY + 4f, SKTextAlign.Center, _clockFont, _text);
			AddHit(hit, seg, indices[j]);
			left = seg.Right;
		}
	}

	// A pop-up button, quiet like macOS's: name, up-down chevron, faint fill; an optional 2-dip level
	// line along its foot shows live sound.
	private void DrawPopUp(SKCanvas canvas, SKRect rect, LucideIcon icon, string name, float level, SKColor tint, IslandHit hit, float alpha, SKPoint? pointer)
	{
		float hover = HoverK(hit, Over(pointer, rect));
		using SKRoundRect shape = new SKRoundRect(rect, Round(8f));
		_fill.Color = SKColors.White.WithAlpha((byte)((14f + 10f * hover) * alpha));
		canvas.DrawRoundRect(shape, _fill);
		Lucide.Draw(canvas, icon, rect.Left + 15f, rect.MidY, 14f, Paper.WithAlpha((byte)(200f * alpha)));
		string text = Ellipsize(name, _clockFont, rect.Width - 30f - 26f);
		_text.Color = Paper.WithAlpha((byte)(236f * alpha));
		Text(canvas, text, rect.Left + 30f, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
		Lucide.Draw(canvas, LucideIcon.ChevronsUpDown, rect.Right - 14f, rect.MidY, 12f, Paper.WithAlpha((byte)((130f + 80f * hover) * alpha)));
		float lit = MathF.Sqrt(Math.Clamp(level, 0f, 1f));
		if (lit > 0.01f)
		{
			canvas.Save();
			canvas.ClipRoundRect(shape, SKClipOperation.Intersect, antialias: true);
			_fill.Color = tint.WithAlpha((byte)(230f * alpha));
			canvas.DrawRect(new SKRect(rect.Left, rect.Bottom - 2f, rect.Left + rect.Width * lit, rect.Bottom), _fill);
			canvas.Restore();
		}
		AddHit(hit, rect);
	}

	private void DrawCompactUpright(SKCanvas canvas, SKRect island, IslandModel model, MediaSnapshot media, PanelContent panels, double seconds)
	{
		float compactContentAlpha = model.CompactContentAlpha;
		float midX = island.MidX;
		float num = island.Bottom - island.Width / 2f - 4f;
		if (panels.Timer.IsActive)
		{
			DrawUprightTime(canvas, island, PomodoroTimer.Format(panels.Timer.Remaining(panels.TimerNow)), compactContentAlpha);
			DrawTimerRing(canvas, midX, num, 8f, panels.Timer.Progress(panels.TimerNow), compactContentAlpha, panels.Timer.Phase == TimerPhase.Break);
			return;
		}
		SKRect rect = new SKRect(midX - 1f, island.Top + island.Width + 6f, midX + 1f, num - 22f);
		if (media.Timeline.HasDuration && rect.Height > 8f)
		{
			_fill.Color = TrackColor.WithAlpha((byte)(51f * compactContentAlpha));
			canvas.DrawRoundRect(rect, 1f, _fill);
			float num2 = (float)media.Timeline.ProgressAt(DateTimeOffset.Now);
			_fill.Color = Paper.WithAlpha((byte)(208f * compactContentAlpha));
			canvas.DrawRoundRect(new SKRect(rect.Left, rect.Top, rect.Right, rect.Top + rect.Height * num2), 1f, _fill);
		}
		SKRect island2 = new SKRect(midX - 21f, num - 18f, midX + 21f, num + 18f);
		canvas.Save();
		canvas.RotateDegrees((Side == IslandSide.Right) ? (-90f) : 90f, midX, num);
		if (RoundedBars)
		{
			DrawRoundedBars(canvas, island2, island2.Right - 10f, compactContentAlpha, media, seconds);
		}
		else
		{
			DrawPixelBars(canvas, island2, island2.Right - 10f, compactContentAlpha, media, seconds);
		}
		canvas.Restore();
	}

	private void DrawActivityUpright(SKCanvas canvas, SKRect island, float alpha, LiveActivity activity, PanelContent panels, double seconds)
	{
		float midX = island.MidX;
		float num = island.Top + island.Width / 2f;
		switch (activity)
		{
		case LiveActivity.Call:
			DrawMicGlyph(canvas, midX, num, 8f, panels.Call.Muted, alpha);
			AddHit(IslandHit.MicToggle, SKRect.Create(island.Left, island.Top, island.Width, island.Width));
			DrawUprightTime(canvas, island, CallSession.Format(panels.Call.Elapsed), alpha);
			break;
		case LiveActivity.Recording:
		{
			ObsState obs = panels.Obs;
			float num2 = (ReduceMotion ? 1f : (0.7f + 0.3f * (float)Math.Abs(Math.Sin(seconds * Math.PI))));
			_fill.Color = MutedRed.WithAlpha((byte)(255f * alpha * num2));
			canvas.DrawCircle(midX, num, 5f, _fill);
			double num3 = (obs.Streaming ? obs.StreamingSince : obs.RecordingSince);
			DrawUprightTime(canvas, island, CallSession.Format(TimeSpan.FromSeconds(Math.Max(0.0, seconds - num3))), alpha);
			break;
		}
		case LiveActivity.Download:
			DrawDownloadGlyph(canvas, midX, num, 8f, alpha);
			break;
		case LiveActivity.Export:
			DrawFilmGlyph(canvas, midX, num, 8f, alpha);
			break;
		case LiveActivity.Agent:
		{
			AgentSession lead = panels.Agents.Lead;
			if ((object)lead != null)
			{
				DrawAgentAvatar(canvas, SKRect.Create(midX - 8f, num - 8f, 16f, 16f), lead, finished: false, alpha, badge: false, panels.Agents.Now, stepped: true);
			}
			break;
		}
		default:
			if (panels.Timer.IsActive)
			{
				PomodoroTimer timer = panels.Timer;
				DrawTimerRing(canvas, midX, num, 8f, timer.Progress(panels.TimerNow), alpha, timer.Phase == TimerPhase.Break);
				DrawUprightTime(canvas, island, PomodoroTimer.Format(timer.Remaining(panels.TimerNow)), alpha);
			}
			break;
		}
	}

	private void DrawUprightTime(SKCanvas canvas, SKRect island, string time, float alpha)
	{
		int num = time.LastIndexOf(':');
		string text;
		string text2;
		if (num <= 0)
		{
			text = "";
			text2 = time;
		}
		else
		{
			string text3 = time.Substring(0, num);
			string text4 = time.Substring(num);
			text = text4;
			text2 = text3;
		}
		float num2 = island.MidY + 4f;
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, text2, island.MidX, num2 - 2f, SKTextAlign.Center, _monoFont, _text);
		if (text.Length != 0)
		{
			_text.Color = Secondary(153, alpha);
			Text(canvas, text, island.MidX, num2 + 13f, SKTextAlign.Center, _monoFont, _text);
		}
	}

	private void DrawTrialUpright(SKCanvas canvas, SKRect island, float alpha)
	{
		SKImage value = Logo.Value;
		if (value != null)
		{
			SKRect dest = SKRect.Create(island.MidX - 10f, island.Top + island.Width / 2f - 10f, 20f, 20f);
			canvas.DrawImage(value, dest, ArtSampling, ImagePaint(Paper.WithAlpha((byte)(255f * alpha))));
		}
	}

	private void DrawUprightLevel(SKCanvas canvas, SKRect island, float alpha, LucideIcon icon, float level)
	{
		byte alpha2 = (byte)(255f * alpha);
		float midX = island.MidX;
		Lucide.Draw(canvas, icon, midX, island.Top + island.Width / 2f, 18f, Paper.WithAlpha(alpha2));
		SKRect rect = new SKRect(midX - 3f, island.Top + island.Width, midX + 3f, island.Bottom - island.Width / 2f + 2f);
		_fill.Color = TrackColor.WithAlpha((byte)(51f * alpha));
		canvas.DrawRoundRect(rect, 3f, _fill);
		if (!(level <= 0f))
		{
			_fill.Color = Accent.WithAlpha(alpha2);
			canvas.DrawRoundRect(new SKRect(rect.Left, rect.Bottom - rect.Height * Math.Clamp(level, 0f, 1f), rect.Right, rect.Bottom), 3f, _fill);
		}
	}

	public void ReloadFonts()
	{
		_shaper?.Dispose();
		_shaper = null;
		ForgetText();
		ForgetFallbacks();
		DisposeFonts();
		DisposeDayClock(picture: false);
		// One face: Inter (as in Settings) whenever it covers the language, else Segoe UI. Numbers use the
		// same face with tabular figures; only code gets a monospace face.
		string family = PickTypeface();
		bool flag = UsesBrandType();
		_titleFont = (flag ? BrandFont(SKFontStyleWeight.SemiBold, _m.TitleSize) : MakeFont(family, SKFontStyleWeight.SemiBold, _m.TitleSize));
		_subtitleFont = (flag ? BrandFont(SKFontStyleWeight.Normal, _m.SubtitleSize) : MakeFont(family, SKFontStyleWeight.Normal, _m.SubtitleSize));
		_clockFont = (flag ? BrandFont(SKFontStyleWeight.Medium, _m.ClockSize) : MakeFont(family, SKFontStyleWeight.Medium, _m.ClockSize));
		_bigFont = (flag ? BrandFont(SKFontStyleWeight.SemiBold, 26f) : MakeFont(family, SKFontStyleWeight.SemiBold, 26f));
		_noticeTitleFont = (flag ? BrandFont(SKFontStyleWeight.SemiBold, 13f) : MakeFont(family, SKFontStyleWeight.SemiBold, 13f));
		_noticeBodyFont = (flag ? BrandFont(SKFontStyleWeight.Normal, 12f) : MakeFont(family, SKFontStyleWeight.Normal, 12f));
		_shaped = Loc.Current.Shaped;
		if (_shaped)
		{
			_shaper = new SKShaper(_titleFont.Typeface);
		}
		_tabular.Clear();
		_figureWidths.Clear();
		bool numbers = !_shaped && BrandFonts.Inter(SKFontStyleWeight.Medium) != null;
		_monoFont = (numbers ? BrandFont(SKFontStyleWeight.Medium, _m.ClockSize) : _clockFont);
		_valueMonoFont = (numbers ? BrandFont(SKFontStyleWeight.Medium, _m.SubtitleSize) : _subtitleFont);
		_bigMonoFont = (numbers ? BrandFont(SKFontStyleWeight.SemiBold, 26f) : _bigFont);
		if (numbers)
		{
			_tabular.Add(_monoFont);
			_tabular.Add(_valueMonoFont);
			_tabular.Add(_bigMonoFont);
		}
		SKTypeface? code = (_shaped ? null : BrandFonts.GeistMono(SKFontStyleWeight.Medium));
		_codeFont = ((code != null) ? new SKFont(code, _m.ClockSize)
		{
			Subpixel = true,
			Edging = SKFontEdging.Antialias
		} : _clockFont);
	}

	private void ForgetFallbacks()
	{
		ForgetText();
		foreach (SKShaper value in _fallbackShapers.Values)
		{
			value.Dispose();
		}
		_fallbackShapers.Clear();
		foreach (SKFont value2 in _fallbackFonts.Values)
		{
			value2.Dispose();
		}
		_fallbackFonts.Clear();
		HashSet<SKTypeface> seen = new HashSet<SKTypeface>(ReferenceEqualityComparer.Instance);
		foreach (SKTypeface? face in _fallbackFaces.Values)
		{
			if (face != null && seen.Add(face))
			{
				face.Dispose();
			}
		}
		_fallbackFaces.Clear();
		_ellipsized.Clear();
		_wrapped.Clear();
		_wrappedLines.Clear();
	}

	private void DisposeFonts()
	{
		if (_titleFont != null)
		{
			if (_monoFont != _clockFont)
			{
				_monoFont.Dispose();
			}
			if (_bigMonoFont != _bigFont)
			{
				_bigMonoFont.Dispose();
			}
			if (_valueMonoFont != _subtitleFont)
			{
				_valueMonoFont.Dispose();
			}
			if (_codeFont != null && _codeFont != _clockFont)
			{
				_codeFont.Dispose();
			}
			_noticeTitleFont?.Dispose();
			_noticeBodyFont?.Dispose();
			_titleFont.Dispose();
			_subtitleFont.Dispose();
			_clockFont.Dispose();
			_bigFont.Dispose();
		}
	}

	private static bool UsesBrandType()
	{
		return BrandFonts.InterForUi(SKFontStyleWeight.Normal) != null;
	}

	// Grey-scale antialiasing everywhere: the island is a transparent layered window, where ClearType's
	// colour fringes show against whatever is behind it.
	private static SKFont BrandFont(SKFontStyleWeight weight, float size)
	{
		return new SKFont(BrandFonts.Inter(weight) ?? BrandFonts.Inter(SKFontStyleWeight.Normal), size)
		{
			Subpixel = true,
			Edging = SKFontEdging.Antialias
		};
	}

	private static string PickTypeface()
	{
		string text = PickFamily("Segoe UI Variable Text", "Segoe UI");
		int sampleCodepoint = Loc.SampleCodepoint;
		if (sampleCodepoint == 65)
		{
			return text;
		}
		SKFontManager sKFontManager = SKFontManager.Default;
		using SKTypeface sKTypeface = SKTypeface.FromFamilyName(text);
		if (sKTypeface != null && sKTypeface.ContainsGlyph(sampleCodepoint))
		{
			return text;
		}
		using SKTypeface sKTypeface2 = sKFontManager.MatchCharacter(text, SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright, null, sampleCodepoint);
		return sKTypeface2?.FamilyName ?? text;
	}

	private static SKFont MakeFont(string family, SKFontStyleWeight weight, float size)
	{
		return new SKFont(SKTypeface.FromFamilyName(family, weight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright), size)
		{
			Subpixel = true,
			Edging = SKFontEdging.Antialias
		};
	}

	private static string PickFamily(params string[] candidates)
	{
		SKFontManager sKFontManager = SKFontManager.Default;
		foreach (string text in candidates)
		{
			using SKTypeface sKTypeface = sKFontManager.MatchFamily(text);
			if (sKTypeface != null && string.Equals(sKTypeface.FamilyName, text, StringComparison.OrdinalIgnoreCase))
			{
				return text;
			}
		}
		return candidates[^1];
	}

	private bool Covered(string text, SKFont font)
	{
		if (_covered.TryGetValue((text, font.Typeface), out var value))
		{
			return value;
		}
		value = true;
		foreach (Rune item in text.EnumerateRunes())
		{
			if (item.Value > 127 && !font.Typeface.ContainsGlyph(item.Value) && !TextLayout.IsJoiner(item))
			{
				value = false;
				break;
			}
		}
		if (_covered.Count > 2000)
		{
			_covered.Clear();
		}
		_covered[(text, font.Typeface)] = value;
		return value;
	}

	private SKFont? FallbackFont(int codepoint, SKFont font)
	{
		string familyName = font.Typeface.FamilyName;
		int fontWeight = font.Typeface.FontWeight;
		if (!_fallbackFaces.TryGetValue((codepoint, familyName, fontWeight), out SKTypeface value))
		{
			SKTypeface sKTypeface = SKFontManager.Default.MatchCharacter(familyName, (SKFontStyleWeight)fontWeight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright, null, codepoint);
			if (sKTypeface != null && sKTypeface.ContainsGlyph(codepoint))
			{
				value = sKTypeface;
			}
			else
			{
				sKTypeface?.Dispose();
				value = null;
			}
			_fallbackFaces[(codepoint, familyName, fontWeight)] = value;
		}
		if (value == null)
		{
			return null;
		}
		(string, int, float) key = (value.FamilyName, value.FontWeight, font.Size);
		if (!_fallbackFonts.TryGetValue(key, out SKFont value2))
		{
			value2 = new SKFont(value, font.Size)
			{
				Subpixel = true,
				Edging = SKFontEdging.Antialias
			};
			_fallbackFonts[key] = value2;
		}
		return value2;
	}

	private SKShaper ShaperFor(SKTypeface face)
	{
		if (!_fallbackShapers.TryGetValue(face, out SKShaper value))
		{
			value = new SKShaper(face);
			_fallbackShapers[face] = value;
		}
		return value;
	}

	private static void AddRun(SKTextBlobBuilder builder, SKShaper.Result shaped, SKFont font, float left)
	{
		if (shaped.Codepoints.Length != 0)
		{
			SKPositionedRunBuffer sKPositionedRunBuffer = builder.AllocatePositionedRun(font, shaped.Codepoints.Length, null);
			Span<ushort> glyphs = sKPositionedRunBuffer.Glyphs;
			Span<SKPoint> positions = sKPositionedRunBuffer.Positions;
			for (int i = 0; i < shaped.Codepoints.Length; i++)
			{
				glyphs[i] = (ushort)shaped.Codepoints[i];
				positions[i] = new SKPoint(left + shaped.Points[i].X, shaped.Points[i].Y);
			}
		}
	}

	private TextShape ShapeOf(string text, SKFont font)
	{
		if (_textShapes.TryGetValue((text, font), out var value))
		{
			return value;
		}
		TextShape textShape = MakeShape(text, font);
		if (_textShapes.Count >= 768)
		{
			ForgetText();
		}
		_textShapes[(text, font)] = textShape;
		return textShape;
	}

	private TextShape MakeShape(string text, SKFont font)
	{
		if (Bidi.HasRightToLeft(text) || !Covered(text, font))
		{
			if (_fallbackFaces.Count > 2000)
			{
				ForgetFallbacks();
			}
			var (blob, width) = TextLayout.Build(text, font, FallbackFont, ShaperFor);
			return new TextShape(blob, width);
		}
		if (TabularText(text, font))
		{
			return TabularShape(text, font);
		}
		if (!_shaped || _shaper == null)
		{
			return new TextShape(SKTextBlob.Create(text, font), font.MeasureText(text));
		}
		SKShaper.Result result = _shaper.Shape(text, font);
		using SKTextBlobBuilder sKTextBlobBuilder = new SKTextBlobBuilder();
		AddRun(sKTextBlobBuilder, result, font, 0f);
		return new TextShape(sKTextBlobBuilder.Build(), result.Width);
	}

	private bool TabularText(string text, SKFont font)
	{
		if (!_tabular.Contains(font))
		{
			return false;
		}
		foreach (char c in text)
		{
			if (c >= '0' && c <= '9')
			{
				return true;
			}
		}
		return false;
	}

	private float FigureWidth(SKFont font)
	{
		if (!_figureWidths.TryGetValue(font, out float width))
		{
			width = 0f;
			for (char c = '0'; c <= '9'; c++)
			{
				width = MathF.Max(width, font.MeasureText(c.ToString()));
			}
			_figureWidths[font] = width;
		}
		return width;
	}

	// Tabular figures without OpenType features: every digit takes the widest digit's advance and sits
	// centred in it, so clocks, percentages and counters keep their width as the numbers change.
	private TextShape TabularShape(string text, SKFont font)
	{
		int count = 0;
		foreach (Rune _ in text.EnumerateRunes())
		{
			count++;
		}
		ushort[] glyphs = new ushort[count];
		bool[] digit = new bool[count];
		int i = 0;
		foreach (Rune rune in text.EnumerateRunes())
		{
			glyphs[i] = font.GetGlyph(rune.Value);
			digit[i] = rune.Value >= 48 && rune.Value <= 57;
			i++;
		}
		float[] widths = font.GetGlyphWidths(glyphs);
		float cell = FigureWidth(font);
		using SKTextBlobBuilder builder = new SKTextBlobBuilder();
		SKPositionedRunBuffer run = builder.AllocatePositionedRun(font, count, null);
		Span<ushort> runGlyphs = run.Glyphs;
		Span<SKPoint> positions = run.Positions;
		float x = 0f;
		for (int k = 0; k < count; k++)
		{
			runGlyphs[k] = glyphs[k];
			if (digit[k])
			{
				positions[k] = new SKPoint(x + (cell - widths[k]) / 2f, 0f);
				x += cell;
			}
			else
			{
				positions[k] = new SKPoint(x, 0f);
				x += widths[k];
			}
		}
		return new TextShape(builder.Build(), x);
	}

	private void ForgetText()
	{
		foreach (TextShape value in _textShapes.Values)
		{
			value.Blob?.Dispose();
		}
		_textShapes.Clear();
	}

	private void Text(SKCanvas canvas, string text, float x, float y, SKTextAlign align, SKFont font, SKPaint paint)
	{
		if (!string.IsNullOrEmpty(text))
		{
			TextShape textShape = ShapeOf(text, font);
			if (textShape.Blob != null)
			{
				float x2 = align switch
				{
					SKTextAlign.Center => x - textShape.Width / 2f, 
					SKTextAlign.Right => x - textShape.Width, 
					_ => x, 
				};
				canvas.DrawText(textShape.Blob, x2, y, paint);
			}
		}
	}

	private float Measure(SKFont font, string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return 0f;
		}
		if (_textShapes.TryGetValue((text, font), out var value))
		{
			return value.Width;
		}
		if (Bidi.HasRightToLeft(text) || !Covered(text, font))
		{
			if (_fallbackFaces.Count > 2000)
			{
				ForgetFallbacks();
			}
			return TextLayout.Measure(text, font, FallbackFont, ShaperFor);
		}
		if (TabularText(text, font))
		{
			return ShapeOf(text, font).Width;
		}
		if (!_shaped || _shaper == null)
		{
			return font.MeasureText(text);
		}
		return _shaper.Shape(text, font).Width;
	}

	private string Ellipsize(string text, SKFont font, float maxWidth)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text;
		}
		(string, SKFont, int) key = (text, font, (int)MathF.Round(maxWidth * 4f));
		if (_ellipsized.TryGetValue(key, out string value))
		{
			return value;
		}
		value = EllipsizeCore(text, font, maxWidth);
		if (_ellipsized.Count > 512)
		{
			_ellipsized.Clear();
		}
		_ellipsized[key] = value;
		return value;
	}

	private string EllipsizeCore(string text, SKFont font, float maxWidth)
	{
		if (text.Length > 240)
		{
			text = text.Substring(0, 240);
		}
		else if (Measure(font, text) <= maxWidth)
		{
			return text;
		}
		float num = Measure(font, "…");
		int num2 = 0;
		int num3 = text.Length + 1;
		while (num3 - num2 > 1)
		{
			int num4 = (num2 + num3) / 2;
			if (Measure(font, text.Substring(0, num4)) + num <= maxWidth)
			{
				num2 = num4;
			}
			else
			{
				num3 = num4;
			}
		}
		int num5 = num2;
		if (num5 > 0 && char.IsHighSurrogate(text[num5 - 1]))
		{
			num5--;
		}
		if (num5 > 0)
		{
			return text.Substring(0, num5).TrimEnd() + "…";
		}
		return "…";
	}

	private void DrawTickerStrip(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		float num = island.Bottom - 12f - _m.TickerStripHeight / 2f + 4f;
		float num2 = island.Left + 16f;
		float num3 = island.Right - 16f;
		if (panels.Ticker.Count == 0)
		{
			_text.Color = Secondary(128, alpha);
			Text(canvas, (panels.TickerStatus.Length > 0) ? panels.TickerStatus : Loc.T("Loading prices"), (num2 + num3) / 2f, num, SKTextAlign.Center, _clockFont, _text);
			return;
		}
		List<(Quote, string, string, float)> list = new List<(Quote, string, string, float)>();
		float num4 = 0f;
		foreach (Quote item in panels.Ticker)
		{
			string text = Ticker.FormatPrice(item.Price);
			string text2 = ((item.ChangePercent >= 0.0) ? "▲ " : "▼ ") + Math.Abs(item.ChangePercent).ToString("0.0", CultureInfo.InvariantCulture) + "%";
			float num5 = Measure(_clockFont, item.Symbol) + 5f + Measure(_monoFont, text) + 5f + Measure(_monoFont, text2);
			list.Add((item, text, text2, num5));
			num4 += num5 + 18f;
		}
		num4 -= 18f;
		float num6 = num3 - num2;
		if (num4 <= num6 || ReduceMotion)
		{
			float num7 = (num2 + num3) / 2f - MathF.Min(num4, num6) / 2f;
			{
				foreach (var item2 in list)
				{
					if (num7 + item2.Item4 > num3 + 0.5f)
					{
						break;
					}
					num7 = DrawQuote(canvas, item2.Item1, item2.Item2, item2.Item3, num7, num, alpha) + 18f;
				}
				return;
			}
		}
		float num8 = num4 + 36f;
		_tickerScroll = (_tickerScroll + _frameDt * 24f) % num8;
		KeepLive();
		SKRect sKRect = new SKRect(num2, num - 14f, num3, num + 6f);
		canvas.Save();
		canvas.ClipRect(sKRect);
		canvas.SaveLayer(sKRect, null);
		for (int i = 0; i < 2; i++)
		{
			float num9 = num2 - _tickerScroll + (float)i * num8;
			foreach (var item3 in list)
			{
				if (num9 > num3)
				{
					break;
				}
				if (num9 + item3.Item4 >= num2)
				{
					DrawQuote(canvas, item3.Item1, item3.Item2, item3.Item3, num9, num, alpha);
				}
				num9 += item3.Item4 + 18f;
			}
		}
		if (_tickerShader == null || _tickerFor != (num2, num3))
		{
			_tickerShader?.Dispose();
			_colors4[0] = SKColors.Transparent;
			_colors4[1] = SKColors.Black;
			_colors4[2] = SKColors.Black;
			_colors4[3] = SKColors.Transparent;
			_tickerShader = SKShader.CreateLinearGradient(new SKPoint(num2, 0f), new SKPoint(num3, 0f), _colors4, TickerFadeStops, SKShaderTileMode.Clamp);
			_tickerFor = (num2, num3);
		}
		_dstInPaint.Shader = _tickerShader;
		try
		{
			canvas.DrawRect(sKRect, _dstInPaint);
		}
		finally
		{
			_dstInPaint.Shader = null;
		}
		canvas.Restore();
		canvas.Restore();
	}

	private float DrawQuote(SKCanvas canvas, Quote quote, string price, string change, float x, float y, float alpha)
	{
		_text.Color = Secondary(153, alpha);
		Text(canvas, quote.Symbol, x, y, SKTextAlign.Left, _clockFont, _text);
		x += Measure(_clockFont, quote.Symbol) + 5f;
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		Text(canvas, price, x, y, SKTextAlign.Left, _monoFont, _text);
		x += Measure(_monoFont, price) + 5f;
		_text.Color = ((quote.ChangePercent >= 0.0) ? Up : Down).WithAlpha((byte)(224f * alpha));
		Text(canvas, change, x, y, SKTextAlign.Left, _monoFont, _text);
		return x + Measure(_monoFont, change);
	}

	private void DrawTiles(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		SKRect sKRect = new SKRect(island.Left + 16f, island.Top + 28f, island.Right - 16f, island.Bottom - 12f);
		IReadOnlyList<Tile> tiles = panels.Tiles;
		if (tiles.Count == 0)
		{
			FitTo(island, sKRect.Top + 48f);
			_text.Color = Secondary(170, alpha);
			Text(canvas, Loc.T("No tiles right now"), sKRect.MidX, sKRect.Top + 26f, SKTextAlign.Center, _subtitleFont, _text);
			return;
		}
		int num = Math.Clamp((tiles.Count + 1) / 2, 1, 4);
		FitTo(island, sKRect.Top + (float)num * 56f + (float)(num - 1) * 8f);
		float num2 = (sKRect.Width - 8f) / 2f;
		float num3 = (sKRect.Height - 8f * (float)(num - 1)) / (float)num;
		for (int i = 0; i < tiles.Count && i < num * 2; i++)
		{
			SKRect rect = SKRect.Create(sKRect.Left + (float)(i % 2) * (num2 + 8f), sKRect.Top + (float)(i / 2) * (num3 + 8f), num2, num3);
			DrawTile(canvas, rect, tiles[i], alpha);
		}
	}

	private void DrawTile(SKCanvas canvas, SKRect rect, Tile tile, float alpha)
	{
		byte alpha2 = (byte)(255f * alpha);
		SKColor sKColor = tile.State switch
		{
			TileState.Good => TileGood, 
			TileState.Warn => TileWarn, 
			TileState.Bad => TileBad, 
			_ => Accent, 
		};
		// Flat: white 7% over the surface. State is a 6-dip dot and the value in the state's colour.
		using SKRoundRect rect2 = new SKRoundRect(rect, Round(16f));
		_fill.Color = SKColors.White.WithAlpha((byte)(18f * alpha));
		canvas.DrawRoundRect(rect2, _fill);
		float num = rect.Left + 12f;
		float num2 = rect.Right - 12f;
		bool flag = rect.Height >= 52f;
		float num3 = rect.Top + (flag ? 20f : (rect.Height / 2f + 4f));
		float num4 = num;
		if (tile.State != TileState.Neutral)
		{
			_fill.Color = sKColor.WithAlpha(alpha2);
			canvas.DrawCircle(num + 3f, num3 - 4f, 3f, _fill);
			num4 += 12f;
		}
		bool flag2 = tile.Value.Length > 0;
		if (flag2)
		{
			bool flag3 = char.IsDigit(tile.Value[0]);
			if (!flag3)
			{
				bool flag4;
				switch (tile.Value[0])
				{
				case '$':
				case '+':
				case '-':
				case '.':
				case '£':
				case '€':
					flag4 = true;
					break;
				default:
					flag4 = false;
					break;
				}
				flag3 = flag4;
			}
			flag2 = flag3;
		}
		bool num5 = flag2;
		SKFont font = ((!num5) ? (flag ? _subtitleFont : _clockFont) : (flag ? _valueMonoFont : _monoFont));
		SKColor color = ((tile.State == TileState.Neutral) ? Paper : sKColor);
		float num6 = DrawRollingValue(canvas, tile, num2, num3, font, color, alpha);
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		Text(canvas, Ellipsize(tile.Title, _clockFont, num2 - num6 - 8f - num4), num4, num3, SKTextAlign.Left, _clockFont, _text);
		if (flag && tile.Detail.Length > 0)
		{
			_text.Color = Secondary(128, alpha);
			Text(canvas, Ellipsize(tile.Detail, _clockFont, num2 - num), num, num3 + 17f, SKTextAlign.Left, _clockFont, _text);
		}
		float? progress = tile.Progress;
		if (!progress.HasValue)
		{
			return;
		}
		float valueOrDefault = progress.GetValueOrDefault();
		SKRect rect3 = SKRect.Create(num, rect.Bottom - 12f, num2 - num, 5f);
		_fill.Color = SKColors.White.WithAlpha((byte)(20f * alpha));
		canvas.DrawRoundRect(rect3, 2.5f, _fill);
		SKRect rect4 = SKRect.Create(rect3.Left, rect3.Top, rect3.Width * Math.Clamp(valueOrDefault, 0f, 1f), rect3.Height);
		if (!(rect4.Width > 0.5f))
		{
			return;
		}
		// A flat bar; no moving shine.
		_fill.Color = ((tile.State == TileState.Neutral) ? Paper : sKColor).WithAlpha(alpha2);
		canvas.DrawRoundRect(rect4, 2.5f, _fill);
	}

	private float DrawRollingValue(SKCanvas canvas, Tile tile, float right, float baseline, SKFont font, SKColor color, float alpha)
	{
		if (!_tileValues.TryGetValue(tile.Id, out (string, string, double) value))
		{
			value = (tile.Value, tile.Value, double.NegativeInfinity);
		}
		if (value.Item2 != tile.Value)
		{
			value = (value.Item2, tile.Value, ReduceMotion ? double.NegativeInfinity : _frameSeconds);
		}
		_tileValues[tile.Id] = value;
		if (_tileValues.Count > 64)
		{
			_tileValues.Clear();
		}
		float num = (float)((_frameSeconds - value.Item3) / 0.3499999940395355);
		float num2 = Measure(font, tile.Value);
		if (num >= 0f && num < 1f)
		{
			Animating = true;
			float num3 = 1f - (1f - num) * (1f - num);
			float num4 = font.Size * 1.1f;
			canvas.Save();
			canvas.ClipRect(new SKRect(right - MathF.Max(num2, Measure(font, value.Item1)) - 2f, baseline - font.Size - 2f, right + 2f, baseline + 5f));
			_text.Color = color.WithAlpha((byte)(255f * (1f - num3) * alpha));
			Text(canvas, value.Item1, right, baseline - num4 * num3, SKTextAlign.Right, font, _text);
			_text.Color = color.WithAlpha((byte)(255f * num3 * alpha));
			Text(canvas, tile.Value, right, baseline + num4 * (1f - num3), SKTextAlign.Right, font, _text);
			canvas.Restore();
			return num2;
		}
		_text.Color = color.WithAlpha((byte)(255f * alpha));
		Text(canvas, tile.Value, right, baseline, SKTextAlign.Right, font, _text);
		return num2;
	}

	private void DrawTrialEnded(SKCanvas canvas, SKRect island, float alpha)
	{
		byte alpha2 = (byte)(255f * alpha);
		SKRect dest = SKRect.Create(island.Left + 18f, island.Top + 18f, 36f, 36f);
		SKImage value = Logo.Value;
		if (value != null)
		{
			canvas.DrawImage(value, dest, ArtSampling, ImagePaint(Paper.WithAlpha(alpha2)));
		}
		float num = dest.Right + 12f;
		float num2 = island.Right - 18f;
		_text.Color = Paper.WithAlpha(alpha2);
		string text = (LockedNotFromStore ? Loc.T("Not from the Microsoft Store.") : Loc.T("Your trial has ended."));
		string text2 = (LockedNotFromStore ? Loc.T("Get it there. Your shelf and pins are still here.") : Loc.T("Your shelf files and pinned clips are still here."));
		Text(canvas, Ellipsize(text, _titleFont, num2 - num), num, island.Top + 34f, SKTextAlign.Left, _titleFont, _text);
		_text.Color = Secondary(153, alpha);
		Text(canvas, Ellipsize(text2, _subtitleFont, num2 - num), num, island.Top + 54f, SKTextAlign.Left, _subtitleFont, _text);
		string text3 = (LockedNotFromStore ? Loc.T("Get it in the Store") : ((TrialPrice.Length > 0) ? Loc.T("Buy once, {0}", TrialPrice) : Loc.T("Buy")));
		string text4 = Loc.T("Open my shelf");
		float num3 = num2 - num - 8f;
		float num4 = Measure(_subtitleFont, text3) + 28f;
		float num5 = Measure(_subtitleFont, text4) + 28f;
		if (num4 + num5 > num3)
		{
			num4 = (num5 = num3 / 2f);
		}
		float y = island.Bottom - 18f - 26f;
		SKRect rect = SKRect.Create(num, y, num4, 26f);
		SKRect rect2 = SKRect.Create(rect.Right + 8f, y, num5, 26f);
		DrawTrialButton(canvas, rect, text3, IslandHit.TrialBuy, primary: true, alpha);
		DrawTrialButton(canvas, rect2, text4, IslandHit.TrialShelf, primary: false, alpha);
	}

	private void DrawTrialPill(SKCanvas canvas, SKRect island, float alpha)
	{
		SKRect dest = SKRect.Create(island.Left + 12f, island.MidY - 10f, 20f, 20f);
		SKImage value = Logo.Value;
		if (value != null)
		{
			canvas.DrawImage(value, dest, ArtSampling, ImagePaint(Paper.WithAlpha((byte)(255f * alpha))));
		}
		float num = dest.Right + 8f;
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		string text = (LockedNotFromStore ? Loc.T("Not from Store") : Loc.T("Trial ended"));
		Text(canvas, Ellipsize(text, _subtitleFont, island.Right - 14f - num), num, island.MidY + 5f, SKTextAlign.Left, _subtitleFont, _text);
	}

	private void DrawTrialButton(SKCanvas canvas, SKRect rect, string label, IslandHit hit, bool primary, float alpha)
	{
		_fill.Color = (primary ? Accent : ChipColor).WithAlpha((byte)((float)(primary ? 255 : 46) * alpha));
		canvas.DrawRoundRect(rect, Round(rect.Height / 2f), _fill);
		_text.Color = (primary ? Theme.OnAccent : Paper).WithAlpha((byte)((float)(primary ? 255 : 230) * alpha));
		Text(canvas, Ellipsize(label, _subtitleFont, rect.Width - 14f), rect.MidX, rect.MidY + 4.5f, SKTextAlign.Center, _subtitleFont, _text);
		AddHit(hit, rect);
	}

	internal IslandRenderer CreateWarmUpTwin()
	{
		return new IslandRenderer(_m)
		{
			Theme = Theme,
			HighContrast = HighContrast,
			ReduceMotion = ReduceMotion,
			RoundedBars = RoundedBars,
			NetworkInBits = NetworkInBits,
			TemperatureInFahrenheit = TemperatureInFahrenheit,
			StripBars = StripBars,
			Side = Side,
			OpenScale = OpenScale,
			ProgressBar = ProgressBar,
			AlbumBackground = AlbumBackground,
			ShareEnabled = ShareEnabled
		};
	}

	private void DrawWeb(SKCanvas canvas, SKRect island, float alpha, PanelContent panels)
	{
		SKRect sKRect = new SKRect(island.Left + 16f, island.Top + 28f, island.Right - 16f, island.Bottom - 12f);
		WebState web = panels.Web;
		SKPoint? layoutPointer = LayoutPointer;
		// Sites only (name and icon); "add a site" is a "+" icon button in the foot row, and the card
		// ends 16 dip under that row.
		float num = (sKRect.Width - 12f) / 3f;
		int addIndex = -1;
		_webShown.Clear();
		for (int i = 0; i < web.Tiles.Count; i++)
		{
			if (web.Tiles[i].Site.Key == WebPlayer.AddSite.Key)
			{
				addIndex = i;
			}
			else
			{
				_webShown.Add(i);
			}
		}
		int rows = Math.Min(3, (_webShown.Count + 2) / 3);
		int num2 = Math.Max(1, (int)((sKRect.Height - 28f + 6f) / 52f));
		int num3 = Math.Min(_webShown.Count, num2 * 3);
		FitTo(island, (rows == 0) ? (sKRect.Top + 40f) : (sKRect.Top + (float)rows * 52f - 6f + 26f));
		for (int j = 0; j < num3; j++)
		{
			int i = _webShown[j];
			SKRect rect = SKRect.Create(sKRect.Left + (float)(j % 3) * (num + 6f), sKRect.Top + (float)(j / 3) * 52f, num, 46f);
			WebTile webTile = web.Tiles[i];
			bool flag = web.Alive && web.ActiveKey == webTile.Site.Key;
			DrawWebTile(canvas, rect, webTile, i, flag, flag && web.Alive, alpha, layoutPointer);
		}
		// No sales copy: a quiet "+ Add site" control, and a status word only while a site plays.
		float num4 = island.Bottom - 20f;
		float num5 = sKRect.Left;
		if (web.Alive)
		{
			num5 = DrawPillButton(canvas, num5, num4, web.Open ? Loc.T("Hide") : Loc.T("Show"), null, lit: false, IslandHit.WebHide, alpha, layoutPointer) + 6f;
			num5 = DrawPillButton(canvas, num5, num4, Loc.T("Stop"), null, lit: false, IslandHit.WebStop, alpha, layoutPointer) + 10f;
		}
		float num6 = sKRect.Right;
		if (addIndex >= 0)
		{
			string add = Loc.T("Add site");
			num6 = DrawQuietButton(canvas, sKRect.Right - (Measure(_clockFont, add) + 36f), num4, add, LucideIcon.Plus, on: false, IslandHit.WebTile, alpha, layoutPointer, addIndex) - 8f;
			num6 -= Measure(_clockFont, add) + 36f;
		}
		if (web.Alive)
		{
			_text.Color = Secondary(128, alpha);
			Text(canvas, Ellipsize(Loc.T("Playing in the background."), _clockFont, MathF.Max(0f, num6 - num5)), num5, num4 + 4f, SKTextAlign.Left, _clockFont, _text);
		}
	}

	private readonly List<int> _webShown = new List<int>();

	private SKColor SiteTint(WebTile tile)
	{
		switch (tile.Site.Key)
		{
		case "youtube":
		case "ytmusic":
			return YouTubeRed;
		case "spotify":
			return SpotifyGreen;
		default:
			return IconTint(tile.Icon, new SKColor(142, 155, 174));
		}
	}

	private void DrawWebTile(SKCanvas canvas, SKRect rect, WebTile tile, int index, bool active, bool playing, float alpha, SKPoint? pointer)
	{
		byte alpha2 = (byte)(255f * alpha);
		float num = HoverK(IslandHit.WebTile, Over(pointer, rect), index);
		using SKRoundRect rect2 = new SKRoundRect(rect, Round(14f));
		if (tile.Site.Key == WebPlayer.AddSite.Key)
		{
			_stroke.StrokeWidth = 1.2f;
			_stroke.PathEffect = Dash4_4;
			_stroke.Color = Paper.WithAlpha((byte)((51f + 48f * num) * alpha));
			canvas.DrawRoundRect(rect2, _stroke);
			_stroke.PathEffect = null;
			string text = Loc.T("Add a site");
			float num2 = Measure(_clockFont, text) + 20f;
			Lucide.Draw(canvas, LucideIcon.Plus, rect.MidX - num2 / 2f + 6f, rect.MidY, 14f, Paper.WithAlpha((byte)((144f + 80f * num) * alpha)));
			_text.Color = Paper.WithAlpha((byte)((176f + 64f * num) * alpha));
			Text(canvas, text, rect.MidX - num2 / 2f + 20f, rect.MidY + 4f, SKTextAlign.Left, _clockFont, _text);
			AddHit(IslandHit.WebTile, rect, index);
			return;
		}
		// Flat: white 7% over the surface (a touch more on hover), no coloured glow.
		SKColor sKColor = SiteTint(tile);
		_fill.Color = SKColors.White.WithAlpha((byte)((18f + 10f * num) * alpha));
		canvas.DrawRoundRect(rect2, _fill);
		if (active)
		{
			_stroke.StrokeWidth = 1.5f;
			_stroke.Color = sKColor.WithAlpha((byte)(224f * alpha));
			canvas.DrawRoundRect(SKRect.Inflate(rect, -0.75f, -0.75f), Round(13.25f), _stroke);
		}
		AddHit(IslandHit.WebTile, rect, index);
		SKRect sKRect = SKRect.Create(rect.Left + 10f, rect.MidY - 15f, 30f, 30f);
		SKImage icon = tile.Icon;
		if (icon != null && Math.Min(icon.Width, icon.Height) >= 48)
		{
			canvas.Save();
			canvas.ClipRoundRect(sKRect, Round(9f), SKClipOperation.Intersect, antialias: true);
			_fill.Color = SKColors.White.WithAlpha(alpha2);
			canvas.DrawRect(sKRect, _fill);
			canvas.DrawImage(icon, CoverFit(icon, sKRect), ArtSampling, ImagePaint(SKColors.White.WithAlpha(alpha2)));
			canvas.Restore();
			_stroke.StrokeWidth = 1f;
			_stroke.Color = SKColors.White.WithAlpha((byte)(34f * alpha));
			canvas.DrawRoundRect(SKRect.Inflate(sKRect, -0.5f, -0.5f), Round(8.5f), _stroke);
		}
		else
		{
			_fill.Color = Theme.Pill.WithAlpha((byte)(176f * alpha));
			canvas.DrawRoundRect(sKRect, Round(9f), _fill);
			SKRect sKRect2 = SKRect.Inflate(sKRect, -5f, -5f);
			SKImage icon2 = tile.Icon;
			if (icon2 != null)
			{
				canvas.Save();
				canvas.ClipRoundRect(sKRect2, 5f, SKClipOperation.Intersect, antialias: true);
				canvas.DrawImage(icon2, CoverFit(icon2, sKRect2), ArtSampling, ImagePaint(SKColors.White.WithAlpha(alpha2)));
				canvas.Restore();
			}
			else
			{
				DrawSiteGlyph(canvas, sKRect2, tile.Site.Key, alpha);
			}
		}
		float num3 = sKRect.Right + 8f;
		bool flag = Over(pointer, rect);
		float num4 = rect.Right - ((tile.Pinned && (flag || num > 0.02f)) ? 22f : 8f);
		_text.Color = Paper.WithAlpha((byte)(240f * alpha));
		// The name only; a second line only while something plays (no half-cut addresses).
		Text(canvas, Ellipsize(tile.Site.Name, _clockFont, num4 - num3), num3, playing ? (rect.MidY - 1f) : (rect.MidY + 4.5f), SKTextAlign.Left, _clockFont, _text);
		string text2 = (playing ? Loc.T("Playing") : "");
		float num5 = num3;
		if (playing)
		{
			for (int i = 0; i < 3; i++)
			{
				float num6 = (ReduceMotion ? 5f : (2.5f + 5.5f * (0.5f + 0.5f * MathF.Sin((float)_frameSeconds * 7f + (float)i * 1.9f))));
				_fill.Color = sKColor.WithAlpha(alpha2);
				canvas.DrawRect(SKRect.Create(num5 + (float)i * 3.2f, rect.MidY + 11f - num6, 2f, num6), _fill);
			}
			num5 += 13f;
			KeepLive();
		}
		_text.Color = (playing ? sKColor.WithAlpha((byte)(255f * alpha)) : Secondary(115, alpha));
		Text(canvas, Ellipsize(text2, _clockFont, num4 - num5), num5, rect.MidY + 12f, SKTextAlign.Left, _clockFont, _text);
		if (tile.Pinned && (flag || num > 0.02f))
		{
			SKRect rect3 = SKRect.Create(rect.Right - 22f, rect.Top + 4f, 18f, 18f);
			DrawCross(canvas, rect3.MidX, rect3.MidY, 2.6f, Paper.WithAlpha((byte)(176f * MathF.Max(num, 0.4f) * alpha)));
			if (flag)
			{
				AddHit(IslandHit.WebUnpin, SKRect.Inflate(rect3, 2f, 2f), index);
			}
		}
	}

	private static string SiteHost(string url)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out Uri result))
		{
			return url;
		}
		if (!result.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
		{
			return result.Host;
		}
		return result.Host.Substring(4);
	}

	private void DrawSiteGlyph(SKCanvas canvas, SKRect r, string key, float alpha)
	{
		byte alpha2 = (byte)(255f * alpha);
		float num = MathF.Min(r.Width, r.Height);
		SKRect box = SKRect.Create(r.MidX - num / 2f, r.MidY - num / 2f, num, num);
		switch (key)
		{
		case "youtube":
			_fill.Color = Paper.WithAlpha(alpha2);
			canvas.DrawRect(Unit(box, 8.5f, 7.5f, 8f, 9f), _fill);
			DrawLogo(canvas, YouTubeLogo.Value, box, YouTubeRed.WithAlpha(alpha2));
			break;
		case "ytmusic":
			_fill.Color = Paper.WithAlpha(alpha2);
			canvas.DrawCircle(box.MidX, box.MidY, num * 7.3f / 24f, _fill);
			DrawLogo(canvas, YouTubeMusicLogo.Value, box, YouTubeRed.WithAlpha(alpha2));
			break;
		case "spotify":
			DrawLogo(canvas, SpotifyLogo.Value, box, SpotifyGreen.WithAlpha(alpha2));
			break;
		default:
			Lucide.Draw(canvas, LucideIcon.Globe, r.MidX, r.MidY, 18f, Paper.WithAlpha((byte)(192f * alpha)));
			break;
		}
	}

	private static SKRect Unit(SKRect box, float x, float y, float w, float h)
	{
		float num = box.Width / 24f;
		return SKRect.Create(box.Left + x * num, box.Top + y * num, w * num, h * num);
	}

	private void DrawLogo(SKCanvas canvas, SKPath logo, SKRect box, SKColor color)
	{
		_fill.Color = color;
		canvas.Save();
		canvas.Translate(box.Left, box.Top);
		canvas.Scale(box.Width / 24f);
		canvas.DrawPath(logo, _fill);
		canvas.Restore();
	}

	private static SKPath ParseLogo(string svg)
	{
		SKPath obj = SKPath.ParseSvgPathData(svg) ?? new SKPath();
		obj.FillType = SKPathFillType.EvenOdd;
		return obj;
	}

	private void DrawWidgets(SKCanvas canvas, SKRect island, float alpha, PanelContent panels, DateTimeOffset now)
	{
		if (panels.Reminders.Open)
		{
			DrawRemindersPanel(canvas, island, new SKRect(island.Left + 16f, island.Top + 28f, island.Right - 16f, island.Bottom - 12f), alpha, panels.Reminders);
			return;
		}
		float num = (((panels.Ticker?.Count ?? 0) > 0 || (panels.TickerStatus?.Length ?? 0) > 0) ? _m.TickerStripHeight : 0f);
		float rowHeight = (_m.WidgetsHeight - 12f - 28f - 8f) / 2f;
		WidgetArrangement widgetArrangement = WidgetLayout.Arrange(panels.Widgets, island.Left + 16f, island.Top + 28f, island.Width - 32f, rowHeight, 8f, 42f);
		SKPoint? layoutPointer = LayoutPointer;
		if (_frameSeconds - _widgetsLastDrawn > 0.5)
		{
			_widgetsShownAt = _frameSeconds;
		}
		_widgetsLastDrawn = _frameSeconds;
		foreach (WidgetSlot slot in widgetArrangement.Slots)
		{
			SKRect rect = SKRect.Create(slot.Box.X, slot.Box.Y, slot.Box.Width, slot.Box.Height);
			float num2 = HoverK(IslandHit.WidgetSettings, Over(layoutPointer, rect), (int)slot.Tile);
			_fill.Color = TileColor.WithAlpha((byte)((20f + 10f * num2) * alpha));
			canvas.DrawRoundRect(rect, Round(16f), _fill);
			AddHit(IslandHit.WidgetSettings, rect, (int)slot.Tile);
			DrawTile(canvas, slot.Tile, rect, alpha, panels, now, layoutPointer);
		}
		if (widgetArrangement.Slots.Count >= 4)
		{
			// Four widgets leave no room for the dial: reminders move to a quiet bell in the header row
			// instead of a circle floating over the widgets' corners.
			DrawRemindersBell(canvas, island, alpha, panels.Reminders, layoutPointer);
		}
		else
		{
			DrawRemindersDial(canvas, widgetArrangement.DialX, widgetArrangement.DialY, alpha, panels.Reminders);
		}
		if (num > 0f)
		{
			DrawTickerStrip(canvas, island, alpha, panels);
		}
		DrawConfetti(canvas, alpha);
	}

	private void DrawCalendarTile(SKCanvas canvas, SKRect tile, float alpha, PanelContent panels, DateTimeOffset now)
	{
		byte alpha2 = (byte)(255f * alpha);
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		string text = now.Day.ToString();
		_text.Color = Paper.WithAlpha(alpha2);
		Text(canvas, text, num, tile.Top + 31f, SKTextAlign.Left, _bigFont, _text);
		float x = num + Measure(_bigFont, text) + 6f;
		_text.Color = Accent.WithAlpha(alpha2);
		Text(canvas, ShortDay(now), x, tile.Top + 19f, SKTextAlign.Left, _clockFont, _text);
		_text.Color = Secondary(153, alpha);
		Text(canvas, ShortMonth(now), x, tile.Top + 31f, SKTextAlign.Left, _clockFont, _text);
		_text.Color = Secondary(115, alpha);
		Text(canvas, Loc.T("Week {0}", ISOWeek.GetWeekOfYear(now.DateTime)), num2, tile.Top + 19f, SKTextAlign.Right, _clockFont, _text);
		if (panels.Events.Count == 0)
		{
			DrawWeekStrip(canvas, tile, num, num2, now, alpha);
			return;
		}
		SKRect rect = new SKRect(num, tile.Bottom - 8f, num2, tile.Bottom - 5.5f);
		_fill.Color = SKColors.White.WithAlpha((byte)(20f * alpha));
		canvas.DrawRoundRect(rect, 1.25f, _fill);
		float num3 = (float)Math.Clamp(now.TimeOfDay.TotalHours / 24.0, 0.0, 1.0);
		_fill.Color = Paper.WithAlpha((byte)(160f * alpha));
		canvas.DrawRoundRect(new SKRect(rect.Left, rect.Top, rect.Left + rect.Width * num3, rect.Bottom), 1.25f, _fill);
		float num4 = tile.Bottom - 16f;
		CalendarEvent calendarEvent = panels.Events[0];
		bool flag = !calendarEvent.AllDay && calendarEvent.Start <= now && calendarEvent.End > now;
		bool flag2 = !calendarEvent.AllDay && calendarEvent.Start > now && calendarEvent.Start - now <= TimeSpan.FromMinutes(5L);
		string text2 = EventWhen(calendarEvent, now);
		float num5 = Measure(_monoFont, text2);
		_fill.Color = ((flag || flag2) ? Accent : EventBlue).WithAlpha(alpha2);
		canvas.DrawRoundRect(SKRect.Create(num, num4 - 10f, 3f, 13f), 1.5f, _fill);
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		Text(canvas, Ellipsize(calendarEvent.Title, _clockFont, num2 - num - 8f - num5 - 8f), num + 8f, num4, SKTextAlign.Left, _clockFont, _text);
		if (flag || flag2)
		{
			SKRect rect2 = new SKRect(num2 - num5 - 6f, num4 - 10f, num2 + 3f, num4 + 3.5f);
			_fill.Color = Accent.WithAlpha((byte)(56f * alpha));
			canvas.DrawRoundRect(rect2, Round(6.5f), _fill);
			_text.Color = Accent.WithAlpha(alpha2);
		}
		else
		{
			_text.Color = Secondary(153, alpha);
		}
		Text(canvas, text2, num2 - 1.5f, num4, SKTextAlign.Right, _monoFont, _text);
	}

	private void DrawWeekStrip(SKCanvas canvas, SKRect tile, float left, float right, DateTimeOffset now, float alpha)
	{
		byte alpha2 = (byte)(255f * alpha);
		DayOfWeek firstDayOfWeek = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
		DateTime dateTime = now.Date.AddDays(-((now.DayOfWeek - firstDayOfWeek + 7) % 7));
		float num = (right - left) / 7f;
		for (int i = 0; i < 7; i++)
		{
			DateTime dateTime2 = dateTime.AddDays(i);
			float num2 = left + num * ((float)i + 0.5f);
			bool flag = dateTime2 == now.Date;
			DayOfWeek dayOfWeek = dateTime2.DayOfWeek;
			bool flag2 = ((dayOfWeek == DayOfWeek.Sunday || dayOfWeek == DayOfWeek.Saturday) ? true : false);
			bool flag3 = flag2;
			if (flag)
			{
				SKRect rect = SKRect.Create(num2 - 10.5f, tile.Top + 37f, 21f, 29f);
				using SKRoundRect rect2 = new SKRoundRect(rect, Round(9f));
				_fill.Color = Accent.WithAlpha((byte)(46f * alpha));
				canvas.DrawRoundRect(rect2, _fill);
				float num3 = (float)Math.Clamp(now.TimeOfDay.TotalHours / 24.0, 0.0, 1.0);
				canvas.Save();
				canvas.ClipRoundRect(rect2, SKClipOperation.Intersect, antialias: true);
				_fill.Color = Accent.WithAlpha((byte)(76f * alpha));
				canvas.DrawRect(new SKRect(rect.Left, rect.Bottom - rect.Height * num3, rect.Right, rect.Bottom), _fill);
				canvas.Restore();
			}
			string shortestDayName = UiCulture.DateTimeFormat.GetShortestDayName(dateTime2.DayOfWeek).TrimEnd('.');
			shortestDayName = ((shortestDayName.Length > 2) ? shortestDayName.Substring(0, 2) : shortestDayName);
			_text.Color = (flag ? Accent.WithAlpha(alpha2) : Secondary((byte)(flag3 ? 89 : 128), alpha));
			Text(canvas, shortestDayName, num2, tile.Top + 48f, SKTextAlign.Center, _clockFont, _text);
			_text.Color = (flag ? Paper.WithAlpha(alpha2) : (flag3 ? Secondary(112, alpha) : Paper.WithAlpha((byte)(176f * alpha))));
			Text(canvas, dateTime2.Day.ToString(), num2, tile.Top + 62f, SKTextAlign.Center, flag ? _subtitleFont : _clockFont, _text);
		}
	}

	private static string EventWhen(CalendarEvent next, DateTimeOffset now)
	{
		if (next.AllDay)
		{
			if (!(next.Start.Date == now.Date))
			{
				return UiCulture.DateTimeFormat.GetAbbreviatedDayName(next.Start.DayOfWeek).TrimEnd('.');
			}
			return Loc.T("All day");
		}
		if (next.Start <= now)
		{
			return Loc.T("now");
		}
		TimeSpan timeSpan = next.Start - now;
		if (timeSpan < TimeSpan.FromMinutes(60L))
		{
			return Loc.T("in {0} min", Math.Max(1, (int)Math.Ceiling(timeSpan.TotalMinutes)));
		}
		return ClockFormat.When(next.Start, now);
	}

	private void DrawTimerTile(SKCanvas canvas, SKRect tile, float alpha, PanelContent panels, SKPoint? pointer)
	{
		byte alpha2 = (byte)(255f * alpha);
		PomodoroTimer timer = panels.Timer;
		float num = tile.Left + 36f;
		float midY = tile.MidY;
		SKColor sKColor = ((timer.Phase == TimerPhase.Break) ? ChargeGreen : Accent);
		_stroke.StrokeWidth = 4f;
		_stroke.Color = SKColors.White.WithAlpha((byte)(26f * alpha));
		canvas.DrawCircle(num, midY, 24f, _stroke);
		float num2 = (timer.IsActive ? Math.Clamp(timer.Progress(panels.TimerNow), 0f, 1f) : 0f);
		SKRect oval = SKRect.Create(num - 24f, midY - 24f, 48f, 48f);
		if (num2 > 0.001f)
		{
			// A plain ring; no blurred glow behind it.
			_stroke.Color = sKColor.WithAlpha(alpha2);
			_stroke.StrokeCap = SKStrokeCap.Round;
			canvas.DrawArc(oval, -90f, 360f * num2, useCenter: false, _stroke);
		}
		_text.Color = Paper.WithAlpha(alpha2);
		Text(canvas, PomodoroTimer.Format(timer.Remaining(panels.TimerNow)), num, midY + 4f, SKTextAlign.Center, _monoFont, _text);
		float num3 = num + 24f + 12f;
		string text = timer.Phase switch
		{
			TimerPhase.Focus => timer.IsPaused ? Loc.T("Focus, paused") : Loc.T("Focus"), 
			TimerPhase.Break => timer.IsPaused ? Loc.T("Break, paused") : Loc.T("Break"), 
			_ => Loc.T("Focus timer"), 
		};
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		Text(canvas, Ellipsize(text, _subtitleFont, tile.Right - 8f - num3), num3, tile.Top + 21f, SKTextAlign.Left, _subtitleFont, _text);
		_text.Color = Secondary(153, alpha);
		Text(canvas, (timer.CompletedFocusSessions > 0) ? Loc.T("{0} done", timer.CompletedFocusSessions) : Loc.T("{0} + {1} min", timer.FocusSeconds / 60, timer.BreakSeconds / 60), num3, tile.Top + 35f, SKTextAlign.Left, _clockFont, _text);
		float num4 = tile.Bottom - 18f;
		SKRect rect = SKRect.Create(num3, num4 - 11f, 22f, 22f);
		float num5 = HoverK(IslandHit.TimerToggle, Over(pointer, SKRect.Inflate(rect, 4f, 4f)));
		float num6 = PressK(IslandHit.TimerToggle, Pressed(IslandHit.TimerToggle, pointer, SKRect.Inflate(rect, 4f, 4f)));
		canvas.Save();
		float num7 = 1f - 0.12f * num6;
		canvas.Scale(num7, num7, rect.MidX, rect.MidY);
		_fill.Color = ((num5 > 0.5f) ? SKColors.White : Paper).WithAlpha(alpha2);
		canvas.DrawOval(rect, _fill);
		Lucide.Draw(canvas, timer.IsRunning ? LucideIcon.Pause : LucideIcon.Play, rect.MidX + (timer.IsRunning ? 0f : 0.8f), rect.MidY, 11f, Ink.WithAlpha(alpha2), filled: true);
		canvas.Restore();
		AddHit(IslandHit.TimerToggle, SKRect.Inflate(rect, 4f, 4f));
		SKRect box = SKRect.Create(rect.Right + 6f, num4 - 11f, 22f, 22f);
		if (timer.IsActive)
		{
			DrawTileButton(canvas, box, LucideIcon.Refresh, IslandHit.TimerReset, alpha, pointer);
		}
		else
		{
			DrawTileButton(canvas, box, LucideIcon.Minus, IslandHit.TimerShorter, alpha, pointer);
			DrawTileButton(canvas, SKRect.Create(box.Right + 2f, box.Top, 22f, 22f), LucideIcon.Plus, IslandHit.TimerLonger, alpha, pointer);
		}
		if (!_offscreen)
		{
			if (_focusDone >= 0 && timer.CompletedFocusSessions > _focusDone && !ReduceMotion)
			{
				_confettiAt = _frameSeconds;
				_confettiFrom = tile;
			}
			_focusDone = timer.CompletedFocusSessions;
		}
	}

	private void DrawTileButton(SKCanvas canvas, SKRect box, LucideIcon icon, IslandHit hit, float alpha, SKPoint? pointer)
	{
		SKRect rect = SKRect.Inflate(box, 2f, 4f);
		float num = HoverK(hit, Over(pointer, rect));
		float num2 = PressK(hit, Pressed(hit, pointer, rect));
		DrawHoverSquare(canvas, box, 8f, MathF.Max(0.35f, num), alpha);
		canvas.Save();
		float num3 = 1f - 0.15f * num2;
		canvas.Scale(num3, num3, box.MidX, box.MidY);
		Lucide.Draw(canvas, icon, box.MidX, box.MidY, 13f, Paper.WithAlpha((byte)((176f + 79f * num) * alpha)));
		canvas.Restore();
		AddHit(hit, rect);
	}

	private void DrawConfetti(SKCanvas canvas, float alpha)
	{
		float num = (float)(_frameSeconds - _confettiAt);
		if (!(num < 0f) && !(num > 1.3f))
		{
			Animating = true;
			SKColor[] array = new SKColor[6] { Accent, WarnAmber, ChargeGreen, EventBlue, GpuViolet, Paper };
			SKPoint sKPoint = new SKPoint(_confettiFrom.Left + 36f, _confettiFrom.MidY);
			float num2 = 1f - MathF.Pow(num / 1.3f, 2f);
			for (int i = 0; i < 22; i++)
			{
				float x = -(float)Math.PI / 2f + ((float)i / 21f - 0.5f) * 2.6f + MathF.Sin((float)i * 7.3f) * 0.2f;
				float num3 = 70f + 50f * (0.5f + 0.5f * MathF.Sin((float)i * 3.1f));
				float num4 = sKPoint.X + MathF.Cos(x) * num3 * num;
				float num5 = sKPoint.Y + MathF.Sin(x) * num3 * num + 120f * num * num;
				float num6 = 2.5f + (float)(i % 3);
				_fill.Color = array[i % array.Length].WithAlpha((byte)(255f * num2 * alpha));
				canvas.DrawRect(SKRect.Create(num4 - num6 / 2f, num5 - num6 / 2f, num6, num6), _fill);
			}
		}
	}

	private static SKColor SkyTint(WeatherIcon icon)
	{
		switch (icon)
		{
		case WeatherIcon.Sun:
			return new SKColor(byte.MaxValue, 159, 10);
		case WeatherIcon.Moon:
		case WeatherIcon.PartlyCloudyNight:
			return new SKColor(94, 92, 230);
		case WeatherIcon.PartlyCloudy:
			return new SKColor(byte.MaxValue, 179, 64);
		case WeatherIcon.Rain:
			return new SKColor(10, 132, byte.MaxValue);
		case WeatherIcon.Snow:
			return new SKColor(159, 231, byte.MaxValue);
		case WeatherIcon.Storm:
			return new SKColor(191, 90, 242);
		default:
			return new SKColor(142, 155, 174);
		}
	}

	private static string SkyWord(WeatherIcon icon)
	{
		switch (icon)
		{
		case WeatherIcon.Sun:
			return Loc.T("Sunny");
		case WeatherIcon.Moon:
			return Loc.T("Clear");
		case WeatherIcon.PartlyCloudy:
		case WeatherIcon.PartlyCloudyNight:
			return Loc.T("Partly cloudy");
		case WeatherIcon.Fog:
			return Loc.T("Fog");
		case WeatherIcon.Rain:
			return Loc.T("Rain");
		case WeatherIcon.Snow:
			return Loc.T("Snow");
		case WeatherIcon.Storm:
			return Loc.T("Storm");
		default:
			return Loc.T("Cloudy");
		}
	}

	private void DrawWeatherTile(SKCanvas canvas, SKRect tile, float alpha, WeatherSnapshot weather)
	{
		WeatherIcon icon = weather.IconAt(DateTimeOffset.UtcNow);
		if (WeatherLook.Current == WeatherStyle.Minimal)
		{
			DrawMinimalWeather(canvas, tile, alpha, weather, icon);
		}
		else
		{
			DrawColourfulWeather(canvas, tile, alpha, weather, icon);
		}
	}

	private void DrawMinimalWeather(SKCanvas canvas, SKRect tile, float alpha, WeatherSnapshot weather, WeatherIcon icon)
	{
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		if (!weather.HasData)
		{
			Lucide.Draw(canvas, LucideIcon.CloudSun, num + 10f, tile.MidY, 20f, Secondary(153, alpha));
			_text.Color = Secondary(153, alpha);
			Text(canvas, Loc.T("Weather"), num + 28f, tile.MidY - 2f, SKTextAlign.Left, _subtitleFont, _text);
			Text(canvas, Ellipsize(NoWeatherWords(weather), _clockFont, num2 - (num + 28f)), num + 28f, tile.MidY + 14f, SKTextAlign.Left, _clockFont, _text);
			return;
		}
		string value = (weather.Fahrenheit ? "°F" : "°");
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		Text(canvas, $"{Whole(weather.Temperature)}{value}", num, tile.Top + 32f, SKTextAlign.Left, _bigFont, _text);
		Lucide.Draw(canvas, MinimalGlyph(icon), num2 - 11f, tile.Top + 22f, 22f, Paper.WithAlpha((byte)(230f * alpha)));
		float num3 = tile.Bottom - 10f;
		_fill.Color = Paper.WithAlpha((byte)(26f * alpha));
		canvas.DrawRect(SKRect.Create(num, num3 - 19f, num2 - num, 1f), _fill);
		string text = Loc.T("H {0}°  L {1}°", Whole(weather.High), Whole(weather.Low));
		float num4 = Measure(_clockFont, text);
		_text.Color = Secondary(153, alpha);
		Text(canvas, text, num2, num3, SKTextAlign.Right, _clockFont, _text);
		float num5 = num2 - num - num4 - 8f;
		string text2 = (weather.Guessed ? (SkyWord(icon) + " · " + Loc.T("near {0}", weather.Place)) : (SkyWord(icon) + " · " + weather.Place));
		Text(canvas, (Measure(_clockFont, text2) <= num5) ? text2 : Ellipsize(SkyWord(icon), _clockFont, num5), num, num3, SKTextAlign.Left, _clockFont, _text);
	}

	private static LucideIcon MinimalGlyph(WeatherIcon icon)
	{
		return icon switch
		{
			WeatherIcon.Sun => LucideIcon.Sun, 
			WeatherIcon.Moon => LucideIcon.Moon, 
			WeatherIcon.PartlyCloudy => LucideIcon.CloudSun, 
			WeatherIcon.PartlyCloudyNight => LucideIcon.CloudMoon, 
			WeatherIcon.Fog => LucideIcon.CloudFog, 
			WeatherIcon.Rain => LucideIcon.CloudRain, 
			WeatherIcon.Snow => LucideIcon.CloudSnow, 
			WeatherIcon.Storm => LucideIcon.CloudLightning, 
			_ => LucideIcon.Cloud, 
		};
	}

	private static string NoWeatherWords(WeatherSnapshot weather)
	{
		return weather.Note switch
		{
			"loading" => Loc.T("Looking outside…"), 
			"offline" => Loc.T("No connection right now"), 
			"notfound" => Loc.T("Place not found, pick one in settings"), 
			_ => Loc.T("Set a city in settings"), 
		};
	}

	private void DrawColourfulWeather(SKCanvas canvas, SKRect tile, float alpha, WeatherSnapshot weather, WeatherIcon icon)
	{
		byte alpha2 = (byte)(255f * alpha);
		if (!weather.HasData)
		{
			DrawSky(canvas, WeatherIcon.PartlyCloudy, tile.Left + 28f, tile.MidY, alpha * 0.5f, still: true);
			_text.Color = Secondary(153, alpha);
			Text(canvas, Loc.T("Weather"), tile.Left + 56f, tile.MidY - 2f, SKTextAlign.Left, _subtitleFont, _text);
			string text = NoWeatherWords(weather);
			Text(canvas, Ellipsize(text, _clockFont, tile.Right - 8f - (tile.Left + 56f)), tile.Left + 56f, tile.MidY + 14f, SKTextAlign.Left, _clockFont, _text);
			return;
		}
		// A flat wash of the sky's colour; no glow.
		SKColor sKColor = SkyTint(icon);
		_fill.Color = sKColor.WithAlpha((byte)(30f * alpha));
		canvas.DrawRoundRect(tile, Round(16f), _fill);
		bool flag = !ReduceMotion && _frameSeconds - _widgetsShownAt < 12.0;
		DrawSky(canvas, icon, tile.Left + 26f, tile.Top + 24f, alpha, !flag);
		if (flag)
		{
			KeepLive();
		}
		string value = (weather.Fahrenheit ? "°F" : "°");
		_text.Color = Paper.WithAlpha(alpha2);
		Text(canvas, $"{Whole(weather.Temperature)}{value}", tile.Left + 50f, tile.Top + 32f, SKTextAlign.Left, _bigFont, _text);
		string text2 = Loc.T("H {0}°  L {1}°", Whole(weather.High), Whole(weather.Low));
		float num = Measure(_clockFont, text2);
		_text.Color = Secondary(153, alpha);
		Text(canvas, text2, tile.Right - 12f, tile.Bottom - 10f, SKTextAlign.Right, _clockFont, _text);
		_text.Color = Paper.WithAlpha((byte)(208f * alpha));
		string text3 = (weather.Guessed ? (SkyWord(icon) + " · " + Loc.T("near {0}", weather.Place)) : (SkyWord(icon) + " · " + weather.Place));
		Text(canvas, Ellipsize(text3, _clockFont, tile.Width - 24f - num - 8f), tile.Left + 12f, tile.Bottom - 10f, SKTextAlign.Left, _clockFont, _text);
	}

	private void DrawSky(SKCanvas canvas, WeatherIcon icon, float cx, float cy, float alpha, bool still)
	{
		float num = (still ? 0f : ((float)_frameSeconds));
		bool flag = ((icon == WeatherIcon.Sun || icon == WeatherIcon.PartlyCloudy) ? true : false);
		bool num2 = flag;
		bool flag2 = num2 || icon == WeatherIcon.PartlyCloudyNight;
		if (icon == WeatherIcon.PartlyCloudyNight)
		{
			Lucide.Draw(canvas, LucideIcon.Moon, cx + 5f, cy - 5f, 14f, Paper.WithAlpha((byte)(240f * alpha)), filled: true);
		}
		if (num2)
		{
			float num6;
			float num7;
			float num8;
			if (icon != 0)
			{
				float num3 = cx + 5f;
				float num4 = cy - 5f;
				float num5 = 5f;
				num6 = num5;
				num7 = num4;
				num8 = num3;
			}
			else
			{
				float num5 = cy;
				float num4 = 7f;
				num6 = num4;
				num7 = num5;
				num8 = cx;
			}
			SKColor sKColor = new SKColor(byte.MaxValue, 204, 77);
			using (SKMaskFilter maskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 4f))
			{
				using SKPaint paint = new SKPaint
				{
					IsAntialias = true,
					Color = new SKColor(byte.MaxValue, 159, 10).WithAlpha((byte)(160f * alpha)),
					MaskFilter = maskFilter
				};
				canvas.DrawCircle(num8, num7, num6 + 1f, paint);
			}
			_fill.Color = sKColor.WithAlpha((byte)(255f * alpha));
			canvas.DrawCircle(num8, num7, num6, _fill);
			_stroke.StrokeWidth = 2f;
			_stroke.StrokeCap = SKStrokeCap.Round;
			_stroke.Color = sKColor.WithAlpha((byte)(255f * alpha));
			for (int i = 0; i < 8; i++)
			{
				float x = (float)i * (float)Math.PI / 4f + num * 0.35f;
				float num4 = MathF.Cos(x);
				float num9 = MathF.Sin(x);
				float num10 = num4;
				canvas.DrawLine(num8 + num10 * (num6 + 3f), num7 + num9 * (num6 + 3f), num8 + num10 * (num6 + 6.5f), num7 + num9 * (num6 + 6.5f), _stroke);
			}
			if (icon == WeatherIcon.Sun)
			{
				return;
			}
		}
		if (icon == WeatherIcon.Moon)
		{
			Lucide.Draw(canvas, LucideIcon.Moon, cx, cy, 22f, Paper.WithAlpha((byte)(240f * alpha)), filled: true);
			for (int j = 0; j < 3; j++)
			{
				float num11 = 0.35f + 0.65f * (0.5f + 0.5f * MathF.Sin(num * 1.7f + (float)j * 2.1f));
				_fill.Color = Paper.WithAlpha((byte)(255f * num11 * alpha));
				canvas.DrawCircle(cx + 12f - (float)j * 6f, cy - 11f + (float)j * 4f, 1.1f, _fill);
			}
			return;
		}
		float num12 = MathF.Sin(num * 0.6f) * 1.5f;
		LucideIcon icon2 = ((icon == WeatherIcon.Fog) ? LucideIcon.CloudFog : LucideIcon.Cloud);
		flag = ((icon == WeatherIcon.Rain || icon == WeatherIcon.Storm) ? true : false);
		byte b = (byte)(flag ? 200 : 238);
		Lucide.Draw(canvas, icon2, cx + num12, cy + (flag2 ? 2f : 0f), 24f, new SKColor(b, b, (byte)Math.Min(255, b + 8)).WithAlpha((byte)(255f * alpha)), icon != WeatherIcon.Fog);
		switch (icon)
		{
		case WeatherIcon.Rain:
		{
			_stroke.StrokeWidth = 1.6f;
			_stroke.Color = new SKColor(108, 196, byte.MaxValue).WithAlpha((byte)(255f * alpha));
			for (int l = 0; l < 3; l++)
			{
				float num14 = (num * 22f + (float)l * 5f) % 10f;
				float num15 = cx - 5f + (float)l * 5f + num12;
				canvas.DrawLine(num15, cy + 8f + num14, num15 - 1f, cy + 11f + num14, _stroke);
			}
			break;
		}
		case WeatherIcon.Snow:
		{
			_fill.Color = Paper.WithAlpha((byte)(255f * alpha));
			for (int k = 0; k < 4; k++)
			{
				float num13 = (num * 7f + (float)k * 3f) % 10f;
				canvas.DrawCircle(cx - 6f + (float)k * 4f + MathF.Sin(num * 2f + (float)k) * 1.2f, cy + 9f + num13, 1.2f, _fill);
			}
			break;
		}
		case WeatherIcon.Storm:
		{
			bool flag3 = num % 3.2f < 0.18f;
			Lucide.Draw(canvas, LucideIcon.Zap, cx + 1f, cy + 12f, 11f, new SKColor(byte.MaxValue, 204, 77).WithAlpha((byte)((float)(flag3 ? 255 : 144) * alpha)), filled: true);
			break;
		}
		}
	}

	private void DrawStatsTile(SKCanvas canvas, SKRect tile, float alpha, PanelContent panels)
	{
		StatsSnapshot stats = panels.Stats;
		float?[] array = new float?[3] { stats.Cpu, stats.Gpu, stats.Memory };
		SampleStats(array);
		SKColor[] array2 = new SKColor[3] { Accent, GpuViolet, WarnAmber };
		string[] array3 = new string[3] { "CPU", "GPU", "RAM" };
		float?[] array4 = new float?[3] { stats.CpuTemp, stats.GpuTemp, null };
		// One quiet line colour for every sparkline; the value takes the row's tint, in tabular figures,
		// with the temperature on the same baseline: "GPU 4% · 56°".
		bool flag = stats.CpuTemp.HasValue || stats.GpuTemp.HasValue;
		float num = tile.Left + 12f;
		float left = num + 32f;
		float valueRoom = Measure(_monoFont, "100%") + (flag ? (Measure(_monoFont, " · 100°") + 2f) : 0f);
		float right = tile.Right - 12f - valueRoom - 8f;
		float num2 = MathF.Min(15f, (tile.Height - 12f) / 4f);
		float num3 = tile.Top + (tile.Height - num2 * 4f) / 2f + num2 * 0.6f;
		for (int i = 0; i < 3; i++)
		{
			float num4 = num3 + (float)i * num2;
			_text.Color = Secondary(153, alpha);
			Text(canvas, array3[i], num, num4 + 3.5f, SKTextAlign.Left, _clockFont, _text);
			float? num5 = array[i];
			bool flag2 = num5.HasValue && num5.GetValueOrDefault() > 90f;
			if (!num5.HasValue)
			{
				_fill.Color = SKColors.White.WithAlpha((byte)(20f * alpha));
				canvas.DrawRect(new SKRect(left, num4 - 0.5f, right, num4 + 0.5f), _fill);
			}
			else
			{
				DrawSparkline(canvas, _statHistory[i], new SKRect(left, num4 - 6f, right, num4 + 5f), Paper.WithAlpha(178), alpha);
			}
			float x = tile.Right - 12f;
			float? num6 = array4[i];
			if (num6.HasValue)
			{
				float valueOrDefault2 = num6.GetValueOrDefault();
				int num7 = Temperatures.Heat(valueOrDefault2);
				string temp = " · " + Temperatures.Format(valueOrDefault2, TemperatureInFahrenheit);
				_text.Color = (num7 switch
				{
					1 => WarnAmber,
					2 => DangerRed,
					_ => TextSecondary,
				}).WithAlpha((byte)(200f * alpha));
				Text(canvas, temp, x, num4 + 3.5f, SKTextAlign.Right, _monoFont, _text);
				x -= Measure(_monoFont, temp);
			}
			_text.Color = (flag2 ? DangerRed : array2[i]).WithAlpha((byte)(240f * alpha));
			string text = (num5.HasValue ? $"{num5.GetValueOrDefault():0}%" : Loc.T("n/a"));
			Text(canvas, text, x, num4 + 3.5f, SKTextAlign.Right, (!num5.HasValue) ? _clockFont : _monoFont, _text);
		}
		_text.Color = Secondary(153, alpha);
		Text(canvas, "↓ " + Rate(stats.DownBytesPerSec, NetworkInBits) + "   ↑ " + Rate(stats.UpBytesPerSec, NetworkInBits), num, num3 + 3f * num2 + 4f, SKTextAlign.Left, _monoFont, _text);
	}

	private void SampleStats(float?[] values)
	{
		if (_frameSeconds - _statSampledAt < 1.0)
		{
			return;
		}
		_statSampledAt = _frameSeconds;
		if (_statCount == 0)
		{
			for (int i = 0; i < 3; i++)
			{
				Array.Fill(_statHistory[i], values[i].GetValueOrDefault());
			}
			_statCount = 40;
			return;
		}
		for (int j = 0; j < 3; j++)
		{
			float[] array = _statHistory[j];
			Array.Copy(array, 1, array, 0, 39);
			array[39] = values[j].GetValueOrDefault();
		}
		_statCount = Math.Min(40, _statCount + 1);
	}

	private void DrawSparkline(SKCanvas canvas, float[] history, SKRect box, SKColor color, float alpha)
	{
		int num = Math.Max(2, _statCount);
		int num2 = 40 - num;
		float num3 = box.Width / 39f;
		using SKPath sKPath = new SKPath();
		for (int i = num2; i < 40; i++)
		{
			float x = box.Left + (float)i * num3;
			float y = box.Bottom - Math.Clamp(history[i], 0f, 100f) / 100f * box.Height;
			if (i == num2)
			{
				sKPath.MoveTo(x, y);
			}
			else
			{
				sKPath.LineTo(x, y);
			}
		}
		// A plain line, no gradient fill under it.
		_stroke.StrokeWidth = 1.4f;
		_stroke.Color = color.WithAlpha((byte)((float)(int)color.Alpha * alpha));
		canvas.DrawPath(sKPath, _stroke);
		float cy = box.Bottom - Math.Clamp(history[39], 0f, 100f) / 100f * box.Height;
		_fill.Color = color.WithAlpha((byte)((float)(int)color.Alpha * alpha));
		canvas.DrawCircle(box.Right, cy, 1.8f, _fill);
	}

	private void TileLabel(SKCanvas canvas, string label, float right, SKRect tile, float alpha)
	{
		_text.Color = Accent.WithAlpha((byte)(255f * alpha));
		Text(canvas, label.ToUpper(UiCulture), right, tile.Top + 19f, SKTextAlign.Right, _clockFont, _text);
	}

	private void TileEmpty(SKCanvas canvas, SKRect tile, LucideIcon icon, string words, float alpha)
	{
		Lucide.Draw(canvas, icon, tile.MidX, tile.MidY - 8f, 18f, Secondary(153, alpha));
		_text.Color = Secondary(153, alpha);
		Text(canvas, Ellipsize(words, _clockFont, tile.Width - 20f), tile.MidX, tile.MidY + 16f, SKTextAlign.Center, _clockFont, _text);
	}

	private void DrawNoteTile(SKCanvas canvas, SKRect tile, float alpha, WidgetExtras extras)
	{
		AddHit(IslandHit.NoteOpen, tile);
		string text = extras.Note.Trim();
		if (text.Length == 0)
		{
			TileEmpty(canvas, tile, LucideIcon.Pencil, Loc.T("Click to write a note"), alpha);
			return;
		}
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		Lucide.Draw(canvas, LucideIcon.Pencil, num + 5f, tile.Top + 15f, 11f, Secondary(176, alpha));
		_text.Color = Paper.WithAlpha((byte)(230f * alpha));
		List<string> list = WrapNote(text, num2 - num);
		for (int i = 0; i < list.Count; i++)
		{
			Text(canvas, list[i], (i == 0) ? (num + 16f) : num, tile.Top + 19f + (float)i * 16f, SKTextAlign.Left, _clockFont, _text);
		}
	}

	private List<string> WrapNote(string note, float width)
	{
		List<string> list = new List<string>();
		Queue<string> queue = new Queue<string>(note.Replace("\r", "").Replace('\n', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
		while (queue.Count > 0 && list.Count < 3)
		{
			float num = ((list.Count == 0) ? (width - 16f) : width);
			string text = queue.Dequeue();
			while (queue.Count > 0 && Measure(_clockFont, text + " " + queue.Peek()) <= num)
			{
				text = text + " " + queue.Dequeue();
			}
			if (list.Count == 2 && queue.Count > 0)
			{
				text = text + " " + string.Join(' ', queue);
			}
			list.Add(Ellipsize(text, _clockFont, num));
		}
		return list;
	}

	private void DrawCountdownTile(SKCanvas canvas, SKRect tile, float alpha, WidgetExtras extras, DateTimeOffset now)
	{
		AddHit(IslandHit.WidgetSettings, tile);
		DateOnly? countdownDate = extras.CountdownDate;
		if (countdownDate.HasValue)
		{
			DateOnly valueOrDefault = countdownDate.GetValueOrDefault();
			byte alpha2 = (byte)(255f * alpha);
			float num = tile.Left + 12f;
			float num2 = tile.Right - 12f;
			int num3 = Countdown.DaysUntil(valueOrDefault, DateOnly.FromDateTime(now.DateTime));
			var (text, text2) = ((num3 > 1) ? (num3.ToString(), Loc.T("days to go")) : (num3 switch
			{
				0 => (Loc.T("Today"), ""), 
				1 => ("1", Loc.T("day to go")), 
				-1 => ("1", Loc.T("day ago")), 
				_ => ((-num3).ToString(), Loc.T("days ago")), 
			}));
			_text.Color = Paper.WithAlpha(alpha2);
			Text(canvas, text, num, tile.Top + 31f, SKTextAlign.Left, _bigFont, _text);
			_text.Color = Secondary(153, alpha);
			Text(canvas, text2, num + Measure(_bigFont, text) + 5f, tile.Top + 31f, SKTextAlign.Left, _clockFont, _text);
			string text3 = ((extras.CountdownTitle.Trim().Length > 0) ? extras.CountdownTitle.Trim() : Loc.T("Countdown"));
			_text.Color = Accent.WithAlpha(alpha2);
			Text(canvas, Ellipsize(text3, _clockFont, num2 - num - 70f), num2, tile.Top + 19f, SKTextAlign.Right, _clockFont, _text);
			_text.Color = Secondary(176, alpha);
			Text(canvas, valueOrDefault.ToDateTime(TimeOnly.MinValue).ToString("ddd d MMM yyyy", UiCulture), num, tile.Bottom - 12f, SKTextAlign.Left, _clockFont, _text);
		}
		else
		{
			TileEmpty(canvas, tile, LucideIcon.Calendar, Loc.T("Set a date in Settings"), alpha);
		}
	}

	private void DrawCalculatorTile(SKCanvas canvas, SKRect tile, float alpha, WidgetExtras extras)
	{
		AddHit(IslandHit.CalcOpen, tile);
		if (extras.CalcAnswer.Length == 0)
		{
			TileEmpty(canvas, tile, LucideIcon.Calculator, Loc.T("Click to calculate"), alpha);
			return;
		}
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		_text.Color = Secondary(153, alpha);
		Text(canvas, Ellipsize(extras.CalcLine, _clockFont, num2 - num - 16f), num, tile.Top + 19f, SKTextAlign.Left, _clockFont, _text);
		_text.Color = Paper.WithAlpha((byte)(255f * alpha));
		string calcAnswer = extras.CalcAnswer;
		SKFont font = ((Measure(_bigMonoFont, calcAnswer) <= num2 - num) ? _bigMonoFont : _valueMonoFont);
		Text(canvas, Ellipsize(calcAnswer, font, num2 - num), num, tile.Bottom - 14f, SKTextAlign.Left, font, _text);
	}

	private void DrawCurrencyTile(SKCanvas canvas, SKRect tile, float alpha, WidgetExtras extras)
	{
		RatesSnapshot ratesSnapshot = extras.Rates ?? RatesSnapshot.Empty;
		if (ratesSnapshot.Lines.Count == 0)
		{
			string words = ratesSnapshot.Note switch
			{
				"loading" => Loc.T("Looking up rates…"), 
				"offline" => Loc.T("No connection right now"), 
				"unknown" => Loc.T("No rates for those currencies"), 
				_ => Loc.T("Add currencies in Settings"), 
			};
			TileEmpty(canvas, tile, LucideIcon.Banknote, words, alpha);
			return;
		}
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		int num3 = Math.Min(3, ratesSnapshot.Lines.Count);
		float num4 = MathF.Min(20f, (tile.Height - 22f) / (float)Math.Max(1, num3 - 1));
		float num5 = ((num3 == 1) ? tile.MidY : (tile.MidY - num4 * (float)(num3 - 1) / 2f));
		float num6 = Measure(_clockFont, "+0.00%");
		string[] array = (from l in ratesSnapshot.Lines.Take(num3)
			select (!(l.Rate >= 100.0)) ? l.Rate.ToString("0.####", CultureInfo.CurrentCulture) : l.Rate.ToString("#,0.00", CultureInfo.CurrentCulture)).ToArray();
		float num7 = num2 - num6 - 8f;
		float num8 = num + Measure(_clockFont, ratesSnapshot.Base + "→XXX") + 8f;
		float num9 = num7 - array.Max((string r) => Measure(_monoFont, r)) - 8f;
		for (int i = 0; i < num3; i++)
		{
			RateLine rateLine = ratesSnapshot.Lines[i];
			float num10 = num5 + (float)i * num4;
			float y = num10 + 4f;
			_text.Color = Secondary(176, alpha);
			Text(canvas, ratesSnapshot.Base + "→" + rateLine.Code, num, y, SKTextAlign.Left, _clockFont, _text);
			double? changePercent = rateLine.ChangePercent;
			if (changePercent.HasValue)
			{
				double valueOrDefault = changePercent.GetValueOrDefault();
				_text.Color = Secondary(153, alpha);
				Text(canvas, $"{((valueOrDefault >= 0.0) ? "+" : "")}{valueOrDefault:0.00}%", num2, y, SKTextAlign.Right, _clockFont, _text);
			}
			_text.Color = Paper.WithAlpha((byte)(255f * alpha));
			Text(canvas, array[i], num7, y, SKTextAlign.Right, _monoFont, _text);
			if (num9 - num8 > 20f)
			{
				DrawSpark(canvas, new SKRect(num8, num10 - 4f, num9, num10 + 4f), rateLine.Week, alpha);
			}
		}
	}

	private void DrawSpark(SKCanvas canvas, SKRect box, IReadOnlyList<double> values, float alpha)
	{
		if (values.Count < 2)
		{
			return;
		}
		double num = values.Min();
		double num2 = values.Max() - num;
		using SKPath sKPath = new SKPath();
		for (int i = 0; i < values.Count; i++)
		{
			float x = box.Left + box.Width * (float)i / (float)(values.Count - 1);
			float y = ((num2 <= 0.0) ? box.MidY : (box.Bottom - (float)((values[i] - num) / num2) * box.Height));
			if (i == 0)
			{
				sKPath.MoveTo(x, y);
			}
			else
			{
				sKPath.LineTo(x, y);
			}
		}
		_stroke.StrokeWidth = 1.2f;
		_stroke.Color = Secondary(153, alpha);
		canvas.DrawPath(sKPath, _stroke);
		_fill.Color = Paper.WithAlpha((byte)(255f * alpha));
		canvas.DrawCircle(sKPath.LastPoint, 1.6f, _fill);
	}

	private void DrawWebsiteTile(SKCanvas canvas, SKRect tile, float alpha, WidgetExtras extras)
	{
		IReadOnlyList<SiteStatus> readOnlyList = extras.Sites ?? Array.Empty<SiteStatus>();
		if (readOnlyList.Count == 0)
		{
			TileEmpty(canvas, tile, LucideIcon.Globe, Loc.T("Add sites to watch in Settings"), alpha);
			return;
		}
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		int num3 = Math.Min(3, readOnlyList.Count);
		float num4 = MathF.Min(20f, (tile.Height - 22f) / (float)Math.Max(1, num3 - 1));
		float num5 = ((num3 == 1) ? tile.MidY : (tile.MidY - num4 * (float)(num3 - 1) / 2f));
		for (int i = 0; i < num3; i++)
		{
			SiteStatus siteStatus = readOnlyList[i];
			float num6 = num5 + (float)i * num4;
			SiteCheck last = siteStatus.Last;
			_fill.Color = (((object)last != null && !last.Up) ? DangerRed.WithAlpha((byte)(255f * alpha)) : Secondary(((object)last == null) ? 64 : 176, alpha));
			canvas.DrawCircle(num + 3.5f, num6, 3.5f, _fill);
			object obj;
			if ((object)last != null)
			{
				if (!last.Up)
				{
					int? status = last.Status;
					obj = ((!status.HasValue) ? Loc.T("down") : status.GetValueOrDefault().ToString());
				}
				else
				{
					obj = $"{last.Milliseconds:0} ms";
				}
			}
			else
			{
				obj = "…";
			}
			string text = (string)obj;
			double? uptime = siteStatus.Uptime;
			object obj2;
			if (uptime.HasValue)
			{
				double valueOrDefault = uptime.GetValueOrDefault();
				obj2 = $"{valueOrDefault:0}%";
			}
			else
			{
				obj2 = "";
			}
			string text2 = (string)obj2;
			float num7 = Measure(_clockFont, "100%");
			_text.Color = Secondary(153, alpha);
			Text(canvas, text2, num2, num6 + 4f, SKTextAlign.Right, _clockFont, _text);
			_text.Color = (((object)last != null && !last.Up) ? DangerRed : Paper).WithAlpha((byte)(255f * alpha));
			float num8 = num2 - num7 - 8f;
			Text(canvas, text, num8, num6 + 4f, SKTextAlign.Right, _monoFont, _text);
			_text.Color = Paper.WithAlpha((byte)(230f * alpha));
			Text(canvas, Ellipsize(WatchLists.ShortName(siteStatus.Site), _clockFont, num8 - Measure(_monoFont, text) - 8f - (num + 12f)), num + 12f, num6 + 4f, SKTextAlign.Left, _clockFont, _text);
			AddHit(IslandHit.SiteOpen, new SKRect(tile.Left, num6 - num4 / 2f, tile.Right, num6 + num4 / 2f), i);
		}
	}

	private void DrawCitiesClockTile(SKCanvas canvas, SKRect tile, float alpha, IReadOnlyList<ClockCity> cities, DateTimeOffset now)
	{
		byte alpha2 = (byte)(255f * alpha);
		float num = tile.Left + 12f;
		float num2 = tile.Right - 12f;
		_text.Color = Paper.WithAlpha(alpha2);
		Text(canvas, ClockFormat.Time(now), num, tile.Top + 20f, SKTextAlign.Left, _titleFont, _text);
		_text.Color = Accent.WithAlpha(alpha2);
		Text(canvas, ShortDay(now), num2, tile.Top + 20f, SKTextAlign.Right, _clockFont, _text);
		int num3 = Math.Min(3, cities.Count);
		for (int i = 0; i < num3; i++)
		{
			DateTimeOffset at = WorldClock.TimeIn(cities[i], now);
			float y = tile.Top + 38f + (float)i * 14.5f;
			string text = ClockFormat.Time(at);
			_text.Color = Paper.WithAlpha((byte)(230f * alpha));
			Text(canvas, text, num2, y, SKTextAlign.Right, _clockFont, _text);
			_text.Color = Secondary(176, alpha);
			Text(canvas, Ellipsize(Loc.T(cities[i].City), _clockFont, num2 - Measure(_clockFont, text) - 8f - num), num, y, SKTextAlign.Left, _clockFont, _text);
		}
	}
}
