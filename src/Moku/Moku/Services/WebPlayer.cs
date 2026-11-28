using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Moku.Configuration;
using Moku.Core.Integrations;
using Moku.Localization;
using Moku.Platform;
using Moku.Rendering;
using Moku.Scene;
using SkiaSharp;
using Vortice.DirectComposition;

namespace Moku.Services;

internal sealed class WebPlayer
{
	private enum Part
	{
		None,
		Grip,
		Back,
		Address,
		Video,
		Pin,
		Hide,
		Stop,
		Page,
		Extensions,
		PinnedExtension
	}

	private readonly record struct Chrome(SKRect Grip, SKRect Back, SKRect Address, SKRect Video, SKRect Pin, SKRect Hide, SKRect Stop, SKRect Page, float Radius, float PageRadius, float PageTopRadius, float Scale, SKRect Puzzle, SKRect[] PinnedIcons);

	private sealed record ExtensionView(BrowserExtension Extension, string LoadedId, string? Popup, string? Options, SKImage? Icon, string IconDataUri)
	{
		public string Url(string page)
		{
			return "chrome-extension://" + LoadedId + "/" + page;
		}
	}

	private sealed record PopupPage(CoreWebView2CompositionController Controller, IDCompositionVisual2 Visual, object VisualCom)
	{
		public CoreWebView2 Core { get; } = Controller.CoreWebView2;

		public bool Released { get; set; }
	}

	private const float HeaderDip = 44f;

	private const float InsetDip = 8f;

	private const float ButtonDip = 30f;

	private const float EdgeDip = 8f;

	private int _hoverPinned = -1;

	private SKFont? _font;

	private SKTypeface? _typeface;

	private FallbackText _text = new FallbackText();

	private float _fontScale;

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
		StrokeCap = SKStrokeCap.Round,
		StrokeJoin = SKStrokeJoin.Round
	};

	private string _addressText = "";

	private bool _editing;

	private bool _selectAll;

	private long _pinnedFlash;

	private Part _hover;

	private bool _pageCapture;

	private const int FailedFramesBeforeRebuild = 4;

	private int _framesFailed;

	private bool _drawing;

	private const int TimeoutsBeforeRebuild = 40;

	private const int BusyRetryMs = 500;

	private int _timeouts;

	private Timer? _busyRetry;

	private static readonly SKColor Paper = IslandRenderer.Paper;

	private static readonly SKColor PaperInk = IslandRenderer.Ink;

	private static readonly SKColor CloseRed = new SKColor(232, 59, 48);

	private const string EditableFocusedProbe = "(()=>{const e=document.activeElement;if(!e)return false;if(e.isContentEditable)return true;const t=e.tagName;return t==='INPUT'||t==='TEXTAREA'||t==='SELECT'||t==='IFRAME';})()";

	public static readonly IReadOnlyList<WebSite> BuiltIn = new global::_003C_003Ez__ReadOnlyArray<WebSite>(new WebSite[3]
	{
		new WebSite("ytmusic", "YT Music", "https://music.youtube.com/"),
		new WebSite("youtube", "YouTube", "https://www.youtube.com/"),
		new WebSite("spotify", "Spotify", "https://open.spotify.com/")
	});

	public static readonly WebSite AddSite = new WebSite("add", "Add a site", "https://www.google.com/");

	private const string PlayerHost = "player.moku";

	private const int DefaultWidth = 440;

	private const int DefaultHeight = 640;

	private const int MinWidth = 320;

	private const int MinHeight = 200;

	private DrawerWindow? _win;

	private GpuCompositionHost? _gpu;

	private CoreWebView2CompositionController? _controller;

	private CoreWebView2? _core;

	private IDCompositionVisual2? _pageVisual;

	private IDCompositionVisual2? _webVisual;

	private object? _webVisualCom;

	private bool _pageAttached;

	private bool _videoOnly;

	private Task? _starting;

	private int _generation;

	private bool _inDrag;

	private bool _teardownWanted;

	private bool _rebuildWanted;

	private string _siteKey = "";

	private WebSite? _site;

	private Timer? _reopenTimer;

	private const int ReopenAttempts = 12;

	private const int ReopenDelayMs = 500;

	private const uint DrawerFrameTimeoutMs = 2000u;

	private volatile bool _open;

	private volatile bool _passThrough;

	private bool _userPlaced;

	private RECT? _placed;

	private bool _resetRequested;

	private bool _fullScreenPage;

	private RECT _lastIsland;

	private (int W, int H)? _sizeBeforeVideo;

	private volatile string _pageHost = "";

	private Theme _theme = Theme.Resolve("black", "white");

	private double _cornerRadius = 36.0;

	private readonly WindowGlass _glass = new WindowGlass(64, 12.0, null);

	private bool _glassOn;

	private double _glassFps = 24.0;

	private volatile bool _keepGameInFront;

	private int _liveWidth;

	private int _liveHeight;

	private IReadOnlyList<BrowserExtension> _extensions = Array.Empty<BrowserExtension>();

	private bool _syncingExtensions;

	private bool _syncExtensionsAgain;

	private const int MaxPinnedIcons = 3;

	private CoreWebView2Environment? _environment;

	private IReadOnlyList<ExtensionView> _extensionViews = Array.Empty<ExtensionView>();

	private CoreWebView2CompositionController? _overlay;

	private IDCompositionVisual2? _overlayVisual;

	private IDCompositionVisual2? _overlayWebVisual;

	private object? _overlayCom;

	private bool _overlayOpen;

	private bool _overlayCapture;

	private SKRect _overlayRect;

	private string? _overlayFor;

	private SKRect _overlayAnchor;

	private Task<CoreWebView2CompositionController?>? _overlayStarting;

	private int _overlayStartingGeneration;

	private const int PopupMaxWidth = 800;

	private const int PopupMaxHeight = 600;

	private const string PopupExtentScript = "(()=>{const b=document.body;if(!b)return JSON.stringify([0,0]);let r=0,d=0;for(const e of b.querySelectorAll('*')){const x=e.getBoundingClientRect();if(x.width>0&&x.height>0){r=Math.max(r,x.right);d=Math.max(d,x.bottom);}}const s=getComputedStyle(b);r+=parseFloat(s.marginRight||0)+parseFloat(s.paddingRight||0);d+=parseFloat(s.marginBottom||0)+parseFloat(s.paddingBottom||0);return JSON.stringify([Math.ceil(r),Math.ceil(d)]);})()";

	private const string GearSvg = "<svg width=15 height=15 viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=1.75 stroke-linecap=round stroke-linejoin=round><path d='M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z'/><circle cx=12 cy=12 r=3/></svg>";

	private const string BrowserArguments = "--autoplay-policy=no-user-gesture-required --disable-direct-composition-video-overlays --disable-features=CalculateNativeWinOcclusion";

	private const string PreferH264Script = "(function(){if(!/(^|\\.)youtube(-nocookie)?\\.com$/.test(location.hostname))return;var heavy=/vp0?9|av01/i;if(window.MediaSource){var mt=MediaSource.isTypeSupported.bind(MediaSource);MediaSource.isTypeSupported=function(t){return heavy.test(t)?false:mt(t);};}var cp=HTMLMediaElement.prototype.canPlayType;HTMLMediaElement.prototype.canPlayType=function(t){return heavy.test(t)?'':cp.call(this,t);};if(navigator.mediaCapabilities){var dc=navigator.mediaCapabilities.decodingInfo.bind(navigator.mediaCapabilities);navigator.mediaCapabilities.decodingInfo=function(c){var t=c&&c.video&&c.video.contentType||'';return heavy.test(t)?Promise.resolve({supported:false,smooth:false,powerEfficient:false}):dc(c);};}})();";

	private const int PlaybackSampleMs = 15000;

	private const double DroppedShareWorthLogging = 0.05;

	private const int FramesWorthJudging = 60;

	private const string PlaybackProbe = "(function(){var v=[...document.querySelectorAll('video')].sort((a,b)=>b.clientWidth*b.clientHeight-a.clientWidth*a.clientHeight)[0];if(!v||v.paused||!v.getVideoPlaybackQuality)return null;var q=v.getVideoPlaybackQuality();return {total:q.totalVideoFrames,dropped:q.droppedVideoFrames,w:v.videoWidth,h:v.videoHeight};})()";

	private Timer? _playbackTimer;

	private long _lastTotalFrames = -1L;

	private long _lastDroppedFrames;

	private PopupPage? _popup;

	private bool AddSiteShown
	{
		get
		{
			if (_pinnedFlash > 0)
			{
				return true;
			}
			if (_videoOnly)
			{
				return false;
			}
			string text = ShownCore?.Source;
			if (string.IsNullOrEmpty(text))
			{
				return false;
			}
			try
			{
				Func<string, bool>? isSaved = IsSaved;
				return isSaved == null || !isSaved(text);
			}
			catch (Exception ex)
			{
				Log.Write("Add site: " + ex.Message);
				return true;
			}
		}
	}

	private string PinLabel
	{
		get
		{
			if (_pinnedFlash <= 0)
			{
				return Loc.T("Add site");
			}
			return Loc.T("Added");
		}
	}

	private static bool ButtonHeld => (Win32.GetAsyncKeyState(1) & 0x8000) != 0;

	public bool IsOpen => _open;

	public string SiteKey => _siteKey;

	public bool IsAlive => _controller != null;

	public string PageHost => _pageHost;

	public Func<string, bool>? IsSaved { get; set; }

	private float MorphRadiusPx => (float)(_cornerRadius * Scale);

	private static string ExtensionIndexFile => Path.Combine(ExtensionInstaller.Folder, "loaded.json");

	private double Scale => (double)(_win?.Dpi ?? 96) / 96.0;

	private bool HasExtensions => _extensions.Count > 0;

	private IReadOnlyList<ExtensionView> PinnedViews
	{
		get
		{
			List<ExtensionView> list = new List<ExtensionView>();
			list.AddRange(_extensionViews.Where((ExtensionView v) => v.Extension.Pinned && v.Extension.Enabled).Take(3));
			return new global::_003C_003Ez__ReadOnlyList<ExtensionView>(list);
		}
	}

	private CoreWebView2CompositionController? ShownController => _popup?.Controller ?? _controller;

	private CoreWebView2? ShownCore => _popup?.Core ?? _core;

	public event Action? Changed;

	public event Action<string, string, string>? Pinned;

	public event Action<IReadOnlyList<BrowserExtension>>? ExtensionsEdited;

	public event Action? ManageExtensionsRequested;

	private void DisposeChrome()
	{
		_text.Dispose();
		_text = new FallbackText();
		_font?.Dispose();
		_font = null;
		if (_typeface != null && _typeface != BrandFonts.Geist(SKFontStyleWeight.Normal))
		{
			_typeface.Dispose();
		}
		_typeface = null;
		_fontScale = 0f;
	}

	private Chrome Layout()
	{
		float num = (float)Scale;
		EnsureFonts(num);
		float num2 = _win?.Width ?? 0;
		float num3 = _win?.Height ?? 0;
		float num4 = 44f * num;
		float num5 = 8f * num;
		float num6 = 30f * num;
		float num7 = 4f * num;
		float y = (num4 - num6) / 2f;
		float x = 10f * num;
		SKRect grip = SKRect.Create(x, y, 14f * num, num6);
		x = grip.Right + num7;
		SKRect back = SKRect.Create(x, y, num6, num6);
		x = back.Right + num7;
		SKRect stop = SKRect.Create(num2 - 10f * num - num6, y, num6, num6);
		SKRect hide = SKRect.Create(stop.Left - num7 - num6, y, num6, num6);
		SKRect pin = SKRect.Empty;
		float left = hide.Left;
		if (AddSiteShown)
		{
			float num8 = 10f * num + 14f * num + 5f * num + _text.Measure(PinLabel, _font) + 12f * num;
			pin = SKRect.Create(hide.Left - num7 - num8, y, num8, num6);
			left = pin.Left;
		}
		SKRect video = SKRect.Create(left - num7 - num6, y, num6, num6);
		SKRect puzzle = SKRect.Empty;
		SKRect[] array = Array.Empty<SKRect>();
		float left2 = video.Left;
		if (HasExtensions)
		{
			puzzle = SKRect.Create(video.Left - num7 - num6, y, num6, num6);
			left2 = puzzle.Left;
			int count = PinnedViews.Count;
			array = new SKRect[count];
			for (int i = 0; i < count; i++)
			{
				array[i] = SKRect.Create(left2 - num7 - num6, y, num6, num6);
				left2 = array[i].Left;
			}
		}
		float num9 = 26f * num;
		SKRect address = new SKRect(x, (num4 - num9) / 2f, Math.Max(x + 20f * num, left2 - num7), (num4 + num9) / 2f);
		SKRect page = new SKRect(num5, num4, Math.Max(num5 + 1f, num2 - num5), Math.Max(num4 + 1f, num3 - num5));
		float num10 = (float)_cornerRadius * num;
		return new Chrome(grip, back, address, video, pin, hide, stop, page, num10, Math.Max(4f * num, num10 - num5), 6f * num, num, puzzle, array);
	}

	private void EnsureFonts(float scale)
	{
		if (_font == null || !(Math.Abs(_fontScale - scale) < 0.01f))
		{
			DisposeChrome();
			_fontScale = scale;
			_typeface = BrandFonts.ForUi(SKFontStyleWeight.Normal) ?? SKTypeface.FromFamilyName("Segoe UI Variable Text", SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright) ?? SKTypeface.FromFamilyName("Segoe UI");
			_font = new SKFont(_typeface, 12f * scale)
			{
				Subpixel = true,
				Edging = SKFontEdging.SubpixelAntialias
			};
		}
	}

	private void Draw()
	{
		if (_gpu == null || _win == null || _win.Width <= 0 || _win.Height <= 0 || !_open || _drawing || _rebuildWanted)
		{
			return;
		}
		if (_glassOn)
		{
			SyncGlass();
		}
		_drawing = true;
		try
		{
			_gpu.RenderFrame(DrawChrome);
			_framesFailed = 0;
			_timeouts = 0;
		}
		catch (TimeoutException ex) when (!_gpu.DeviceLost)
		{
			if (_timeouts++ == 0)
			{
				Log.Write("Web player draw waited on a busy GPU: " + ex.Message);
			}
			if (_timeouts >= 40)
			{
				_timeouts = 0;
				Rebuild();
			}
			else
			{
				RetryWhenIdle();
			}
		}
		catch (Exception ex2)
		{
			if (_framesFailed == 0)
			{
				Log.Write("Web player draw: " + ex2.Message);
			}
			if (_gpu.DeviceLost || ex2 is TimeoutException || ++_framesFailed >= 4)
			{
				Rebuild();
			}
		}
		finally
		{
			_drawing = false;
		}
	}

	private void RetryWhenIdle()
	{
		_busyRetry?.Dispose();
		int generation = _generation;
		_busyRetry = new Timer(delegate
		{
			UiThread.Post(delegate
			{
				if (generation == _generation && _open)
				{
					Draw();
				}
			});
		}, null, 500, -1);
	}

	private void DrawChrome(SKCanvas canvas)
	{
		Chrome l = Layout();
		EnsureFonts(l.Scale);
		canvas.Clear(SKColors.Transparent);
		SKColor color = _theme.Pill.WithAlpha(byte.MaxValue);
		SKRect sKRect = new SKRect(0f, 0f, _win.Width, _win.Height);
		using (GlassLease glassLease = (_glassOn ? _glass.Lease() : default(GlassLease)))
		{
			if (!LiquidGlass.FillCard(canvas, sKRect, l.Radius, l.Scale, glassLease.Picture, _theme.Pill, _glass.WindowOnScreen()))
			{
				_fill.Color = color;
				canvas.DrawRoundRect(sKRect, l.Radius, _fill);
			}
		}
		_stroke.Color = Paper.WithAlpha(26);
		_stroke.StrokeWidth = 1f;
		canvas.DrawRoundRect(SKRect.Inflate(new SKRect(0f, 0f, _win.Width, _win.Height), -0.5f, -0.5f), l.Radius, _stroke);
		_fill.Color = color;
		using SKRoundRect sKRoundRect = new SKRoundRect();
		SKRect page = l.Page;
		sKRoundRect.SetRectRadii(page,
		[
			new SKPoint(l.PageTopRadius, l.PageTopRadius),
			new SKPoint(l.PageTopRadius, l.PageTopRadius),
			new SKPoint(l.PageRadius, l.PageRadius),
			new SKPoint(l.PageRadius, l.PageRadius)
		]);
		canvas.DrawRoundRect(sKRoundRect, _fill);
		DrawGrip(canvas, l);
		DrawButton(canvas, l.Back, Part.Back, l);
		DrawButton(canvas, l.Video, Part.Video, l);
		if (!l.Pin.IsEmpty)
		{
			DrawButton(canvas, l.Pin, Part.Pin, l);
		}
		if (!l.Puzzle.IsEmpty)
		{
			DrawButton(canvas, l.Puzzle, Part.Extensions, l);
		}
		DrawPinnedIcons(canvas, l);
		DrawButton(canvas, l.Hide, Part.Hide, l);
		DrawButton(canvas, l.Stop, Part.Stop, l);
		DrawAddress(canvas, l);
	}

	private void DrawGrip(SKCanvas canvas, Chrome l)
	{
		_fill.Color = Paper.WithAlpha((byte)((_hover == Part.Grip) ? 208u : 128u));
		float radius = 1.1f * l.Scale;
		float num = 4f * l.Scale;
		for (int i = 0; i < 2; i++)
		{
			for (int j = -1; j <= 1; j++)
			{
				canvas.DrawCircle(l.Grip.MidX + ((i == 0) ? ((0f - num) / 2f) : (num / 2f)), l.Grip.MidY + (float)j * num, radius, _fill);
			}
		}
	}

	private void DrawButton(SKCanvas canvas, SKRect rect, Part part, Chrome l)
	{
		if (part == Part.Pin)
		{
			DrawAddSite(canvas, rect, l);
			return;
		}
		bool flag = (part == Part.Video && _videoOnly) || (part == Part.Extensions && _overlayOpen && _overlayFor == null);
		bool flag2 = _hover == part;
		if (part == Part.Stop && flag2)
		{
			_fill.Color = CloseRed;
			canvas.DrawOval(rect, _fill);
			Lucide.Draw(canvas, LucideIcon.X, rect.MidX, rect.MidY, 15f * l.Scale, SKColors.White);
			return;
		}
		if (flag || flag2)
		{
			_fill.Color = ((!flag) ? Paper.WithAlpha(20) : (flag2 ? new SKColor(220, 217, 210) : Paper));
			canvas.DrawRoundRect(rect, rect.Height / 2f, _fill);
		}
		if (!flag)
		{
			_stroke.Color = Paper.WithAlpha(46);
			_stroke.StrokeWidth = 1f;
			canvas.DrawRoundRect(SKRect.Inflate(rect, -0.5f, -0.5f), rect.Height / 2f, _stroke);
		}
		Lucide.Draw(canvas, part switch
		{
			Part.Back => LucideIcon.ArrowLeft, 
			Part.Video => LucideIcon.PictureInPicture, 
			Part.Pin => (_pinnedFlash > 0) ? LucideIcon.Check : LucideIcon.Plus, 
			Part.Hide => LucideIcon.Minus, 
			Part.Extensions => LucideIcon.Puzzle, 
			_ => LucideIcon.X, 
		}, rect.MidX, rect.MidY, 15f * l.Scale, flag ? PaperInk : Paper.WithAlpha(216));
	}

	private void DrawPinnedIcons(SKCanvas canvas, Chrome l)
	{
		IReadOnlyList<ExtensionView> pinnedViews = PinnedViews;
		for (int i = 0; i < l.PinnedIcons.Length && i < pinnedViews.Count; i++)
		{
			SKRect rect = l.PinnedIcons[i];
			bool flag = _overlayOpen && _overlayFor == pinnedViews[i].LoadedId;
			if (_hover == Part.PinnedExtension && _hoverPinned == i)
			{
				_fill.Color = Paper.WithAlpha(20);
				canvas.DrawOval(rect, _fill);
			}
			_stroke.Color = Paper.WithAlpha((byte)(flag ? 192 : 46));
			_stroke.StrokeWidth = 1f;
			canvas.DrawOval(SKRect.Inflate(rect, -0.5f, -0.5f), _stroke);
			float num = 16f * l.Scale;
			SKRect dest = SKRect.Create(rect.MidX - num / 2f, rect.MidY - num / 2f, num, num);
			SKImage icon = pinnedViews[i].Icon;
			if (icon != null)
			{
				canvas.DrawImage(icon, dest, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
			}
			else
			{
				Lucide.Draw(canvas, LucideIcon.Puzzle, rect.MidX, rect.MidY, 15f * l.Scale, Paper.WithAlpha(216));
			}
		}
	}

	private void DrawAddSite(SKCanvas canvas, SKRect rect, Chrome l)
	{
		float scale = l.Scale;
		if (_hover == Part.Pin)
		{
			_fill.Color = Paper.WithAlpha(20);
			canvas.DrawRoundRect(rect, rect.Height / 2f, _fill);
		}
		_stroke.Color = Paper.WithAlpha(46);
		_stroke.StrokeWidth = 1f;
		canvas.DrawRoundRect(SKRect.Inflate(rect, -0.5f, -0.5f), rect.Height / 2f, _stroke);
		float num = rect.Left + 10f * scale + 7f * scale;
		Lucide.Draw(canvas, (_pinnedFlash > 0) ? LucideIcon.Check : LucideIcon.Plus, num, rect.MidY, 14f * scale, Paper.WithAlpha(216));
		_ink.Color = Paper.WithAlpha(230);
		_text.Draw(canvas, PinLabel, num + 7f * scale + 5f * scale, rect.MidY + 4.2f * scale, SKTextAlign.Left, _font, _ink);
	}

	private void DrawAddress(SKCanvas canvas, Chrome l)
	{
		_fill.Color = Paper.WithAlpha((byte)(_editing ? 20u : ((_hover == Part.Address) ? 16u : 10u)));
		canvas.DrawRoundRect(l.Address, l.Address.Height / 2f, _fill);
		_stroke.Color = Paper.WithAlpha((byte)(_editing ? 77u : 38u));
		_stroke.StrokeWidth = 1f;
		canvas.DrawRoundRect(SKRect.Inflate(l.Address, -0.5f, -0.5f), l.Address.Height / 2f, _stroke);
		float num = 10f * l.Scale;
		string addressText = _addressText;
		float y = l.Address.MidY + 4f * l.Scale;
		canvas.Save();
		canvas.ClipRect(new SKRect(l.Address.Left + num * 0.6f, l.Address.Top, l.Address.Right - num * 0.6f, l.Address.Bottom));
		float num2 = _text.Measure(addressText, _font);
		float num3 = l.Address.Width - num * 2f;
		float num4 = ((_editing && num2 > num3) ? (l.Address.Right - num - num2) : (l.Address.Left + num));
		if (_selectAll && _editing)
		{
			_fill.Color = _theme.Accent.WithAlpha(102);
			canvas.DrawRect(new SKRect(num4, l.Address.Top + 4f * l.Scale, num4 + num2, l.Address.Bottom - 4f * l.Scale), _fill);
		}
		_ink.Color = Paper.WithAlpha(240);
		_text.Draw(canvas, addressText, num4, y, SKTextAlign.Left, _font, _ink);
		if (_editing && !_selectAll)
		{
			_fill.Color = Paper.WithAlpha(224);
			canvas.DrawRect(new SKRect(num4 + num2 + 1f, l.Address.Top + 5f * l.Scale, num4 + num2 + 1f + l.Scale, l.Address.Bottom - 5f * l.Scale), _fill);
		}
		canvas.Restore();
	}

	private Part PartAt(POINT p)
	{
		Chrome chrome = Layout();
		SKPoint pt = new SKPoint(p.X, p.Y);
		if (chrome.Grip.Contains(pt))
		{
			return Part.Grip;
		}
		if (chrome.Back.Contains(pt))
		{
			return Part.Back;
		}
		if (chrome.Video.Contains(pt))
		{
			return Part.Video;
		}
		if (!chrome.Pin.IsEmpty && chrome.Pin.Contains(pt))
		{
			return Part.Pin;
		}
		if (!chrome.Puzzle.IsEmpty && chrome.Puzzle.Contains(pt))
		{
			return Part.Extensions;
		}
		for (int i = 0; i < chrome.PinnedIcons.Length; i++)
		{
			if (chrome.PinnedIcons[i].Contains(pt))
			{
				_hoverPinned = i;
				return Part.PinnedExtension;
			}
		}
		if (chrome.Hide.Contains(pt))
		{
			return Part.Hide;
		}
		if (chrome.Stop.Contains(pt))
		{
			return Part.Stop;
		}
		if (chrome.Address.Contains(pt))
		{
			return Part.Address;
		}
		if (chrome.Page.Contains(pt))
		{
			return Part.Page;
		}
		return Part.None;
	}

	private void OnMouseMoved(POINT p, uint keys)
	{
		if (_overlayCapture || OverPanel(p))
		{
			if (_hover != 0)
			{
				_hover = Part.None;
				Draw();
			}
			SendToOverlay(CoreWebView2MouseEventKind.Move, keys, 0u, p);
			return;
		}
		Part part = ((EdgeAt(p) == 0) ? PartAt(p) : Part.None);
		if (part != _hover)
		{
			_hover = part;
			Draw();
		}
		if (part == Part.Page || _pageCapture)
		{
			SendToPage(CoreWebView2MouseEventKind.Move, keys, 0u, p);
		}
	}

	private void OnMouseLeft()
	{
		if (_hover != 0)
		{
			_hover = Part.None;
			Draw();
		}
		SendToPage(CoreWebView2MouseEventKind.Leave, 0u, 0u, default(POINT));
		if (_overlayOpen)
		{
			SendToOverlay(CoreWebView2MouseEventKind.Leave, 0u, 0u, default(POINT));
		}
	}

	private void OnMouseButton(POINT p, bool pressed)
	{
		if (_win == null)
		{
			return;
		}
		if (pressed)
		{
			int edge = EdgeAt(p);
			if (edge != 0)
			{
				if (ButtonHeld)
				{
					_userPlaced = true;
					RunDrag(delegate
					{
						_win.BeginSystemResize(edge);
					});
				}
				return;
			}
			Part part = PartAt(p);
			if (PanelTakesPress(p, part))
			{
				return;
			}
			bool flag = ((part == Part.Address || part == Part.Page) ? true : false);
			if (!flag && _editing)
			{
				_editing = false;
				_selectAll = false;
			}
			switch (part)
			{
			case Part.None:
			case Part.Grip:
				if (ButtonHeld)
				{
					_userPlaced = true;
					RunDrag(_win.BeginSystemMove);
				}
				break;
			case Part.Back:
				GoBack();
				break;
			case Part.Video:
				ToggleVideoOnlyAsync();
				break;
			case Part.Pin:
				PinCurrentAsync();
				break;
			case Part.Extensions:
				ToggleExtensionsMenu(Layout().Puzzle);
				break;
			case Part.PinnedExtension:
			{
				Chrome chrome = Layout();
				IReadOnlyList<ExtensionView> pinnedViews = PinnedViews;
				if (_hoverPinned >= 0 && _hoverPinned < pinnedViews.Count && _hoverPinned < chrome.PinnedIcons.Length)
				{
					OpenExtension(pinnedViews[_hoverPinned], chrome.PinnedIcons[_hoverPinned]);
				}
				break;
			}
			case Part.Hide:
				Hide();
				break;
			case Part.Stop:
				Stop();
				break;
			case Part.Address:
				FocusAddress(selectAll: true);
				break;
			case Part.Page:
				if (_editing)
				{
					_editing = false;
					_selectAll = false;
					Draw();
				}
				if (!_win.NoActivate && Win32.GetForegroundWindow() != _win.Handle)
				{
					_win.Activate();
				}
				FocusPage();
				_pageCapture = true;
				Win32.SetCapture(_win.Handle);
				SendToPage(CoreWebView2MouseEventKind.LeftButtonDown, 1u, 0u, p);
				break;
			}
		}
		else if (_overlayCapture)
		{
			_overlayCapture = false;
			Win32.ReleaseCapture();
			SendToOverlay(CoreWebView2MouseEventKind.LeftButtonUp, 0u, 0u, p);
		}
		else if (_pageCapture)
		{
			_pageCapture = false;
			Win32.ReleaseCapture();
			SendToPage(CoreWebView2MouseEventKind.LeftButtonUp, 0u, 0u, p);
			TakeKeyboardIfTypingAsync();
		}
	}

	private void RunDrag(Action drag)
	{
		_inDrag = true;
		_liveWidth = 0;
		_liveHeight = 0;
		try
		{
			drag();
		}
		finally
		{
			_inDrag = false;
			if (_glass.Dragging)
			{
				_glass.Dragging = false;
				SyncGlass();
			}
		}
		LayoutPage();
		RememberPlace();
		_win?.SetClickThrough(_passThrough);
		if (_win != null)
		{
			_win.NoActivate = _keepGameInFront;
		}
		if (_rebuildWanted)
		{
			_rebuildWanted = false;
			_teardownWanted = false;
			Rebuild();
		}
		else if (_teardownWanted)
		{
			_teardownWanted = false;
			Teardown();
			RaiseChanged();
		}
	}

	private void OnDoubleClick(POINT p)
	{
		if (EdgeAt(p) == 0)
		{
			switch (PartAt(p))
			{
			case Part.None:
			case Part.Grip:
				_userPlaced = false;
				_resetRequested = true;
				Place(_lastIsland);
				LayoutPage();
				Draw();
				break;
			case Part.Page:
				SendToPage(CoreWebView2MouseEventKind.LeftButtonDoubleClick, 1u, 0u, p);
				break;
			}
		}
	}

	private void OnMouseWheel(POINT p, int delta)
	{
		if (OverPanel(p))
		{
			SendToOverlay(CoreWebView2MouseEventKind.Wheel, 0u, (uint)delta, p);
		}
		else if (PartAt(p) == Part.Page)
		{
			SendToPage(CoreWebView2MouseEventKind.Wheel, 0u, (uint)delta, p);
		}
	}

	private void SendToPage(CoreWebView2MouseEventKind kind, uint keys, uint data, POINT p)
	{
		CoreWebView2CompositionController shownController = ShownController;
		if (shownController == null || !_pageAttached)
		{
			return;
		}
		try
		{
			SKRect page = Layout().Page;
			System.Drawing.Point point = ((kind == CoreWebView2MouseEventKind.Leave) ? System.Drawing.Point.Empty : new System.Drawing.Point((int)Math.Round((float)p.X - page.Left), (int)Math.Round((float)p.Y - page.Top)));
			shownController.SendMouseInput(kind, (CoreWebView2MouseEventVirtualKeys)keys, data, point);
		}
		catch (Exception ex)
		{
			Log.Write("Web player input: " + ex.Message);
		}
	}

	private void OnKeyDown(int key)
	{
		bool flag = (Win32.GetAsyncKeyState(17) & 0x8000) != 0;
		if (!_editing)
		{
			if (key == 27)
			{
				if (_fullScreenPage)
				{
					ExitPageFullScreen();
				}
				else
				{
					Hide();
				}
			}
			return;
		}
		switch (key)
		{
		case 27:
			_editing = false;
			_selectAll = false;
			FocusPage();
			Draw();
			break;
		case 13:
			Go();
			break;
		case 8:
			if (_selectAll)
			{
				_addressText = "";
				_selectAll = false;
			}
			else if (_addressText.Length > 0)
			{
				string addressText = _addressText;
				_addressText = addressText.Substring(0, addressText.Length - 1);
			}
			Draw();
			break;
		case 65:
			if (flag)
			{
				_selectAll = true;
				Draw();
			}
			break;
		case 86:
			if (flag)
			{
				Paste();
			}
			break;
		}
	}

	private void Paste()
	{
		try
		{
			string text = (Clipboard.ContainsText() ? Clipboard.GetText() : "");
			if (text.Length != 0)
			{
				_addressText = (_selectAll ? "" : _addressText) + text.Replace("\r", "").Replace("\n", "").Trim();
				_selectAll = false;
				Draw();
			}
		}
		catch (Exception ex)
		{
			Log.Write("Paste: " + ex.Message);
		}
	}

	private void OnCharTyped(char c)
	{
		if (_editing && !char.IsControl(c))
		{
			if (_selectAll)
			{
				_addressText = "";
				_selectAll = false;
			}
			_addressText += c;
			Draw();
		}
	}

	private void FocusAddress(bool selectAll)
	{
		if (_win != null)
		{
			if (_videoOnly)
			{
				_addressText = "";
				selectAll = false;
			}
			_editing = true;
			_selectAll = selectAll;
			if (_win.NoActivate)
			{
				_win.Activate();
			}
			Win32.SetFocus(_win.Handle);
			Draw();
		}
	}

	private async Task TakeKeyboardIfTypingAsync()
	{
		CoreWebView2 shownCore = ShownCore;
		if (shownCore == null || _win == null)
		{
			return;
		}
		try
		{
			if (!(await shownCore.ExecuteScriptAsync("(()=>{const e=document.activeElement;if(!e)return false;if(e.isContentEditable)return true;const t=e.tagName;return t==='INPUT'||t==='TEXTAREA'||t==='SELECT'||t==='IFRAME';})()") != "true") && _win != null)
			{
				if (Win32.GetForegroundWindow() != _win.Handle)
				{
					_win.Activate();
				}
				Win32.SetFocus(_win.Handle);
				FocusPage();
			}
		}
		catch (Exception ex)
		{
			Log.Write("Focus for typing: " + ex.Message);
		}
	}

	private void FocusPage()
	{
		try
		{
			ShownController?.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
		}
		catch (Exception ex)
		{
			Log.Write("Focus: " + ex.Message);
		}
	}

	private int EdgeAt(POINT p)
	{
		if (_win == null)
		{
			return 0;
		}
		double num = 8.0 * Scale;
		bool flag = (double)p.X < num;
		bool flag2 = (double)p.X >= (double)_win.Width - num;
		bool num2 = (double)p.Y < num;
		bool flag3 = (double)p.Y >= (double)_win.Height - num;
		if (num2)
		{
			if (!flag)
			{
				if (flag2)
				{
					return 14;
				}
				return 12;
			}
			return 13;
		}
		if (flag3)
		{
			if (!flag)
			{
				if (flag2)
				{
					return 17;
				}
				return 15;
			}
			return 16;
		}
		if (!flag)
		{
			if (flag2)
			{
				return 11;
			}
			return 0;
		}
		return 10;
	}

	private static nint CursorOf(CoreWebView2CompositionController? controller)
	{
		if (controller == null)
		{
			return 0;
		}
		try
		{
			return controller.Cursor;
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is COMException) ? 1 : 0) != 0)
		{
			return 0;
		}
	}

	private nint CursorAt(POINT p)
	{
		if (OverPanel(p))
		{
			return CursorOf(_overlay);
		}
		int num;
		switch (EdgeAt(p))
		{
		case 10:
		case 11:
			num = 32644;
			goto IL_0069;
		case 12:
		case 15:
			num = 32645;
			goto IL_0069;
		case 13:
		case 17:
			num = 32642;
			goto IL_0069;
		default:
			num = 32643;
			goto IL_0069;
		case 0:
			{
				return PartAt(p) switch
				{
					Part.Page => CursorOf(ShownController), 
					Part.Address => Win32.LoadCursorW(0, 32513), 
					Part.Grip => Win32.LoadCursorW(0, 32646), 
					Part.None => 0, 
					_ => Win32.LoadCursorW(0, 32649), 
				};
			}
			IL_0069:
			return Win32.LoadCursorW(0, num);
		}
	}

	private void RefreshCursor()
	{
		if (_win == null)
		{
			return;
		}
		CoreWebView2CompositionController shownController = ShownController;
		if (shownController == null)
		{
			return;
		}
		if (OverPanel(_win.Cursor))
		{
			nint num = CursorOf(_overlay);
			if (num != 0)
			{
				Win32.SetCursor(num);
			}
		}
		else if (PartAt(_win.Cursor) == Part.Page)
		{
			nint num2 = CursorOf(shownController);
			if (num2 != 0)
			{
				Win32.SetCursor(num2);
			}
		}
	}

	private static string PlayerFolder()
	{
		string text = Path.Combine(AppPaths.DataDirectory, "webplayer-page");
		Directory.CreateDirectory(text);
		string path = Path.Combine(text, "video.html");
		try
		{
			if (!File.Exists(path) || File.ReadAllText(path) != "<!doctype html><html><head><meta charset=\"utf-8\"><title>Video</title>\n<style>html,body{margin:0;height:100%;background:#000;overflow:hidden}iframe{width:100%;height:100%;border:0;display:block}</style></head>\n<body><script>\nvar q=new URLSearchParams(location.search),v=q.get('v')||'',t=q.get('t')||'0';\ndocument.write('<iframe src=\"https://www.youtube.com/embed/'+encodeURIComponent(v)+'?autoplay=1&start='+encodeURIComponent(t)+'&rel=0&modestbranding=1\" referrerpolicy=\"origin\" allow=\"autoplay; encrypted-media; picture-in-picture\" allowfullscreen></iframe>');\n</script></body></html>")
			{
				File.WriteAllText(path, "<!doctype html><html><head><meta charset=\"utf-8\"><title>Video</title>\n<style>html,body{margin:0;height:100%;background:#000;overflow:hidden}iframe{width:100%;height:100%;border:0;display:block}</style></head>\n<body><script>\nvar q=new URLSearchParams(location.search),v=q.get('v')||'',t=q.get('t')||'0';\ndocument.write('<iframe src=\"https://www.youtube.com/embed/'+encodeURIComponent(v)+'?autoplay=1&start='+encodeURIComponent(t)+'&rel=0&modestbranding=1\" referrerpolicy=\"origin\" allow=\"autoplay; encrypted-media; picture-in-picture\" allowfullscreen></iframe>');\n</script></body></html>");
			}
		}
		catch (Exception ex)
		{
			Log.Write("Player page: " + ex.Message);
		}
		return text;
	}

	private void RaiseChanged()
	{
		this.Changed?.Invoke();
	}

	public void SetGlass(bool on, double framesPerSecond)
	{
		UiThread.Post(delegate
		{
			_glassOn = on;
			_glassFps = framesPerSecond;
			SyncGlass();
			Draw();
		});
	}

	private void SyncGlass()
	{
		_glass.Sync(_win?.Handle ?? 0, _glassOn && _open && _win != null, _glassFps, delegate
		{
			UiThread.Post(delegate
			{
				if (_open)
				{
					Draw();
				}
			});
		});
	}

	public void SetTheme(Theme theme, double cornerRadius)
	{
		_theme = theme;
		_cornerRadius = cornerRadius;
		UiThread.Post(delegate
		{
			ApplyPageBackground();
			Draw();
		});
	}

	public void Open(WebSite site, RECT islandPhysical, double scale)
	{
		UiThread.Post(delegate
		{
			try
			{
				EnsureWindow();
				bool flag = _siteKey == site.Key;
				_siteKey = site.Key;
				_site = site;
				_lastIsland = islandPhysical;
				Place(islandPhysical);
				bool passThrough = _passThrough;
				bool flag2 = !_win.Visible && !passThrough;
				if (flag2)
				{
					LiquidMorph.Open(ScreenRect(), MorphRadiusPx, delegate
					{
						if (_open && _win != null)
						{
							_win.Show(visible: true, !_passThrough);
							if (!_passThrough)
							{
								if (_siteKey == AddSite.Key)
								{
									FocusAddress(selectAll: true);
								}
								else
								{
									FocusPage();
								}
							}
							Draw();
						}
					});
				}
				else
				{
					_win.Show(visible: true, !passThrough);
				}
				if (_controller != null)
				{
					_controller.IsVisible = true;
				}
				if ((object)_popup != null)
				{
					_popup.Controller.IsVisible = true;
				}
				_open = true;
				SyncGlass();
				if (_controller == null)
				{
					if (_starting == null)
					{
						_starting = InitializeAsync(site.Url);
					}
				}
				else if (!flag)
				{
					ClosePopup();
					_core.Navigate(site.Url);
				}
				if (!passThrough && !flag2)
				{
					if (site.Key == AddSite.Key)
					{
						FocusAddress(selectAll: true);
					}
					else
					{
						FocusPage();
					}
				}
				Draw();
			}
			catch (Exception ex)
			{
				Log.Write("Web player could not open: " + ex.Message);
				_open = false;
			}
			this.Changed?.Invoke();
		});
	}

	public void SetPassThrough(bool value)
	{
		if (_passThrough == value)
		{
			return;
		}
		_passThrough = value;
		UiThread.Post(delegate
		{
			if (!_inDrag)
			{
				_win?.SetClickThrough(_passThrough);
			}
		});
	}

	public void SetKeepGameInFront(bool value)
	{
		if (_keepGameInFront == value)
		{
			return;
		}
		_keepGameInFront = value;
		UiThread.Post(delegate
		{
			if (_win != null && !_inDrag)
			{
				_win.NoActivate = _keepGameInFront;
			}
		});
	}

	public void Hide()
	{
		UiThread.Post(delegate
		{
			if (_controller != null)
			{
				_controller.IsVisible = false;
			}
			if ((object)_popup != null)
			{
				_popup.Controller.IsVisible = false;
			}
			DrainIntoIsland();
			_win?.Show(visible: false);
			_open = false;
			SyncGlass();
			_editing = false;
			this.Changed?.Invoke();
		});
	}

	public void Stop()
	{
		UiThread.Post(delegate
		{
			if (!_inDrag)
			{
				DrainIntoIsland();
			}
			_win?.Show(visible: false);
			_open = false;
			_editing = false;
			if (_inDrag)
			{
				_teardownWanted = true;
			}
			else
			{
				Teardown();
				this.Changed?.Invoke();
			}
		});
	}

	private RECT ScreenRect()
	{
		if (_win == null || !Win32.GetWindowRect(_win.Handle, out var lpRect))
		{
			return default(RECT);
		}
		return lpRect;
	}

	private void DrainIntoIsland()
	{
		DrawerWindow win = _win;
		if (win != null && win.Visible && !_passThrough)
		{
			LiquidMorph.Close(ScreenRect(), MorphRadiusPx);
		}
		else if (_open)
		{
			LiquidMorph.Cancel();
		}
	}

	public void Toggle(WebSite site, RECT islandPhysical, double scale)
	{
		if (_open && _siteKey == site.Key)
		{
			Hide();
		}
		else
		{
			Open(site, islandPhysical, scale);
		}
	}

	private void Rebuild()
	{
		if (_inDrag)
		{
			_rebuildWanted = true;
			if (_win != null)
			{
				Win32.PostMessageW(_win.Handle, 31u, 0, 0);
			}
			return;
		}
		WebSite site = _site;
		RECT lastIsland = _lastIsland;
		bool open = _open;
		_open = false;
		Teardown();
		RaiseChanged();
		if (open && (object)site != null)
		{
			Log.Write("Web player: rebuilding the drawer after the device was lost.");
			ReopenAfterLoss(site, lastIsland, 1);
		}
	}

	private void ReopenAfterLoss(WebSite site, RECT island, int attempt)
	{
		if (attempt > 12)
		{
			Log.Write("Web player: no graphics device came back; the drawer stays closed.");
			return;
		}
		_reopenTimer?.Dispose();
		_reopenTimer = new Timer(delegate
		{
			UiThread.Post(delegate
			{
				Open(site, island, 1.0);
				if (!_open)
				{
					ReopenAfterLoss(site, island, attempt + 1);
				}
			});
		}, null, 500, -1);
	}

	private void Teardown()
	{
		RememberPlace();
		StopPlaybackWatch();
		_generation++;
		_starting = null;
		ClosePopup();
		try
		{
			if (_controller != null)
			{
				_controller.RootVisualTarget = null;
				_controller.Close();
			}
		}
		catch (Exception ex)
		{
			Log.Write("Web player teardown: " + ex.Message);
		}
		_controller = null;
		_core = null;
		_pageAttached = false;
		if (_webVisualCom != null)
		{
			try
			{
				Marshal.ReleaseComObject(_webVisualCom);
			}
			catch (Exception ex2)
			{
				Log.Write("Web player release: " + ex2.Message);
			}
			_webVisualCom = null;
		}
		try
		{
			if ((object)_pageVisual != null && _gpu != null)
			{
				if ((object)_webVisual != null)
				{
					_pageVisual.RemoveVisual(_webVisual);
				}
				_gpu.RootVisual.RemoveVisual(_pageVisual);
				_gpu.CommitComposition();
			}
		}
		catch (Exception ex3)
		{
			Log.Write("Web player visual: " + ex3.Message);
		}
		_webVisual?.Dispose();
		_webVisual = null;
		_pageVisual?.Dispose();
		_pageVisual = null;
		_glass.Sync(0, on: false, 0.0, delegate
		{
		});
		DisposeOverlay();
		_gpu?.Dispose();
		_gpu = null;
		_win?.Dispose();
		_win = null;
		DisposeChrome();
	}

	private void EnsureWindow()
	{
		if (_win != null)
		{
			return;
		}
		DrawerWindow drawerWindow = new DrawerWindow
		{
			NoActivate = _keepGameInFront
		};
		drawerWindow.Create(0, 0, 440, 640);
		double num = (double)drawerWindow.Dpi / 96.0;
		drawerWindow.MinSize = new POINT
		{
			X = (int)(320.0 * num),
			Y = (int)(200.0 * num)
		};
		drawerWindow.Paint += Draw;
		drawerWindow.Resized += OnResized;
		drawerWindow.MouseMoved += OnMouseMoved;
		drawerWindow.Moved += delegate
		{
			if (_glassOn)
			{
				_glass.Dragging = _inDrag;
				SyncGlass();
				Draw();
			}
		};
		drawerWindow.MouseButton += OnMouseButton;
		drawerWindow.MouseWheel += OnMouseWheel;
		drawerWindow.DoubleClicked += OnDoubleClick;
		drawerWindow.MouseLeft += OnMouseLeft;
		drawerWindow.KeyDown += OnKeyDown;
		drawerWindow.CharTyped += OnCharTyped;
		drawerWindow.Closed += Hide;
		drawerWindow.CursorFor = CursorAt;
		drawerWindow.SetClickThrough(_passThrough);
		_win = drawerWindow;
		try
		{
			_gpu = new GpuCompositionHost
			{
				FrameTimeoutMs = 2000u
			};
			_gpu.Initialize(drawerWindow.Handle, drawerWindow.Width, drawerWindow.Height);
		}
		catch (Exception)
		{
			_gpu?.Dispose();
			_gpu = null;
			_win = null;
			drawerWindow.Dispose();
			throw;
		}
	}

	private async Task InitializeAsync(string url)
	{
		_ = 2;
		try
		{
			string environmentVariable = Environment.GetEnvironmentVariable("MOKU_WEBPLAYER_DATA");
			string userDataFolder = ((environmentVariable != null && environmentVariable.Length > 0) ? environmentVariable : Path.Combine(AppPaths.DataDirectory, "webplayer"));
			int generation = _generation;
			CoreWebView2Environment coreWebView2Environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder, new CoreWebView2EnvironmentOptions
			{
				Language = Loc.Current.Code,
				AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required --disable-accelerated-video-decode --disable-direct-composition-video-overlays --disable-features=CalculateNativeWinOcclusion",
				AreBrowserExtensionsEnabled = true
			});
			if (_win == null || generation != _generation)
			{
				return;
			}
			_environment = coreWebView2Environment;
			CoreWebView2CompositionController coreWebView2CompositionController = await coreWebView2Environment.CreateCoreWebView2CompositionControllerAsync(_win.Handle);
			if (_win == null || generation != _generation)
			{
				coreWebView2CompositionController.Close();
				return;
			}
			_controller = coreWebView2CompositionController;
			_core = coreWebView2CompositionController.CoreWebView2;
			coreWebView2CompositionController.ShouldDetectMonitorScaleChanges = false;
			coreWebView2CompositionController.RasterizationScale = Scale;
			coreWebView2CompositionController.CursorChanged += delegate
			{
				RefreshCursor();
			};
			AttachPageVisual();
			CoreWebView2 core = _core;
			core.Settings.AreDefaultContextMenusEnabled = false;
			core.Settings.IsStatusBarEnabled = false;
			core.Settings.AreDevToolsEnabled = false;
			core.Settings.IsZoomControlEnabled = false;
			core.Settings.IsGeneralAutofillEnabled = true;
			core.Settings.IsPasswordAutosaveEnabled = true;
			core.ProcessFailed += delegate(object? _, CoreWebView2ProcessFailedEventArgs e)
			{
				OnProcessFailed(e, generation);
			};
			core.NewWindowRequested += OnNewWindowRequested;
			core.SetVirtualHostNameToFolderMapping("player.moku", PlayerFolder(), CoreWebView2HostResourceAccessKind.Allow);
			core.SourceChanged += delegate
			{
				_videoOnly = core.Source.Contains("player.moku", StringComparison.OrdinalIgnoreCase);
				_pageHost = (Uri.TryCreate(core.Source, UriKind.Absolute, out Uri result) ? result.Host : "");
				if (!_editing && (object)_popup == null)
				{
					_addressText = (_videoOnly ? Loc.T("Video only") : core.Source);
					Draw();
				}
			};
			core.DocumentTitleChanged += delegate
			{
				Draw();
			};
			coreWebView2CompositionController.AcceleratorKeyPressed += OnPageKey;
			core.ContainsFullScreenElementChanged += delegate
			{
				_fullScreenPage = core.ContainsFullScreenElement;
			};
			ApplyPageBackground();
			await core.AddScriptToExecuteOnDocumentCreatedAsync("(function(){if(!/(^|\\.)youtube(-nocookie)?\\.com$/.test(location.hostname))return;var heavy=/vp0?9|av01/i;if(window.MediaSource){var mt=MediaSource.isTypeSupported.bind(MediaSource);MediaSource.isTypeSupported=function(t){return heavy.test(t)?false:mt(t);};}var cp=HTMLMediaElement.prototype.canPlayType;HTMLMediaElement.prototype.canPlayType=function(t){return heavy.test(t)?'':cp.call(this,t);};if(navigator.mediaCapabilities){var dc=navigator.mediaCapabilities.decodingInfo.bind(navigator.mediaCapabilities);navigator.mediaCapabilities.decodingInfo=function(c){var t=c&&c.video&&c.video.contentType||'';return heavy.test(t)?Promise.resolve({supported:false,smooth:false,powerEfficient:false}):dc(c);};}})();");
			if (_win != null && generation == _generation)
			{
				StartPlaybackWatch();
				core.Navigate(url);
				core.NavigationCompleted += FirstLoad;
			}
			void FirstLoad(object? sender, CoreWebView2NavigationCompletedEventArgs e)
			{
				core.NavigationCompleted -= FirstLoad;
				if (generation == _generation)
				{
					SyncExtensionsAsync(core);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("WebView2 unavailable: " + ex.Message);
			_addressText = Loc.T("The web player needs the Microsoft Edge WebView2 runtime.");
			Draw();
		}
		finally
		{
			_starting = null;
		}
	}

	private void OnProcessFailed(CoreWebView2ProcessFailedEventArgs e, int generation)
	{
		Log.Write($"Web player: {e.ProcessFailedKind} ({e.Reason}, exit code {e.ExitCode})");
		if (e.ProcessFailedKind != 0)
		{
			return;
		}
		UiThread.Post(delegate
		{
			if (generation == _generation)
			{
				Rebuild();
			}
		});
	}

	private void AttachPageVisual()
	{
		if (_controller == null || _gpu == null || _pageAttached)
		{
			return;
		}
		try
		{
			_pageVisual = _gpu.CompositionDevice.CreateVisual();
			_webVisual = _gpu.CompositionDevice.CreateVisual();
			_pageVisual.SetBorderMode(BorderMode.Soft).CheckError();
			_webVisual.SetBorderMode(BorderMode.Soft).CheckError();
			_pageVisual.AddVisual(_webVisual, true, null).CheckError();
			_gpu.RootVisual.AddVisual(_pageVisual, true, null).CheckError();
			_webVisualCom = Marshal.GetObjectForIUnknown(_webVisual.NativePointer);
			_controller.RootVisualTarget = _webVisualCom;
			_controller.IsVisible = true;
			_pageAttached = true;
			LayoutPage();
		}
		catch (Exception ex)
		{
			Log.Write("Web player composition: " + ex.Message);
		}
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmFlush();

	private void LayoutPage(bool live = false)
	{
		if (_controller == null || _gpu == null || (object)_pageVisual == null || _win == null)
		{
			return;
		}
		Chrome chrome = Layout();
		int num = Math.Max(1, (int)Math.Round(chrome.Page.Width));
		int num2 = Math.Max(1, (int)Math.Round(chrome.Page.Height));
		int num3 = (live ? Math.Max(num, _liveWidth) : num);
		int num4 = (live ? Math.Max(num2, _liveHeight) : num2);
		if (!live)
		{
			_liveWidth = 0;
			_liveHeight = 0;
		}
		else
		{
			int liveWidth = num3;
			int liveHeight = num4;
			_liveWidth = liveWidth;
			_liveHeight = liveHeight;
		}
		try
		{
			_pageVisual.SetOffsetX(chrome.Page.Left).CheckError();
			_pageVisual.SetOffsetY(chrome.Page.Top).CheckError();
			IDCompositionRectangleClip iDCompositionRectangleClip = _gpu.CompositionDevice.CreateRectangleClip();
			iDCompositionRectangleClip.SetLeft(0f).CheckError();
			iDCompositionRectangleClip.SetTop(0f).CheckError();
			iDCompositionRectangleClip.SetRight(num).CheckError();
			iDCompositionRectangleClip.SetBottom(num2).CheckError();
			iDCompositionRectangleClip.SetTopLeftRadiusX(chrome.PageTopRadius).CheckError();
			iDCompositionRectangleClip.SetTopLeftRadiusY(chrome.PageTopRadius).CheckError();
			iDCompositionRectangleClip.SetTopRightRadiusX(chrome.PageTopRadius).CheckError();
			iDCompositionRectangleClip.SetTopRightRadiusY(chrome.PageTopRadius).CheckError();
			iDCompositionRectangleClip.SetBottomLeftRadiusX(chrome.PageRadius).CheckError();
			iDCompositionRectangleClip.SetBottomLeftRadiusY(chrome.PageRadius).CheckError();
			iDCompositionRectangleClip.SetBottomRightRadiusX(chrome.PageRadius).CheckError();
			iDCompositionRectangleClip.SetBottomRightRadiusY(chrome.PageRadius).CheckError();
			_pageVisual.SetClip(iDCompositionRectangleClip).CheckError();
			iDCompositionRectangleClip.Dispose();
			_gpu.CommitComposition();
			_controller.RasterizationScale = Scale;
			_controller.Bounds = new Rectangle(0, 0, num3, num4);
			CoreWebView2CompositionController coreWebView2CompositionController = _popup?.Controller;
			if (coreWebView2CompositionController != null)
			{
				coreWebView2CompositionController.RasterizationScale = Scale;
				coreWebView2CompositionController.Bounds = _controller.Bounds;
			}
		}
		catch (Exception ex)
		{
			Log.Write("Web player layout: " + ex.Message);
		}
	}

	private void ApplyPageBackground()
	{
		if (_controller == null)
		{
			return;
		}
		SKColor pill = _theme.Pill;
		try
		{
			_controller.DefaultBackgroundColor = Color.FromArgb(255, pill.Red, pill.Green, pill.Blue);
			CoreWebView2CompositionController coreWebView2CompositionController = _popup?.Controller;
			if (coreWebView2CompositionController != null)
			{
				coreWebView2CompositionController.DefaultBackgroundColor = _controller.DefaultBackgroundColor;
			}
		}
		catch (Exception ex)
		{
			Log.Write("Web player background: " + ex.Message);
		}
	}

	private void OnResized(int width, int height)
	{
		try
		{
			CloseOverlay();
			_gpu?.Resize(width, height);
			Draw();
			LayoutPage(_inDrag);
			if (_inDrag)
			{
				DwmFlush();
			}
			_userPlaced = true;
			RememberPlace();
		}
		catch (Exception ex)
		{
			Log.Write("Web player resize: " + ex.Message);
		}
	}

	private void Go()
	{
		string text = _addressText.Trim();
		CoreWebView2 shownCore = ShownCore;
		if (shownCore != null && text.Length != 0)
		{
			string uri = (text.Contains("://") ? text : ((text.Contains('.') && !text.Contains(' ')) ? ("https://" + text) : ("https://www.google.com/search?q=" + Uri.EscapeDataString(text))));
			shownCore.Navigate(uri);
			_editing = false;
			FocusPage();
			Draw();
		}
	}

	private async Task ToggleVideoOnlyAsync()
	{
		CoreWebView2 core = _core;
		if (core == null || _win == null)
		{
			return;
		}
		try
		{
			Uri uri = new Uri(core.Source);
			string host = uri.Host.ToLowerInvariant();
			bool isYouTube = host.EndsWith("youtube.com");
			NameValueCollection query = HttpUtility.ParseQueryString(uri.Query);
			int value = await CurrentTimeAsync(core);
			if (host == "player.moku")
			{
				string value2 = query["v"] ?? "";
				core.Navigate($"https://www.youtube.com/watch?v={value2}&t={query["t"] ?? "0"}s");
				(int, int)? sizeBeforeVideo = _sizeBeforeVideo;
				if (sizeBeforeVideo.HasValue)
				{
					(int, int) valueOrDefault = sizeBeforeVideo.GetValueOrDefault();
					Resize(valueOrDefault.Item1, valueOrDefault.Item2);
					_sizeBeforeVideo = null;
				}
				return;
			}
			string text = ((!isYouTube) ? null : ((uri.AbsolutePath == "/watch") ? query["v"] : (uri.AbsolutePath.StartsWith("/shorts/") ? uri.AbsolutePath.Substring("/shorts/".Length) : null)));
			if (text != null && text.Length > 0)
			{
				core.Navigate($"https://{"player.moku"}/video.html?v={Uri.EscapeDataString(text)}&t={value}");
				_sizeBeforeVideo.GetValueOrDefault();
				if (!_sizeBeforeVideo.HasValue)
				{
					(int, int) value3 = (_win.Width, _win.Height);
					_sizeBeforeVideo = value3;
				}
				int num = (int)Math.Round(480.0 * Scale);
				Resize(num, (int)Math.Round((double)num * 9.0 / 16.0 + 52.0 * Scale));
			}
			else if ((await core.ExecuteScriptAsync("(function(){var v=[...document.querySelectorAll('video')].sort((a,b)=>b.clientWidth*b.clientHeight-a.clientWidth*a.clientHeight)[0];if(!v)return 'none';if(document.pictureInPictureElement){document.exitPictureInPicture();return 'out';}v.requestPictureInPicture().then(()=>{},e=>console.log(e));return 'in';})()")).Contains("none"))
			{
				_addressText = Loc.T("No video on this page.");
				Draw();
			}
		}
		catch (Exception ex)
		{
			Log.Write("Video only: " + ex.Message);
		}
	}

	private static async Task<int> CurrentTimeAsync(CoreWebView2 core)
	{
		try
		{
			int result;
			return int.TryParse(await core.ExecuteScriptAsync("(function(){var v=document.querySelector('video');return v?Math.floor(v.currentTime):0;})()"), out result) ? Math.Max(0, result) : 0;
		}
		catch (Exception)
		{
			return 0;
		}
	}

	public void SetExtensions(IReadOnlyList<BrowserExtension> extensions)
	{
		_extensions = extensions;
		UiThread.Post(delegate
		{
			CoreWebView2 core = _core;
			if (core != null)
			{
				SyncExtensionsAsync(core);
			}
		});
	}

	private async Task SyncExtensionsAsync(CoreWebView2 core)
	{
		if (_syncingExtensions)
		{
			_syncExtensionsAgain = true;
			return;
		}
		_syncingExtensions = true;
		try
		{
			do
			{
				_syncExtensionsAgain = false;
				await SyncExtensionsOnceAsync(core);
			}
			while (_syncExtensionsAgain && core == _core);
		}
		finally
		{
			_syncingExtensions = false;
		}
	}

	private async Task SyncExtensionsOnceAsync(CoreWebView2 core)
	{
		_ = 6;
		try
		{
			IReadOnlyList<BrowserExtension> wanted = _extensions;
			Dictionary<string, string> index = LoadExtensionIndex();
			if (wanted.Count == 0 && index.Count == 0)
			{
				return;
			}
			IReadOnlyList<CoreWebView2BrowserExtension> readOnlyList;
			try
			{
				readOnlyList = await core.Profile.GetBrowserExtensionsAsync();
			}
			catch (COMException ex)
			{
				Log.Write($"Extensions: list unavailable (0x{ex.HResult:X8}); adding what is missing");
				readOnlyList = Array.Empty<CoreWebView2BrowserExtension>();
			}
			Dictionary<string, CoreWebView2BrowserExtension> byId = readOnlyList.ToDictionary((CoreWebView2BrowserExtension e) => e.Id);
			HashSet<string> keep = (from e in wanted
				select index.GetValueOrDefault(e.Folder) into id
				where id != null
				select id).ToHashSet();
			HashSet<string> ours = index.Values.ToHashSet();
			foreach (CoreWebView2BrowserExtension item in readOnlyList)
			{
				if (ours.Contains(item.Id) && !keep.Contains(item.Id))
				{
					await item.RemoveAsync();
				}
			}
			foreach (BrowserExtension extension in wanted)
			{
				ShimChange shimChange = ExtensionInstaller.Shim(extension.Folder);
				if (shimChange != 0 && index.TryGetValue(extension.Folder, out string value) && byId.TryGetValue(value, out var old))
				{
					if (shimChange == ShimChange.Manifest)
					{
						byId.Remove(value);
						await old.RemoveAsync();
					}
					else if (old.IsEnabled)
					{
						await old.EnableAsync(IsEnabled: false);
						await old.EnableAsync(IsEnabled: true);
					}
				}
				if (!index.TryGetValue(extension.Folder, out string value2) || !byId.TryGetValue(value2, out var value3))
				{
					if (!Directory.Exists(extension.Folder))
					{
						Log.Write("Extension " + extension.Name + ": its folder is gone");
						continue;
					}
					try
					{
						value3 = await core.Profile.AddBrowserExtensionAsync(extension.Folder);
					}
					catch (COMException ex2)
					{
						Log.Write($"Extension {extension.Name} would not load (0x{ex2.HResult:X8}) from {extension.Folder}");
						continue;
					}
					index[extension.Folder] = value3.Id;
					SaveExtensionIndex(index);
					Log.Write("Extension loaded: " + value3.Name);
				}
				if (value3.IsEnabled != extension.Enabled)
				{
					await value3.EnableAsync(extension.Enabled);
				}
				old = null;
			}
			foreach (string item2 in index.Keys.Where((string f) => wanted.All((BrowserExtension e) => e.Folder != f)).ToList())
			{
				index.Remove(item2);
			}
			SaveExtensionIndex(index);
			RefreshExtensionViews(index);
		}
		catch (Exception ex3)
		{
			Log.Write($"Extensions: {ex3.GetType().Name} 0x{ex3.HResult:X8} {ex3.Message} (WebView2 {CoreWebView2Environment.GetAvailableBrowserVersionString()})");
		}
	}

	private static Dictionary<string, string> LoadExtensionIndex()
	{
		try
		{
			return File.Exists(ExtensionIndexFile) ? (JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(ExtensionIndexFile)) ?? new Dictionary<string, string>()) : new Dictionary<string, string>();
		}
		catch (Exception ex) when (((ex is IOException || ex is JsonException) ? 1 : 0) != 0)
		{
			return new Dictionary<string, string>();
		}
	}

	private static void SaveExtensionIndex(Dictionary<string, string> index)
	{
		try
		{
			Directory.CreateDirectory(ExtensionInstaller.Folder);
			File.WriteAllText(ExtensionIndexFile, JsonSerializer.Serialize(index));
		}
		catch (IOException ex)
		{
			Log.Write("Extensions index: " + ex.Message);
		}
	}

	private async Task PinCurrentAsync()
	{
		CoreWebView2 shownCore = ShownCore;
		if (shownCore == null)
		{
			return;
		}
		try
		{
			string url = shownCore.Source;
			string name = shownCore.DocumentTitle;
			if (string.IsNullOrWhiteSpace(name))
			{
				name = new Uri(url).Host;
			}
			int num = name.LastIndexOf(" - ", StringComparison.Ordinal);
			if (num > 0 && name.Length - num < 24)
			{
				name = name.Substring(num + 3);
			}
			if (name.Length > 24)
			{
				name = name.Substring(0, 24).TrimEnd();
			}
			string iconFile = "";
			try
			{
				using Stream stream = await shownCore.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
				if (stream != null && stream.Length > 0)
				{
					string text = Path.Combine(AppPaths.DataDirectory, "webicons");
					Directory.CreateDirectory(text);
					iconFile = Path.Combine(text, $"{new Uri(url).Host}-{DateTime.Now:yyyyMMddHHmmss}.png");
					using FileStream file = File.Create(iconFile);
					await stream.CopyToAsync(file);
				}
			}
			catch (Exception ex)
			{
				Log.Write("Favicon unavailable: " + ex.Message);
			}
			this.Pinned?.Invoke(name, url, iconFile);
			_pinnedFlash = Environment.TickCount64;
			Draw();
			Task.Delay(1500).ContinueWith(delegate
			{
				UiThread.Post(delegate
				{
					_pinnedFlash = 0L;
					Draw();
				});
			});
		}
		catch (Exception ex2)
		{
			Log.Write("Pin: " + ex2.Message);
		}
	}

	private void ExitPageFullScreen()
	{
		try
		{
			_core?.ExecuteScriptAsync("document.exitFullscreen && document.exitFullscreen();");
		}
		catch (Exception ex)
		{
			Log.Write("Exit fullscreen: " + ex.Message);
		}
	}

	private void Resize(int width, int height)
	{
		if (_win != null)
		{
			Win32.GetWindowRect(_win.Handle, out var lpRect);
			_win.SetBounds(lpRect.Left, lpRect.Top, Math.Max(320, width), Math.Max(200, height));
		}
	}

	private void RememberPlace()
	{
		if (_win == null || !_userPlaced)
		{
			return;
		}
		Win32.GetWindowRect(_win.Handle, out var rect);
		if (rect.Width <= 0 || rect.Height <= 0)
		{
			return;
		}
		RECT rECT = (from m in Win32.GetMonitors()
			orderby Overlap(m.rcWork, rect) descending
			select m.rcWork).FirstOrDefault();
		if (rECT.Right > rECT.Left)
		{
			int num = (int)Math.Round(44.0 * Scale);
			int num2 = Math.Clamp(rect.Left, rECT.Left - rect.Width / 3, rECT.Right - rect.Width / 3);
			int num3 = Math.Clamp(rect.Top, rECT.Top, rECT.Bottom - num);
			if (num2 != rect.Left || num3 != rect.Top)
			{
				_win.SetBounds(num2, num3, rect.Width, rect.Height);
				rect = new RECT
				{
					Left = num2,
					Top = num3,
					Right = num2 + rect.Width,
					Bottom = num3 + rect.Height
				};
			}
		}
		_placed = rect;
	}

	private static long Overlap(RECT area, RECT rect)
	{
		int num = Math.Max(0, Math.Min(area.Right, rect.Right) - Math.Max(area.Left, rect.Left));
		int num2 = Math.Max(0, Math.Min(area.Bottom, rect.Bottom) - Math.Max(area.Top, rect.Top));
		return (long)num * (long)num2;
	}

	private static bool OnScreen(RECT rect)
	{
		return Win32.GetMonitors().Any((MONITORINFO m) => rect.Left >= m.rcWork.Left - 40 && rect.Left < m.rcWork.Right - 40 && rect.Top >= m.rcWork.Top - 10 && rect.Top < m.rcWork.Bottom - 80);
	}

	private void Place(RECT island)
	{
		if (_win == null)
		{
			return;
		}
		if (!_resetRequested && _userPlaced)
		{
			RECT? placed = _placed;
			if (placed.HasValue)
			{
				RECT valueOrDefault = placed.GetValueOrDefault();
				if (OnScreen(valueOrDefault))
				{
					_win.SetBounds(valueOrDefault.Left, valueOrDefault.Top, valueOrDefault.Width, valueOrDefault.Height);
					return;
				}
			}
		}
		_resetRequested = false;
		double scale = Scale;
		double num = 440.0 * scale;
		double val = 640.0 * scale;
		RECT rECT = Win32.GetMonitors().FirstOrDefault((MONITORINFO m) => m.rcMonitor.Left <= island.Left && island.Left < m.rcMonitor.Right).rcWork;
		if (rECT.Right <= rECT.Left)
		{
			RECT rECT2 = default(RECT);
			rECT2.Left = 0;
			rECT2.Top = 0;
			rECT2.Right = island.Right + 2000;
			rECT2.Bottom = island.Bottom + 2000;
			rECT = rECT2;
		}
		double value = (double)island.Left + (double)(island.Right - island.Left) / 2.0 - num / 2.0;
		double num2 = (double)island.Bottom + 6.0 * scale;
		value = Math.Clamp(value, rECT.Left, Math.Max(rECT.Left, (double)rECT.Right - num));
		val = Math.Min(val, Math.Max(200.0 * scale, (double)rECT.Bottom - num2));
		_win.SetBounds((int)Math.Round(value), (int)Math.Round(num2), (int)Math.Round(num), (int)Math.Round(val));
	}

	private void RefreshExtensionViews(Dictionary<string, string> index)
	{
		foreach (ExtensionView extensionView in _extensionViews)
		{
			extensionView.Icon?.Dispose();
		}
		List<ExtensionView> list = new List<ExtensionView>();
		foreach (BrowserExtension extension in _extensions)
		{
			if (!index.TryGetValue(extension.Folder, out string value))
			{
				continue;
			}
			try
			{
				string manifestJson = File.ReadAllText(Path.Combine(extension.Folder, "manifest.json"));
				SKImage icon = null;
				string iconDataUri = "";
				string text = ExtensionManifest.Icon(manifestJson);
				if (text != null && File.Exists(Path.Combine(extension.Folder, text)))
				{
					byte[] array = File.ReadAllBytes(Path.Combine(extension.Folder, text));
					icon = SKImage.FromEncodedData(array);
					string text2 = (text.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ? "image/svg+xml" : "image/png");
					iconDataUri = "data:" + text2 + ";base64," + Convert.ToBase64String(array);
				}
				list.Add(new ExtensionView(extension, value, ExtensionManifest.Popup(manifestJson), ExtensionManifest.OptionsPage(manifestJson), icon, iconDataUri));
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
				Log.Write("Extension " + extension.Name + ": " + ex.Message);
			}
		}
		_extensionViews = list;
		if (_overlayOpen && _overlayFor == null)
		{
			ShowMenuAsync();
		}
		Draw();
	}

	private Task<CoreWebView2CompositionController?> EnsureOverlayAsync()
	{
		if (_overlay != null)
		{
			return Task.FromResult(_overlay);
		}
		if (_overlayStarting != null && _overlayStartingGeneration == _generation)
		{
			return _overlayStarting;
		}
		_overlayStartingGeneration = _generation;
		Task<CoreWebView2CompositionController> task = CreateOverlayAsync();
		_overlayStarting = (task.IsCompleted ? null : task);
		return task;
	}

	private async Task<CoreWebView2CompositionController?> CreateOverlayAsync()
	{
		int generation = _generation;
		try
		{
			return await MakeOverlayAsync();
		}
		finally
		{
			if (generation == _overlayStartingGeneration)
			{
				_overlayStarting = null;
			}
		}
	}

	private async Task<CoreWebView2CompositionController?> MakeOverlayAsync()
	{
		if (_environment == null || _win == null || _gpu == null)
		{
			return null;
		}
		try
		{
			int generation = _generation;
			CoreWebView2CompositionController coreWebView2CompositionController = await _environment.CreateCoreWebView2CompositionControllerAsync(_win.Handle);
			if (_win == null || _gpu == null || generation != _generation)
			{
				coreWebView2CompositionController.Close();
				return null;
			}
			_overlayVisual = _gpu.CompositionDevice.CreateVisual();
			_overlayWebVisual = _gpu.CompositionDevice.CreateVisual();
			_overlayVisual.SetBorderMode(BorderMode.Soft).CheckError();
			_overlayVisual.AddVisual(_overlayWebVisual, true, null).CheckError();
			_gpu.RootVisual.AddVisual(_overlayVisual, false, null).CheckError();
			_overlayCom = Marshal.GetObjectForIUnknown(_overlayWebVisual.NativePointer);
			coreWebView2CompositionController.RootVisualTarget = _overlayCom;
			coreWebView2CompositionController.ShouldDetectMonitorScaleChanges = false;
			coreWebView2CompositionController.RasterizationScale = Scale;
			coreWebView2CompositionController.DefaultBackgroundColor = Color.FromArgb(255, _theme.Pill.Red, _theme.Pill.Green, _theme.Pill.Blue);
			CoreWebView2 coreWebView = coreWebView2CompositionController.CoreWebView2;
			coreWebView.Settings.AreDefaultContextMenusEnabled = false;
			coreWebView.Settings.IsStatusBarEnabled = false;
			coreWebView.Settings.IsZoomControlEnabled = false;
			coreWebView.WebMessageReceived += delegate(object? _, CoreWebView2WebMessageReceivedEventArgs e)
			{
				OnMenuMessage(e.TryGetWebMessageAsString());
			};
			coreWebView.NewWindowRequested += OnNewWindowRequested;
			coreWebView.NavigationCompleted += delegate
			{
				if (_overlayFor != null)
				{
					FitPopupAsync();
				}
			};
			coreWebView2CompositionController.CursorChanged += delegate
			{
				RefreshCursor();
			};
			coreWebView2CompositionController.AcceleratorKeyPressed += delegate(object? _, CoreWebView2AcceleratorKeyPressedEventArgs e)
			{
				CoreWebView2KeyEventKind keyEventKind = e.KeyEventKind;
				bool flag = ((keyEventKind == CoreWebView2KeyEventKind.KeyDown || keyEventKind == CoreWebView2KeyEventKind.SystemKeyDown) ? true : false);
				if (flag && e.VirtualKey == 27)
				{
					e.Handled = true;
					CloseOverlay();
				}
			};
			_overlay = coreWebView2CompositionController;
			return coreWebView2CompositionController;
		}
		catch (Exception ex)
		{
			Log.Write("Extensions panel: " + ex.Message);
			return null;
		}
	}

	private void ToggleExtensionsMenu(SKRect anchor)
	{
		if (_overlayOpen && _overlayFor == null)
		{
			CloseOverlay();
			return;
		}
		_overlayAnchor = anchor;
		ShowMenuAsync();
	}

	private void OpenExtension(ExtensionView view, SKRect anchor)
	{
		string popup = view.Popup;
		if (popup != null)
		{
			if (_overlayOpen && _overlayFor == view.LoadedId)
			{
				CloseOverlay();
				return;
			}
			_overlayAnchor = anchor;
			ShowPopupAsync(view, popup);
			return;
		}
		string options = view.Options;
		if (options != null)
		{
			CloseOverlay();
			_core?.Navigate(view.Url(options));
		}
	}

	private async Task ShowMenuAsync()
	{
		CoreWebView2CompositionController coreWebView2CompositionController = await EnsureOverlayAsync();
		if (coreWebView2CompositionController != null)
		{
			_overlayFor = null;
			coreWebView2CompositionController.ZoomFactor = 1.0;
			int num = Math.Max(1, _extensionViews.Count);
			PlaceOverlay(280, 46 + num * 44 + 44);
			coreWebView2CompositionController.CoreWebView2.NavigateToString(MenuHtml());
			ShowOverlay(coreWebView2CompositionController);
		}
	}

	private async Task ShowPopupAsync(ExtensionView view, string popup)
	{
		CoreWebView2CompositionController coreWebView2CompositionController = await EnsureOverlayAsync();
		if (coreWebView2CompositionController != null)
		{
			_overlayFor = view.LoadedId;
			coreWebView2CompositionController.ZoomFactor = 1.0;
			PlaceOverlay(800, 600);
			coreWebView2CompositionController.CoreWebView2.Navigate(view.Url(popup));
			ShowOverlay(coreWebView2CompositionController);
		}
	}

	private void ShowOverlay(CoreWebView2CompositionController overlay)
	{
		overlay.IsVisible = true;
		_overlayOpen = true;
		try
		{
			overlay.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
		}
		catch (Exception ex)
		{
			Log.Write("Extensions panel focus: " + ex.Message);
		}
		Draw();
	}

	private async Task FitPopupAsync()
	{
		string popupFor = _overlayFor;
		int[] array = new int[2] { 350, 900 };
		for (int i = 0; i < array.Length; i++)
		{
			await Task.Delay(array[i]);
			if (_overlay == null || !_overlayOpen || _overlayFor != popupFor)
			{
				break;
			}
			try
			{
				string text = JsonSerializer.Deserialize<string>(await _overlay.CoreWebView2.ExecuteScriptAsync("(()=>{const b=document.body;if(!b)return JSON.stringify([0,0]);let r=0,d=0;for(const e of b.querySelectorAll('*')){const x=e.getBoundingClientRect();if(x.width>0&&x.height>0){r=Math.max(r,x.right);d=Math.max(d,x.bottom);}}const s=getComputedStyle(b);r+=parseFloat(s.marginRight||0)+parseFloat(s.paddingRight||0);d+=parseFloat(s.marginBottom||0)+parseFloat(s.paddingBottom||0);return JSON.stringify([Math.ceil(r),Math.ceil(d)]);})()"));
				int[] array2 = ((text != null) ? JsonSerializer.Deserialize<int[]>(text) : null);
				if (array2 == null || array2.Length != 2)
				{
					continue;
				}
				int num = array2[0];
				int num2 = array2[1];
				if (num >= 60 && num2 >= 40)
				{
					double num3 = Math.Clamp((Layout().Page.Width - 8f * (float)Scale) / (float)Scale / (float)Math.Min(num, 800), 0.6, 1.0);
					if (Math.Abs(_overlay.ZoomFactor - num3) > 0.01)
					{
						_overlay.ZoomFactor = num3;
					}
					PlaceOverlay((int)Math.Ceiling((double)Math.Clamp(num, 160, 800) * num3), (int)Math.Ceiling((double)Math.Clamp(num2, 60, 600) * num3));
				}
			}
			catch (Exception ex) when (((ex is JsonException || ex is InvalidOperationException || ex is COMException) ? 1 : 0) != 0)
			{
				Log.Write("Extension popup size: " + ex.Message);
				break;
			}
		}
	}

	private void PlaceOverlay(int widthDip, int heightDip)
	{
		if (_overlay == null || (object)_overlayVisual == null || _gpu == null || _win == null)
		{
			return;
		}
		float num = (float)Scale;
		SKRect page = Layout().Page;
		float num2 = MathF.Min((float)widthDip * num, page.Width - 8f * num);
		float x = MathF.Min((float)heightDip * num, page.Height - 8f * num);
		float num3 = MathF.Min(_overlayAnchor.Right + 4f * num, page.Right - 4f * num);
		float x2 = MathF.Max(page.Left + 4f * num, num3 - num2);
		_overlayRect = SKRect.Create(MathF.Round(x2), MathF.Round(page.Top + 4f * num), MathF.Round(num2), MathF.Round(x));
		try
		{
			_overlay.Bounds = new Rectangle(0, 0, (int)_overlayRect.Width, (int)_overlayRect.Height);
			_overlayVisual.SetOffsetX(_overlayRect.Left).CheckError();
			_overlayVisual.SetOffsetY(_overlayRect.Top).CheckError();
			IDCompositionRectangleClip iDCompositionRectangleClip = _gpu.CompositionDevice.CreateRectangleClip();
			float num4 = 12f * num;
			iDCompositionRectangleClip.SetLeft(0f).CheckError();
			iDCompositionRectangleClip.SetTop(0f).CheckError();
			iDCompositionRectangleClip.SetRight(_overlayRect.Width).CheckError();
			iDCompositionRectangleClip.SetBottom(_overlayRect.Height).CheckError();
			iDCompositionRectangleClip.SetTopLeftRadiusX(num4).CheckError();
			iDCompositionRectangleClip.SetTopLeftRadiusY(num4).CheckError();
			iDCompositionRectangleClip.SetTopRightRadiusX(num4).CheckError();
			iDCompositionRectangleClip.SetTopRightRadiusY(num4).CheckError();
			iDCompositionRectangleClip.SetBottomLeftRadiusX(num4).CheckError();
			iDCompositionRectangleClip.SetBottomLeftRadiusY(num4).CheckError();
			iDCompositionRectangleClip.SetBottomRightRadiusX(num4).CheckError();
			iDCompositionRectangleClip.SetBottomRightRadiusY(num4).CheckError();
			_overlayVisual.SetClip(iDCompositionRectangleClip).CheckError();
			iDCompositionRectangleClip.Dispose();
			_gpu.CommitComposition();
		}
		catch (Exception ex)
		{
			Log.Write("Extensions panel place: " + ex.Message);
		}
	}

	private void CloseOverlay()
	{
		if (!_overlayOpen)
		{
			return;
		}
		_overlayOpen = false;
		_overlayCapture = false;
		_overlayFor = null;
		try
		{
			if (_overlay != null)
			{
				_overlay.IsVisible = false;
				_overlay.CoreWebView2.Navigate("about:blank");
			}
		}
		catch (Exception ex)
		{
			Log.Write("Extensions panel close: " + ex.Message);
		}
		Draw();
	}

	private void DisposeOverlay()
	{
		_overlayOpen = false;
		try
		{
			_overlay?.Close();
		}
		catch (Exception ex)
		{
			Log.Write("Extensions panel: " + ex.Message);
		}
		_overlay = null;
		if (_overlayCom != null)
		{
			try
			{
				Marshal.ReleaseComObject(_overlayCom);
			}
			catch (Exception ex2)
			{
				Log.Write("Extensions panel: " + ex2.Message);
			}
			_overlayCom = null;
		}
		_overlayWebVisual?.Dispose();
		_overlayWebVisual = null;
		_overlayVisual?.Dispose();
		_overlayVisual = null;
		_environment = null;
	}

	private bool OverPanel(POINT p)
	{
		if (_overlayOpen)
		{
			return _overlayRect.Contains(p.X, p.Y);
		}
		return false;
	}

	private void SendToOverlay(CoreWebView2MouseEventKind kind, uint keys, uint data, POINT p)
	{
		if (_overlay == null)
		{
			return;
		}
		try
		{
			System.Drawing.Point point = ((kind == CoreWebView2MouseEventKind.Leave) ? System.Drawing.Point.Empty : new System.Drawing.Point((int)Math.Round((float)p.X - _overlayRect.Left), (int)Math.Round((float)p.Y - _overlayRect.Top)));
			_overlay.SendMouseInput(kind, (CoreWebView2MouseEventVirtualKeys)keys, data, point);
		}
		catch (Exception ex)
		{
			Log.Write("Extensions panel input: " + ex.Message);
		}
	}

	private bool PanelTakesPress(POINT p, Part part)
	{
		if (!_overlayOpen)
		{
			return false;
		}
		if (OverPanel(p))
		{
			try
			{
				_overlay?.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
			}
			catch (Exception ex)
			{
				Log.Write("Extensions panel focus: " + ex.Message);
			}
			_overlayCapture = true;
			Win32.SetCapture(_win.Handle);
			SendToOverlay(CoreWebView2MouseEventKind.LeftButtonDown, 1u, 0u, p);
			return true;
		}
		if ((uint)(part - 9) > 1u)
		{
			CloseOverlay();
		}
		return false;
	}

	private void OnMenuMessage(string? message)
	{
		if (message == null)
		{
			return;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(message);
			string? @string = jsonDocument.RootElement.GetProperty("act").GetString();
			JsonElement value;
			string id = (jsonDocument.RootElement.TryGetProperty("id", out value) ? value.GetString() : null);
			ExtensionView view = _extensionViews.FirstOrDefault((ExtensionView v) => v.LoadedId == id);
			switch (@string)
			{
			case "open":
				if ((object)view != null)
				{
					OpenExtension(view, _overlayAnchor);
				}
				break;
			case "options":
			{
				string text = view?.Options;
				if (text != null)
				{
					CloseOverlay();
					_core?.Navigate(view.Url(text));
				}
				break;
			}
			case "toggle":
				if ((object)view != null)
				{
					Edit((BrowserExtension e) => (!(e.Folder == view.Extension.Folder)) ? e : e with
					{
						Enabled = !e.Enabled
					});
				}
				break;
			case "pin":
			{
				if ((object)view == null)
				{
					break;
				}
				int num = _extensions.Count((BrowserExtension e) => e.Pinned && e.Enabled);
				if (view.Extension.Pinned || num < 3)
				{
					Edit((BrowserExtension e) => (!(e.Folder == view.Extension.Folder)) ? e : e with
					{
						Pinned = !e.Pinned
					});
				}
				break;
			}
			case "manage":
				CloseOverlay();
				this.ManageExtensionsRequested?.Invoke();
				break;
			}
		}
		catch (Exception ex) when (((ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			Log.Write("Extensions menu: " + ex.Message);
		}
	}

	private void Edit(Func<BrowserExtension, BrowserExtension> change)
	{
		BrowserExtension[] obj = (BrowserExtension[])(_extensions = _extensions.Select(change).ToArray());
		this.ExtensionsEdited?.Invoke(obj);
		CoreWebView2 core = _core;
		if (core != null)
		{
			SyncExtensionsAsync(core);
		}
	}

	private string MenuHtml()
	{
		string value = "#EFEDE8";
		string value2 = $"#{_theme.Pill.Red:X2}{_theme.Pill.Green:X2}{_theme.Pill.Blue:X2}";
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("<!doctype html><meta charset=utf-8><style>");
		stringBuilder.Append(FontFace("Geist", "Geist-Regular.ttf", 400)).Append(FontFace("Geist", "Geist-Medium.ttf", 500)).Append(FontFace("Geist", "Geist-SemiBold.ttf", 600));
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(1481, 8, stringBuilder2);
		handler.AppendLiteral("*{box-sizing:border-box}html,body{margin:0;background:");
		handler.AppendFormatted(value2);
		handler.AppendLiteral(";color:");
		handler.AppendFormatted(value);
		handler.AppendLiteral(";font:13px/1.3 Geist,\"Segoe UI\",sans-serif;user-select:none;overflow:hidden}\n.head{display:flex;align-items:center;justify-content:space-between;padding:12px 14px 8px;font-size:10.5px;letter-spacing:.14em;text-transform:uppercase;color:#7d7b76;font-family:ui-monospace,Consolas,monospace}\n.row{display:flex;align-items:center;gap:10px;height:44px;padding:0 10px 0 14px;cursor:pointer}\n.row:hover{background:rgba(239,237,232,.06)}.row.off{opacity:.45}\n.row img,.row .blank{width:20px;height:20px;border-radius:5px;flex:none}.row .blank{background:rgba(239,237,232,.15)}\n.name{flex:1;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;font-weight:500}\n.icon{width:28px;height:28px;border-radius:14px;border:0;background:transparent;color:rgba(239,237,232,.55);display:grid;place-items:center;cursor:pointer;padding:0}\n.icon:hover{background:rgba(239,237,232,.1);color:");
		handler.AppendFormatted(value);
		handler.AppendLiteral("}.icon.on{color:");
		handler.AppendFormatted(value);
		handler.AppendLiteral("}\n.switch{width:30px;height:18px;border-radius:9px;border:1px solid rgba(239,237,232,.3);position:relative;flex:none;cursor:pointer}\n.switch i{position:absolute;top:2px;left:2px;width:12px;height:12px;border-radius:6px;background:#7d7b76}\n.switch.on{background:");
		handler.AppendFormatted(value);
		handler.AppendLiteral(";border-color:");
		handler.AppendFormatted(value);
		handler.AppendLiteral("}.switch.on i{left:14px;background:");
		handler.AppendFormatted(value2);
		handler.AppendLiteral("}\n.foot{border-top:1px solid rgba(239,237,232,.1);height:44px;display:flex;align-items:center;padding:0 14px;color:rgba(239,237,232,.75);cursor:pointer}\n.foot:hover{color:");
		handler.AppendFormatted(value);
		handler.AppendLiteral("}\n.empty{padding:10px 14px;color:#b9b6ae}\n</style>");
		stringBuilder3.Append(ref handler);
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(35, 1, stringBuilder2);
		handler.AppendLiteral("<div class=head><span>");
		handler.AppendFormatted(Escape(Loc.T("Extensions")));
		handler.AppendLiteral("</span></div>");
		stringBuilder4.Append(ref handler);
		if (_extensionViews.Count == 0)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(23, 1, stringBuilder2);
			handler.AppendLiteral("<div class=empty>");
			handler.AppendFormatted(Escape(Loc.T("Loading…")));
			handler.AppendLiteral("</div>");
			stringBuilder5.Append(ref handler);
		}
		foreach (ExtensionView extensionView in _extensionViews)
		{
			string value3 = Escape(extensionView.LoadedId);
			string value4 = ((extensionView.IconDataUri.Length > 0) ? ("<img src=\"" + extensionView.IconDataUri + "\">") : "<span class=blank></span>");
			string text = ((extensionView.Popup != null) ? Loc.T("Open") : ((extensionView.Options != null) ? Loc.T("Options") : ""));
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder6 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(76, 5, stringBuilder2);
			handler.AppendLiteral("<div class=\"row");
			handler.AppendFormatted(extensionView.Extension.Enabled ? "" : " off");
			handler.AppendLiteral("\" title=\"");
			handler.AppendFormatted(Escape(text));
			handler.AppendLiteral("\" onclick=\"send('open','");
			handler.AppendFormatted(value3);
			handler.AppendLiteral("')\">");
			handler.AppendFormatted(value4);
			handler.AppendLiteral("<span class=name>");
			handler.AppendFormatted(Escape(extensionView.Extension.Name));
			handler.AppendLiteral("</span>");
			stringBuilder6.Append(ref handler);
			if (extensionView.Options != null)
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder7 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(90, 3, stringBuilder2);
				handler.AppendLiteral("<button class=icon title=\"");
				handler.AppendFormatted(Escape(Loc.T("Options")));
				handler.AppendLiteral("\" onclick=\"event.stopPropagation();send('options','");
				handler.AppendFormatted(value3);
				handler.AppendLiteral("')\">");
				handler.AppendFormatted("<svg width=15 height=15 viewBox='0 0 24 24' fill=none stroke=currentColor stroke-width=1.75 stroke-linecap=round stroke-linejoin=round><path d='M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z'/><circle cx=12 cy=12 r=3/></svg>");
				handler.AppendLiteral("</button>");
				stringBuilder7.Append(ref handler);
			}
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder8 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(88, 4, stringBuilder2);
			handler.AppendLiteral("<button class=\"icon");
			handler.AppendFormatted(extensionView.Extension.Pinned ? " on" : "");
			handler.AppendLiteral("\" title=\"");
			handler.AppendFormatted(Escape(extensionView.Extension.Pinned ? Loc.T("Unpin from the bar") : Loc.T("Pin to the bar")));
			handler.AppendLiteral("\" onclick=\"event.stopPropagation();send('pin','");
			handler.AppendFormatted(value3);
			handler.AppendLiteral("')\">");
			handler.AppendFormatted(PinSvg(extensionView.Extension.Pinned));
			handler.AppendLiteral("</button>");
			stringBuilder8.Append(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder9 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(102, 3, stringBuilder2);
			handler.AppendLiteral("<span class=\"switch");
			handler.AppendFormatted(extensionView.Extension.Enabled ? " on" : "");
			handler.AppendLiteral("\" title=\"");
			handler.AppendFormatted(Escape(extensionView.Extension.Enabled ? Loc.T("Turn off") : Loc.T("Turn on")));
			handler.AppendLiteral("\" onclick=\"event.stopPropagation();send('toggle','");
			handler.AppendFormatted(value3);
			handler.AppendLiteral("')\"><i></i></span></div>");
			stringBuilder9.Append(ref handler);
		}
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder10 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(47, 1, stringBuilder2);
		handler.AppendLiteral("<div class=foot onclick=\"send('manage')\">");
		handler.AppendFormatted(Escape(Loc.T("Manage extensions…")));
		handler.AppendLiteral("</div>");
		stringBuilder10.Append(ref handler);
		stringBuilder.Append("<script>function send(act,id){chrome.webview.postMessage(JSON.stringify({act:act,id:id||''}))}</script>");
		return stringBuilder.ToString();
	}

	private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string Family, string File, int Weight), string> FontFaceCache = new System.Collections.Concurrent.ConcurrentDictionary<(string, string, int), string>();

	private static string FontFace(string family, string file, int weight)
	{
		return FontFaceCache.GetOrAdd((family, file, weight), static key =>
		{
			string path = Path.Combine(BrandFonts.Folder, key.File);
			if (!File.Exists(path))
			{
				return "";
			}
			return $"@font-face{{font-family:{key.Family};font-weight:{key.Weight};src:url(data:font/ttf;base64,{Convert.ToBase64String(File.ReadAllBytes(path))})}}";
		});
	}

	private static string Escape(string text)
	{
		return WebUtility.HtmlEncode(text);
	}

	private static string PinSvg(bool pinned)
	{
		return "<svg width=15 height=15 viewBox='0 0 24 24' fill='" + (pinned ? "currentColor" : "none") + "' stroke=currentColor stroke-width=1.75 stroke-linecap=round stroke-linejoin=round><path d='M12 17v5'/><path d='M9 10.76a2 2 0 0 1-1.11 1.79l-1.78.9A2 2 0 0 0 5 15.24V16a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1v-.76a2 2 0 0 0-1.11-1.79l-1.78-.9A2 2 0 0 1 15 10.76V7a1 1 0 0 1 1-1 2 2 0 0 0 0-4H8a2 2 0 0 0 0 4 1 1 0 0 1 1 1z'/></svg>";
	}

	private void StartPlaybackWatch()
	{
		_playbackTimer?.Dispose();
		_lastTotalFrames = -1L;
		_playbackTimer = new Timer(delegate(object? _)
		{
			UiThread.Post(delegate
			{
				_ = SamplePlaybackAsync();
			});
		}, null, 15000, 15000);
	}

	private void StopPlaybackWatch()
	{
		_playbackTimer?.Dispose();
		_playbackTimer = null;
	}

	private async Task SamplePlaybackAsync()
	{
		CoreWebView2 core = _core;
		if (core == null || !_open)
		{
			_lastTotalFrames = -1L;
			return;
		}
		try
		{
			string text = await core.ExecuteScriptAsync("(function(){var v=[...document.querySelectorAll('video')].sort((a,b)=>b.clientWidth*b.clientHeight-a.clientWidth*a.clientHeight)[0];if(!v||v.paused||!v.getVideoPlaybackQuality)return null;var q=v.getVideoPlaybackQuality();return {total:q.totalVideoFrames,dropped:q.droppedVideoFrames,w:v.videoWidth,h:v.videoHeight};})()");
			if (string.IsNullOrEmpty(text) || text == "null")
			{
				_lastTotalFrames = -1L;
				return;
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(text);
			JsonElement rootElement = jsonDocument.RootElement;
			long @int = rootElement.GetProperty("total").GetInt64();
			long int2 = rootElement.GetProperty("dropped").GetInt64();
			if (_lastTotalFrames >= 0 && @int >= _lastTotalFrames)
			{
				long num = @int - _lastTotalFrames;
				long num2 = int2 - _lastDroppedFrames;
				if (num >= 60 && (double)num2 >= (double)num * 0.05)
				{
					CultureInfo invariantCulture = CultureInfo.InvariantCulture;
					Log.Write(string.Format(invariantCulture, "Web player video: dropped {0} of {1} frames in {2} s ({3}x{4}, {5}, drawer {6}x{7})", num2, num, 15, rootElement.GetProperty("w").GetInt32(), rootElement.GetProperty("h").GetInt32(), _pageHost, _win?.Width ?? 0, _win?.Height ?? 0));
				}
			}
			_lastTotalFrames = @int;
			_lastDroppedFrames = int2;
		}
		catch (Exception ex)
		{
			_lastTotalFrames = -1L;
			Log.Write("Web player video probe: " + ex.Message);
		}
	}

	private async void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
	{
		string uri = e.Uri;
		CoreWebView2Deferral deferral = null;
		try
		{
			deferral = e.GetDeferral();
			e.Handled = true;
			int generation = _generation;
			PopupPage popupPage = await CreatePopupAsync();
			if (generation != _generation)
			{
				if (popupPage != null)
				{
					Release(popupPage);
				}
			}
			else if ((object)popupPage != null)
			{
				e.NewWindow = popupPage.Core;
			}
			else
			{
				_core?.Navigate(uri);
			}
		}
		catch (Exception ex)
		{
			Log.Write("New window: " + ex.Message);
		}
		try
		{
			deferral?.Complete();
			if (sender is CoreWebView2 coreWebView && coreWebView == _overlay?.CoreWebView2)
			{
				CloseOverlay();
			}
		}
		catch (Exception ex2)
		{
			Log.Write("New window: " + ex2.Message);
		}
	}

	private async Task<PopupPage?> CreatePopupAsync()
	{
		if (_environment == null || _win == null || _gpu == null || (object)_pageVisual == null || (object)_webVisual == null)
		{
			return null;
		}
		int generation = _generation;
		CoreWebView2CompositionController coreWebView2CompositionController = await _environment.CreateCoreWebView2CompositionControllerAsync(_win.Handle);
		if (_win == null || _gpu == null || (object)_pageVisual == null || (object)_webVisual == null || generation != _generation)
		{
			coreWebView2CompositionController.Close();
			return null;
		}
		IDCompositionVisual2 iDCompositionVisual = null;
		object obj = null;
		try
		{
			iDCompositionVisual = _gpu.CompositionDevice.CreateVisual();
			iDCompositionVisual.SetBorderMode(BorderMode.Soft).CheckError();
			_pageVisual.AddVisual(iDCompositionVisual, true, _webVisual).CheckError();
			obj = (coreWebView2CompositionController.RootVisualTarget = Marshal.GetObjectForIUnknown(iDCompositionVisual.NativePointer));
			PopupPage popupPage = new PopupPage(coreWebView2CompositionController, iDCompositionVisual, obj);
			Prepare(popupPage);
			PopupPage? displaced = _popup;
			_popup = popupPage;
			if ((object)displaced != null)
			{
				Release(displaced);
			}
			coreWebView2CompositionController.IsVisible = _open;
			LayoutPage();
			if (_open)
			{
				FocusPage();
			}
			Draw();
			return popupPage;
		}
		catch (Exception ex)
		{
			Log.Write("Pop-up page: " + ex.Message);
			if ((object)iDCompositionVisual != null && obj != null)
			{
				Release(new PopupPage(coreWebView2CompositionController, iDCompositionVisual, obj));
			}
			else
			{
				try
				{
					coreWebView2CompositionController.Close();
				}
				catch (Exception ex2)
				{
					Log.Write("Pop-up close: " + ex2.Message);
				}
				if ((object)iDCompositionVisual != null)
				{
					try
					{
						_pageVisual?.RemoveVisual(iDCompositionVisual);
					}
					catch (Exception ex3)
					{
						Log.Write("Pop-up visual: " + ex3.Message);
					}
					iDCompositionVisual.Dispose();
				}
			}
			return null;
		}
	}

	private void Prepare(PopupPage popup)
	{
		CoreWebView2CompositionController controller = popup.Controller;
		controller.ShouldDetectMonitorScaleChanges = false;
		controller.RasterizationScale = Scale;
		SKColor pill = _theme.Pill;
		controller.DefaultBackgroundColor = Color.FromArgb(255, pill.Red, pill.Green, pill.Blue);
		controller.CursorChanged += delegate
		{
			RefreshCursor();
		};
		controller.AcceleratorKeyPressed += OnPageKey;
		CoreWebView2 core = popup.Core;
		core.Settings.AreDefaultContextMenusEnabled = false;
		core.Settings.IsStatusBarEnabled = false;
		core.Settings.AreDevToolsEnabled = false;
		core.Settings.IsZoomControlEnabled = false;
		core.Settings.IsGeneralAutofillEnabled = true;
		core.Settings.IsPasswordAutosaveEnabled = true;
		core.NewWindowRequested += OnNewWindowRequested;
		core.WindowCloseRequested += delegate
		{
			UiThread.Post(delegate
			{
				if ((object)_popup == popup)
				{
					ClosePopup();
				}
			});
		};
		core.SourceChanged += delegate
		{
			if (!_editing && (object)_popup == popup)
			{
				_addressText = core.Source;
				Draw();
			}
		};
		core.DocumentTitleChanged += delegate
		{
			Draw();
		};
	}

	private void ClosePopup()
	{
		PopupPage popup = _popup;
		if ((object)popup != null)
		{
			_popup = null;
			Release(popup);
			if (!_editing && _core != null)
			{
				_addressText = (_videoOnly ? Loc.T("Video only") : _core.Source);
			}
			if (_open)
			{
				FocusPage();
			}
			Draw();
		}
	}

	private void Release(PopupPage popup)
	{
		if (popup.Released)
		{
			return;
		}
		popup.Released = true;
		try
		{
			popup.Controller.RootVisualTarget = null;
		}
		catch (Exception ex)
		{
			Log.Write("Pop-up detach: " + ex.Message);
		}
		try
		{
			popup.Controller.Close();
		}
		catch (Exception ex2)
		{
			Log.Write("Pop-up close: " + ex2.Message);
		}
		try
		{
			Marshal.ReleaseComObject(popup.VisualCom);
		}
		catch (Exception ex3)
		{
			Log.Write("Pop-up release: " + ex3.Message);
		}
		try
		{
			_pageVisual?.RemoveVisual(popup.Visual);
			_gpu?.CommitComposition();
		}
		catch (Exception ex4)
		{
			Log.Write("Pop-up visual: " + ex4.Message);
		}
		popup.Visual.Dispose();
	}

	private void GoBack()
	{
		CoreWebView2 shownCore = ShownCore;
		if (shownCore != null && shownCore.CanGoBack)
		{
			shownCore.GoBack();
		}
		else if ((object)_popup != null)
		{
			ClosePopup();
		}
	}

	private void OnPageKey(object? sender, CoreWebView2AcceleratorKeyPressedEventArgs e)
	{
		CoreWebView2KeyEventKind keyEventKind = e.KeyEventKind;
		bool flag = ((keyEventKind == CoreWebView2KeyEventKind.KeyDown || keyEventKind == CoreWebView2KeyEventKind.SystemKeyDown) ? true : false);
		if (flag && e.VirtualKey == 27)
		{
			e.Handled = true;
			if (_fullScreenPage)
			{
				ExitPageFullScreen();
			}
			else
			{
				Hide();
			}
		}
	}
}
