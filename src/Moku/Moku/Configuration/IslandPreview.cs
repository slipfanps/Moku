using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Moku.Core.Accessibility;
using Moku.Core.Media;
using Moku.Core.Motion;
using Moku.Core.Widgets;
using Moku.Localization;
using Moku.Platform;
using Moku.Scene;
using Moku.Services;
using SkiaSharp;

namespace Moku.Configuration;

internal sealed class IslandPreview : Border
{
	public enum Mode
	{
		Resting,
		Open
	}

	private sealed record Song(string Title, string Artist, double Length);

	private enum Pacing
	{
		None,
		Slow,
		EveryFrame
	}

	// The window's standard segmented control: a 26 px track (radius 6), two equal segments, the
	// chosen one a raised thumb with medium text.
	private sealed class ToggleButtonPair : Border
	{
		private static readonly System.Windows.Media.Effects.DropShadowEffect Raised = MakeRaised();

		private readonly Border _left;

		private readonly Border _right;

		private readonly RadioButton _leftButton;

		private readonly RadioButton _rightButton;

		private readonly Action<bool> _changed;

		private bool _on;

		public ToggleButtonPair(string off, string on, Action<bool> changed)
		{
			_changed = changed;
			base.CornerRadius = new CornerRadius(SettingsWindow.Look.ControlRadius);
			base.Background = SettingsWindow.Look.SegmentTrack;
			base.Padding = new Thickness(2.0);
			base.Height = SettingsWindow.Look.ControlHeight;
			_left = Chip(off);
			_right = Chip(on);
			_leftButton = Wrap(_left, off, chooses: false);
			_rightButton = Wrap(_right, on, chooses: true);
			System.Windows.Controls.Primitives.UniformGrid strip = new System.Windows.Controls.Primitives.UniformGrid
			{
				Rows = 1
			};
			strip.Children.Add(_leftButton);
			strip.Children.Add(_rightButton);
			Child = strip;
			Set(on: true);
		}

		public void Set(bool on)
		{
			_on = on;
			Paint(_left, !on, hovered: false);
			Paint(_right, on, hovered: false);
			_leftButton.IsChecked = !on;
			_rightButton.IsChecked = on;
		}

		private void Pick(bool on)
		{
			if (on != _on)
			{
				Set(on);
				_changed(on);
			}
		}

		private static void Paint(Border chip, bool chosen, bool hovered)
		{
			chip.Background = (chosen ? SettingsWindow.Look.SegmentThumb : (hovered ? SettingsWindow.Look.RowHover : Brushes.Transparent));
			// The chosen thumb's hairline: it alone is 1.8:1 on the track, with the line 3.6:1 (WCAG 1.4.11).
			chip.BorderBrush = (chosen ? SettingsWindow.Look.SegmentThumbEdge : Brushes.Transparent);
			chip.Effect = (chosen ? Raised : null);
			((TextBlock)chip.Child).FontWeight = (chosen ? FontWeights.Medium : FontWeights.Normal);
		}

		private Border Chip(string label)
		{
			Border border = new Border();
			border.CornerRadius = new CornerRadius(SettingsWindow.Look.ControlRadius - 2.0);
			border.BorderThickness = new Thickness(1.0);
			border.Padding = new Thickness(9.0, 0.0, 9.0, 0.0);
			TextBlock text = new TextBlock
			{
				Text = label,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				TextAlignment = TextAlignment.Center
			};
			SettingsWindow.Look.Text(text, SettingsWindow.Look.ControlTextSize, FontWeights.Normal, SettingsWindow.Look.TextPrimary, 18.0);
			border.Child = text;
			border.MouseEnter += delegate
			{
				Paint(border, (border == _right) == _on, hovered: true);
			};
			border.MouseLeave += delegate
			{
				Paint(border, (border == _right) == _on, hovered: false);
			};
			return border;
		}

		// Each segment is a real radio button round the drawn chip: in the tab order with the focus ring,
		// Space or Enter picks it, the arrow keys move between the two, and a screen reader hears its name
		// and whether it is chosen (WCAG 2.1.1, 4.1.2).
		private RadioButton Wrap(Border chip, string label, bool chooses)
		{
			RadioButton radio = new RadioButton
			{
				Content = chip,
				Template = SettingsWindow.BareButtonTemplate(),
				Background = Brushes.Transparent,
				HorizontalContentAlignment = HorizontalAlignment.Stretch,
				VerticalContentAlignment = VerticalAlignment.Stretch,
				Cursor = Cursors.Hand,
				Focusable = true,
				FocusVisualStyle = SettingsWindow.FocusRingStyle(SettingsWindow.Look.ControlRadius - 2.0)
			};
			KeyboardNavigation.SetAcceptsReturn(radio, true);
			System.Windows.Automation.AutomationProperties.SetName(radio, label);
			radio.Click += delegate
			{
				Pick(chooses);
			};
			radio.KeyDown += delegate(object _, KeyEventArgs e)
			{
				if (e.Key == Key.Left || e.Key == Key.Right)
				{
					bool right = (e.Key == Key.Right) != (radio.FlowDirection == FlowDirection.RightToLeft);
					(right ? _rightButton : _leftButton).Focus();
					Pick(right);
					e.Handled = true;
				}
			};
			return radio;
		}

		private static System.Windows.Media.Effects.DropShadowEffect MakeRaised()
		{
			System.Windows.Media.Effects.DropShadowEffect shadow = new System.Windows.Media.Effects.DropShadowEffect
			{
				BlurRadius = 3.0,
				ShadowDepth = 1.0,
				Direction = 270.0,
				Opacity = 0.3,
				Color = Colors.Black
			};
			shadow.Freeze();
			return shadow;
		}
	}

	private const double PreviewHeight = 210.0;

	private const float FooterBand = 38f;

	private const float StageWidth = 760f;

	private const double PlayingFrameSeconds = 1.0 / 30.0;

	private readonly Image _image = new Image
	{
		Stretch = Stretch.None,
		SnapsToDevicePixels = true
	};

	private readonly Action<string> _setBackground;

	private readonly IslandMetrics _metrics = IslandMetrics.Default;

	private readonly IslandModel _model;

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private readonly ToggleButtonPair _modes;

	private IslandRenderer? _renderer;

	private WriteableBitmap? _bitmap;

	private Settings _settings;

	private Mode _mode = Mode.Open;

	private double _last;

	private double _lastFrame = double.NegativeInfinity;

	private bool _dirty = true;

	private bool _hooked;

	private double _hoverSince = double.NaN;

	private bool _hovered;

	private double _replayAt = double.NegativeInfinity;

	private int _song;

	private bool _playing = true;

	private double _position = 63.0;

	private float _volume = 0.7f;

	private bool _muted;

	private double _volumeShownUntil = double.NegativeInfinity;

	// With the Album colours background the cover's colours cover the island while a song plays, so a
	// surface or accent change would not show. After one, the card shows the island's own colours (as with
	// the Plain background) for a moment, with a chip that says so, then the cover's colours fade back.
	private const double ColourGlimpseSeconds = 2.6;

	private double _colourGlimpseUntil = double.NegativeInfinity;

	private bool _colourGlimpse;

	private readonly Border _glimpseChip;

	private SKImage?[] _covers = Array.Empty<SKImage>();

	private float _scale = 1f;

	private float _offsetX;

	private SKPoint? _pointerPx;

	private static readonly Song[] Songs = new Song[3]
	{
		new Song("Neon Harbor", "Kavi Rao", 214.0),
		new Song("Everything We Left Behind on the Night Train to Kyoto", "Mira Sol", 263.0),
		new Song("Static Bloom", "Juno Vale", 187.0)
	};

	private bool _paused;

	private Pacing _pacing;

	private DispatcherTimer? _slow;

	private double _frameCost;

	private static readonly PomodoroTimer PreviewTimer = new PomodoroTimer();

	private double Now => _clock.Elapsed.TotalSeconds;

	// Frame statistics for the preview bench (--demo-preview-bench): cost per drawn frame and how
	// long a settings change takes to reach the screen.
	internal static WeakReference<IslandPreview>? Latest;

	private IslandRenderer? _themed;

	private string? _themeKey;

	private int _statFrames;

	private double _statSumMs;

	private double _statMaxMs;

	private double _appliedAt = double.NaN;

	private double _firstFrameAfterApplyMs = double.NaN;

	internal (int Frames, double AvgMs, double MaxMs, double FirstFrameMs) TakeStats()
	{
		(int, double, double, double) result = (_statFrames, (_statFrames == 0) ? 0.0 : (_statSumMs / (double)_statFrames), _statMaxMs, _firstFrameAfterApplyMs);
		_statFrames = 0;
		_statSumMs = 0.0;
		_statMaxMs = 0.0;
		return result;
	}

	internal BitmapSource? Snapshot()
	{
		if (_bitmap == null)
		{
			return null;
		}
		WriteableBitmap writeableBitmap = _bitmap.Clone();
		writeableBitmap.Freeze();
		return writeableBitmap;
	}

	public IslandPreview(Settings settings, Action<string> setBackground)
	{
		Latest = new WeakReference<IslandPreview>(this);
		_settings = settings;
		_setBackground = setBackground;
		_model = new IslandModel(_metrics);
		_model.SetMedia(hasMedia: true);
		base.Height = 210.0;
		// The window's card style: radius 10 with a 1 px hairline edge, clipped to match.
		base.CornerRadius = new CornerRadius(SettingsWindow.Look.CardRadius);
		base.BorderThickness = new Thickness(1.0);
		base.BorderBrush = SettingsWindow.Look.CardBorder;
		base.ClipToBounds = true;
		base.Cursor = Cursors.Arrow;
		_modes = new ToggleButtonPair(Loc.T("Resting"), Loc.T("Open"), delegate(bool open)
		{
			_mode = (open ? Mode.Open : Mode.Resting);
			Invalidate();
		});
		// The caption ("Live preview. Point at the island…") lives behind an (i) at the bottom left.
		FrameworkElement info = SettingsWindow.InfoButton(Loc.T("Live preview. Point at the island, play, skip, scrub."));
		// The (i) is a 24 px target round a 16 px glyph: 4 px less margin keeps the glyph where it was.
		info.Margin = new Thickness(8.0, 0.0, 0.0, 9.0);
		info.VerticalAlignment = VerticalAlignment.Bottom;
		info.HorizontalAlignment = HorizontalAlignment.Left;
		_modes.Margin = new Thickness(8.0, 0.0, 8.0, 8.0);
		_modes.HorizontalAlignment = HorizontalAlignment.Right;
		_modes.VerticalAlignment = VerticalAlignment.Bottom;
		Grid grid = new Grid
		{
			VerticalAlignment = VerticalAlignment.Bottom
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.Children.Add(info);
		Grid.SetColumn(_modes, 1);
		grid.Children.Add(_modes);
		_glimpseChip = new Border
		{
			Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(184, 18, 18, 18)),
			CornerRadius = new CornerRadius(9.0),
			Padding = new Thickness(9.0, 3.0, 9.0, 4.0),
			Margin = new Thickness(10.0),
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top,
			IsHitTestVisible = false,
			Opacity = 0.0,
			Child = new TextBlock
			{
				Text = Loc.T("Island colours (Plain background)"),
				FontFamily = SettingsWindow.Look.Font,
				FontSize = 11.0,
				Foreground = SettingsWindow.Look.TextPrimary
			}
		};
		Child = new Grid
		{
			Children =
			{
				(UIElement)_image,
				(UIElement)grid,
				(UIElement)_glimpseChip
			}
		};
		base.Loaded += delegate
		{
			Hook(on: true);
			if (!base.IsVisible && !_primed)
			{
				base.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Prime));
			}
		};
		base.Unloaded += delegate
		{
			Hook(on: false);
			Release();
		};
		base.IsVisibleChanged += delegate
		{
			Invalidate();
			Hook(base.IsVisible && base.IsLoaded);
		};
		base.SizeChanged += delegate(object _, SizeChangedEventArgs e)
		{
			_bitmap = null;
			Invalidate();
			base.Clip = new RectangleGeometry(new Rect(e.NewSize), SettingsWindow.Look.CardRadius, SettingsWindow.Look.CardRadius);
		};
		_image.MouseMove += delegate(object _, MouseEventArgs e)
		{
			OnPointer(e.GetPosition(_image));
		};
		_image.MouseLeave += delegate
		{
			_pointerPx = null;
			Invalidate();
		};
		_image.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			OnPress(e.GetPosition(_image));
			_image.CaptureMouse();
			e.Handled = true;
		};
		_image.MouseLeftButtonUp += delegate(object _, MouseButtonEventArgs e)
		{
			_image.ReleaseMouseCapture();
			OnRelease(e.GetPosition(_image));
			e.Handled = true;
		};
		_image.MouseWheel += OnWheel;
		_image.LostMouseCapture += delegate
		{
			IslandRenderer renderer = _renderer;
			if (renderer != null)
			{
				renderer.PressedHit = Hit.None;
			}
			Invalidate();
		};
		_image.Focusable = false;
		Apply(settings, null);
	}

	public void Apply(Settings settings, Settings? before)
	{
		_settings = settings;
		_appliedAt = Now;
		_firstFrameAfterApplyMs = double.NaN;
		if ((object)before != null)
		{
			if (settings.Visualizer != before.Visualizer)
			{
				SetMode(Mode.Resting);
			}
			else if (settings.ProgressBar != before.ProgressBar || settings.MusicBackground != before.MusicBackground || settings.OpenSize != before.OpenSize)
			{
				SetMode(Mode.Open);
			}
			if (settings.AnimationSpeed != before.AnimationSpeed || settings.HoverDelayMs != before.HoverDelayMs || settings.Shape != before.Shape)
			{
				_replayAt = Now + 0.6;
			}
			if (!MusicCardStyle.AlbumBackground(settings.MusicBackground))
			{
				SetColourGlimpse(on: false);
			}
			else if (settings.Surface != before.Surface || settings.Accent != before.Accent)
			{
				_colourGlimpseUntil = Now + ColourGlimpseSeconds;
				SetColourGlimpse(on: true);
			}
		}
		if (_renderer != null)
		{
			Configure(_renderer);
		}
		Invalidate();
	}

	private void SetColourGlimpse(bool on)
	{
		if (on == _colourGlimpse)
		{
			return;
		}
		_colourGlimpse = on;
		_glimpseChip.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(on ? 1.0 : 0.0, TimeSpan.FromMilliseconds(on ? 160.0 : 240.0)));
		if (_renderer != null)
		{
			Configure(_renderer);
		}
		Invalidate();
	}

	private void SetMode(Mode mode)
	{
		_mode = mode;
		_modes.Set(mode == Mode.Open);
	}

	private void Configure(IslandRenderer renderer)
	{
		Settings settings = _settings;
		// A new Theme makes the renderer drop its cached paints and shaders: only make one when the
		// surface or accent really changed, not on every slider step.
		string themeKey = settings.Surface + "|" + settings.Accent;
		if (renderer != _themed || themeKey != _themeKey)
		{
			renderer.Theme = Theme.Resolve(settings.Surface, settings.Accent);
			_themed = renderer;
			_themeKey = themeKey;
		}
		renderer.OpenScale = settings.OpenScale;
		renderer.RoundedBars = settings.Visualizer == "bars";
		renderer.AlbumBackground = MusicCardStyle.AlbumBackground(settings.MusicBackground) && !_colourGlimpse;
		renderer.ProgressBar = MusicCardStyle.Bar(settings.ProgressBar);
		renderer.HighContrast = AccessibilityPrefs.Resolve(settings.HigherContrast, WindowsAccessibility.HighContrast());
		bool reduceMotion = (renderer.ReduceMotion = AccessibilityPrefs.Resolve(settings.ReduceMotion, WindowsAccessibility.AnimationsOff()));
		_model.ReduceMotion = reduceMotion;
		_model.Notch = settings.Shape == IslandShape.Notch;
		_model.CornerRoundness = Corners.FromPercent(settings.CornerRoundness);
		_model.TopGap = ((settings.Shape == IslandShape.Notch) ? 0f : settings.TopGapDip);
		_model.TitleInPill = settings.TitleInPill;
		_model.TimeScale = AnimationPace.TimeScale(settings.AnimationSpeed);
	}

	public void Pause()
	{
		_paused = true;
		Hook(on: false);
	}

	public void Dispose()
	{
		Pause();
		ReleaseBackdrops();
		ReleaseGpu();
		if (_slow != null)
		{
			_slow.Stop();
			_slow.Tick -= OnRendering;
			_slow = null;
		}
		_renderer?.Dispose();
		_renderer = null;
		for (int i = 0; i < _covers.Length; i++)
		{
			_covers[i]?.Dispose();
			_covers[i] = null;
		}
		_covers = Array.Empty<SKImage>();
	}

	private void Hook(bool on)
	{
		if ((!on || !_paused) && on != _hooked)
		{
			_hooked = on;
			if (on)
			{
				_last = Now;
				_framesSinceShown = 0;
			}
			Pace(on ? Pacing.EveryFrame : Pacing.None);
		}
	}

	private void Schedule()
	{
		if (!_hooked)
		{
			Pace(Pacing.None);
			return;
		}
		double now = Now;
		Window window = Window.GetWindow(this);
		bool flag = window != null && window.WindowState == WindowState.Minimized;
		int num;
		if (!flag)
		{
			if (!_dirty && _renderer != null && !_model.IsAnimating)
			{
				SKPoint? pointerPx = _pointerPx;
				if (!pointerPx.HasValue && !(now < _replayAt))
				{
					num = ((now < _volumeShownUntil || _colourGlimpse) ? 1 : 0);
					goto IL_007a;
				}
			}
			num = 1;
		}
		else
		{
			num = 0;
		}
		goto IL_007a;
		IL_007a:
		bool flag2 = (byte)num != 0;
		bool flag3 = !flag && (_playing || (_renderer?.Animating ?? false));
		// Live frames (the playing song, the visualizer) ride the window's own frames when they are
		// cheap, so they move at 60 fps; the timer (30 fps asked, ~21 fps given by Windows' 15.6 ms
		// timer) is only the fallback for a slow machine.
		Pace(flag2 ? Pacing.EveryFrame : (flag3 ? ((_frameCost < 0.008 && !ResourceSaverState.SlowPreview) ? Pacing.EveryFrame : Pacing.Slow) : Pacing.None));
	}

	private void Pace(Pacing pacing)
	{
		if (pacing == _pacing)
		{
			return;
		}
		if (_pacing == Pacing.EveryFrame)
		{
			CompositionTarget.Rendering -= OnRendering;
		}
		else if (_pacing == Pacing.Slow)
		{
			_slow?.Stop();
		}
		if (_pacing == Pacing.None)
		{
			_last = Now;
		}
		_pacing = pacing;
		switch (pacing)
		{
		case Pacing.EveryFrame:
			CompositionTarget.Rendering += OnRendering;
			break;
		case Pacing.Slow:
			if (_slow == null)
			{
				_slow = new DispatcherTimer(DispatcherPriority.Render, base.Dispatcher)
				{
					Interval = TimeSpan.FromSeconds(1.0 / 30.0)
				};
				_slow.Tick += OnRendering;
			}
			_slow.Start();
			break;
		}
	}

	private void Invalidate()
	{
		_dirty = true;
		if (_hooked)
		{
			Pace(Pacing.EveryFrame);
		}
	}

	private void Release()
	{
		ReleaseBackdrops();
		ReleaseGpu();
		_renderer?.Dispose();
		_renderer = null;
		SKImage[] covers = _covers;
		for (int i = 0; i < covers.Length; i++)
		{
			covers[i]?.Dispose();
		}
		_covers = Array.Empty<SKImage>();
	}

	private void OnRendering(object? sender, EventArgs e)
	{
		try
		{
			Tick();
			Schedule();
		}
		catch (Exception ex)
		{
			Log.Write("Settings preview: " + ex);
			Hook(on: false);
		}
	}

	private void Tick()
	{
		if (base.IsVisible)
		{
			Window window = Window.GetWindow(this);
			if (window != null && window.IsVisible)
			{
				double now = Now;
				float num = (float)Math.Clamp(now - _last, 0.0, 0.1);
				_last = now;
				if (_playing)
				{
					_position += num;
					if (_position >= Songs[_song].Length)
					{
						Skip(1);
					}
				}
				EnsureRenderer();
				if (_colourGlimpse && now >= _colourGlimpseUntil)
				{
					SetColourGlimpse(on: false);
				}
				SyncHover(now);
				_model.Update(num);
				window = Window.GetWindow(this);
				// The preview draws on the CPU on the window's own thread; while the page glides it
				// waits, so the scroll gets every frame (it sits above the page, so nothing looks stuck).
				if ((window == null || window.WindowState != WindowState.Minimized) && (_dirty || _model.IsAnimating || _renderer.Animating || ((_playing || _renderer.LiveFrames) && now - _lastFrame >= ((_frameCost < 0.008) ? (1.0 / 60.0) : (1.0 / 30.0)))) && !(now - _lastFrame < _frameCost * 2.0) && (!SmoothScroll.Gliding || now - _lastFrame >= 0.25))
				{
					_dirty = false;
					_lastFrame = now;
					long timestamp = Stopwatch.GetTimestamp();
					Render(now);
					double cost = Stopwatch.GetElapsedTime(timestamp).TotalSeconds;
					// The first frames after a show can be cold (a texture, a shader program met for the
					// first time); they must not slow the pacing (the 2× gate above and the ~21 fps timer).
					_framesSinceShown++;
					_frameCost = ((_framesSinceShown <= 3) ? Math.Min(cost, 0.008) : cost);
					double costMs = cost * 1000.0;
					_statFrames++;
					_statSumMs += costMs;
					_statMaxMs = Math.Max(_statMaxMs, costMs);
					if (!double.IsNaN(_appliedAt) && double.IsNaN(_firstFrameAfterApplyMs))
					{
						_firstFrameAfterApplyMs = (Now - _appliedAt) * 1000.0;
					}
				}
				return;
			}
		}
		Hook(on: false);
	}

	private void SyncHover(double now)
	{
		SKPoint? pointerPx = _pointerPx;
		int num;
		if (pointerPx.HasValue)
		{
			SKPoint valueOrDefault = pointerPx.GetValueOrDefault();
			if (_renderer != null)
			{
				num = (SKRect.Inflate(_renderer.IslandRect(_model, 760f), 6f, 6f).Contains(ToStage(valueOrDefault)) ? 1 : 0);
				goto IL_0059;
			}
		}
		num = 0;
		goto IL_0059;
		IL_0059:
		bool flag = (byte)num != 0;
		if (flag && double.IsNaN(_hoverSince))
		{
			_hoverSince = now;
		}
		if (!flag)
		{
			_hoverSince = double.NaN;
		}
		double normal = HoverDelays.FromMilliseconds(_settings.HoverDelayMs).Normal;
		_hovered = (flag && now - _hoverSince >= normal) || (_hovered && flag);
		bool flag2 = now < _replayAt;
		_model.SetHovered(!flag2 && (_mode == Mode.Open || _hovered || (_model.Mode == IslandMode.Expanded && flag)));
	}

	private SKPoint ToStage(SKPoint px)
	{
		return new SKPoint((px.X - _offsetX) / _scale, px.Y / _scale);
	}

	internal string Describe()
	{
		return $"preview {GetHashCode():x} visible {base.IsVisible} loaded {base.IsLoaded} paused {_paused} hooked {_hooked} pacing {_pacing}";
	}

	private void Render(double now)
	{
		DpiScale dpi = VisualTreeHelper.GetDpi(this);
		int num = (int)Math.Max(1.0, Math.Round(base.ActualWidth * dpi.DpiScaleX)) - 2;
		int num2 = (int)Math.Max(1.0, Math.Round(base.ActualHeight * dpi.DpiScaleY)) - 2;
		if (num < 8 || num2 < 8)
		{
			return;
		}
		if (_bitmap == null || _bitmap.PixelWidth != num || _bitmap.PixelHeight != num2)
		{
			_bitmap = new WriteableBitmap(num, num2, 96.0 * dpi.DpiScaleX, 96.0 * dpi.DpiScaleY, PixelFormats.Pbgra32, null);
			_image.Source = _bitmap;
		}
		if (!_gpuTried)
		{
			_gpuTried = true;
			if (Environment.GetEnvironmentVariable("MOKU_PREVIEW_CPU") != "1")
			{
				// One GPU context for every preview the settings window shows, kept while the window
				// lives, so going back to Appearance doesn't build a device and compile shaders again.
				_gpu = (SharedGpu ?? (SharedGpu = Moku.Rendering.OffscreenGpu.TryCreate()));
			}
		}
		_bitmap.Lock();
		try
		{
			// On the GPU when there is one (the liquid glass shader and the blurs cost a fraction there),
			// read back into the bitmap; on the CPU otherwise or if the GPU fails.
			bool drawn = false;
			if (_gpu != null)
			{
				try
				{
					SKCanvas sKCanvas = _gpu.Begin(num, num2);
					if (sKCanvas != null)
					{
						sKCanvas.Save();
						DrawScene(sKCanvas, num, num2, now);
						sKCanvas.Restore();
						drawn = _gpu.End(_bitmap.BackBuffer, _bitmap.BackBufferStride);
					}
					if (!drawn)
					{
						throw new InvalidOperationException(_gpu.DeviceLost ? "the device was lost" : "the frame could not be read back");
					}
				}
				catch (Exception ex)
				{
					Log.Write("Settings preview: GPU frame failed, drawing on the CPU from now on: " + ex.Message);
					if (SharedGpu == _gpu)
					{
						SharedGpu = null;
					}
					_gpu.Dispose();
					_gpu = null;
					drawn = false;
				}
			}
			if (!drawn)
			{
				using SKSurface sKSurface = SKSurface.Create(new SKImageInfo(num, num2, SKColorType.Bgra8888, SKAlphaType.Premul), _bitmap.BackBuffer, _bitmap.BackBufferStride);
				if (sKSurface != null)
				{
					DrawScene(sKSurface.Canvas, num, num2, now);
				}
			}
			_bitmap.AddDirtyRect(new Int32Rect(0, 0, num, num2));
		}
		finally
		{
			_bitmap.Unlock();
		}
	}

	private Moku.Rendering.OffscreenGpu? _gpu;

	private bool _gpuTried;

	private static Moku.Rendering.OffscreenGpu? SharedGpu;

	private void ReleaseGpu()
	{
		_gpu = null;
		_gpuTried = false;
	}

	// Called when the settings window lets go of everything (a minute after it closes).
	internal static void ReleaseSharedGpu()
	{
		SharedGpu?.Dispose();
		SharedGpu = null;
		_primed = false;
	}

	private int _framesSinceShown;

	// True once a preview has built the renderer, the shared GPU context and Skia's shader programs ahead
	// of its first show; reset with the shared GPU.
	private static bool _primed;

	private void EnsureRenderer()
	{
		if (_renderer == null)
		{
			_renderer = new IslandRenderer(_metrics);
			Configure(_renderer);
			_covers = Enumerable.Range(0, Songs.Length).Select(MakeCover).ToArray();
			_model.SnapToTargets();
		}
	}

	// The first show of the preview used to stutter: the renderer, the D3D12 device and every Skia shader
	// program (gradients, path AA, text atlas, the liquid glass) were built inside its first visible frame.
	// While the preview is still hidden (the window opened on another page) this does that once, at idle
	// priority: one frame drawn off screen and read back, which is when Skia compiles the programs.
	private void Prime()
	{
		if (_primed || base.IsVisible || !base.IsLoaded)
		{
			return;
		}
		_primed = true;
		long timestamp = Stopwatch.GetTimestamp();
		nint pixels = 0;
		try
		{
			EnsureRenderer();
			if (!_gpuTried)
			{
				_gpuTried = true;
				if (Environment.GetEnvironmentVariable("MOKU_PREVIEW_CPU") != "1")
				{
					_gpu = (SharedGpu ?? (SharedGpu = Moku.Rendering.OffscreenGpu.TryCreate()));
				}
			}
			if (_gpu == null)
			{
				return;
			}
			DpiScale dpi = VisualTreeHelper.GetDpi(this);
			int width = (int)Math.Round(SettingsWindow.Look.ContentMaxWidth * dpi.DpiScaleX);
			int height = (int)Math.Round(208.0 * dpi.DpiScaleY);
			SKCanvas? canvas = _gpu.Begin(width, height);
			if (canvas == null)
			{
				return;
			}
			canvas.Save();
			DrawScene(canvas, width, height, Now);
			canvas.Restore();
			pixels = System.Runtime.InteropServices.Marshal.AllocHGlobal(width * height * 4);
			_gpu.End(pixels, width * 4);
			_dirty = true;
			Log.Write($"Settings preview: warmed up ahead of its first show in {Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds:0} ms");
		}
		catch (Exception ex)
		{
			Log.Write("Settings preview: warm-up failed: " + ex.Message);
		}
		finally
		{
			if (pixels != 0)
			{
				System.Runtime.InteropServices.Marshal.FreeHGlobal(pixels);
			}
		}
	}

	private void DrawScene(SKCanvas canvas, int width, int height, double now)
	{
		Settings settings = _settings;
		float num = (float)Math.Clamp(settings.Size, 70, 150) / 100f;
		float openScale = settings.OpenScale;
		float num2 = (float)height - 38f * (float)VisualTreeHelper.GetDpi(this).DpiScaleY;
		float musicHeight = _metrics.MusicHeight;
		float num3 = ((settings.Shape == IslandShape.Notch) ? 0f : settings.TopGapDip);
		float num4 = MathF.Min(MathF.Min((float)width * 0.86f / 400f, num2 / (musicHeight + num3)), MathF.Min((float)width * 0.94f / (400f * openScale * num), num2 / ((musicHeight * openScale + num3) * num)));
		_scale = num4 * num;
		// The make-believe desktop is drawn once per size and reused; the glass surfaces get a
		// blurred copy of it as their backdrop, so the preview shows the same liquid glass as the island.
		SKImage desktop = DesktopImage(width, height, num4);
		canvas.DrawImage(desktop, 0f, 0f);
		_renderer.GlassBackdrop = (_renderer.Theme.Glass ? GlassFor(desktop, settings.GlassBlur) : null);
		_renderer.StageOnScreen = default(SKPointI);
		int num5 = Math.Max(0, settings.EdgeMargin);
		float num6 = Math.Clamp(settings.Position switch
		{
			IslandPosition.Left => ((float)num5 + 200f * Math.Max(1f, openScale)) * num * num4, 
			IslandPosition.Right => (float)width - ((float)num5 + 200f * Math.Max(1f, openScale)) * num * num4, 
			_ => (float)width / 2f, 
		}, 200f * openScale * _scale, Math.Max(200f * openScale * _scale, (float)width - 200f * openScale * _scale));
		_offsetX = num6 - 380f * _scale;
		IslandRenderer renderer = _renderer;
		renderer.Side = IslandHost.SideOf(settings.Position);
		if (renderer.Side == IslandSide.Left)
		{
			_offsetX = (0f - renderer.StagePadding) * _scale;
		}
		else if (renderer.Side == IslandSide.Right)
		{
			_offsetX = (float)width - (760f - renderer.StagePadding) * _scale;
		}
		_model.Vertical = renderer.Side != IslandSide.Top;
		renderer.StageHeightDip = num2 / _scale;
		renderer.SideCentreY = num2 * (float)settings.SidePositionPercent / 100f / _scale;
		SKPoint? pointerPx = _pointerPx;
		SKPoint? pointer;
		if (pointerPx.HasValue)
		{
			SKPoint valueOrDefault = pointerPx.GetValueOrDefault();
			if (_model.Mode == IslandMode.Expanded)
			{
				pointer = ToStage(valueOrDefault);
				goto IL_0263;
			}
		}
		pointer = null;
		goto IL_0263;
		IL_0263:
		renderer.Pointer = pointer;
		renderer.MusicVolume = new MusicVolume(Available: true, _volume, _muted, _volumeShownUntil);
		Song song = Songs[_song];
		MediaSnapshot media = new MediaSnapshot(HasSession: true, _playing, song.Title, song.Artist, "Moku.Preview", new Moku.Core.Media.MediaTimeline(TimeSpan.FromSeconds(_position), TimeSpan.FromSeconds(song.Length), DateTimeOffset.Now, _playing), CanSeek: true, CanSkipNext: true, CanSkipPrevious: true, _song + 1);
		PanelContent panels = new PanelContent
		{
			Timer = PreviewTimer
		};
		canvas.Save();
		canvas.Translate(_offsetX, 0f);
		renderer.Draw(canvas, _scale, 760f, _model, media, _covers.ElementAtOrDefault(_song), default(HudContent), panels, DateTimeOffset.Now, now);
		canvas.Restore();
	}

	private SKImage? _desktop;

	private (int Width, int Height, float World) _desktopKey;

	private Moku.Rendering.GlassBackdrop? _glass;

	private (SKImage? Desktop, int Blur) _glassKey;

	private SKImage DesktopImage(int width, int height, float world)
	{
		(int, int, float) key = (width, height, world);
		if (_desktop != null && _desktopKey == key)
		{
			return _desktop;
		}
		using (SKSurface sKSurface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul)))
		{
			DrawDesktop(sKSurface.Canvas, width, height, world);
			_desktop?.Dispose();
			_desktop = sKSurface.Snapshot();
		}
		_desktopKey = key;
		return _desktop;
	}

	private Moku.Rendering.GlassBackdrop GlassFor(SKImage desktop, int blurPercent)
	{
		if (_glass != null && _glassKey.Desktop == desktop && _glassKey.Blur == blurPercent)
		{
			return _glass;
		}
		Moku.Core.Integrations.GlassBlurLook glassBlurLook = Moku.Core.Integrations.GlassBlur.For(blurPercent, 2.2f);
		_glass?.Image.Dispose();
		_glass = new Moku.Rendering.GlassBackdrop(Moku.Rendering.DesktopBackdrop.Duplication.Blur(desktop, glassBlurLook.Sigma, glassBlurLook.Scale), default(SKPointI), 0.2f, Moku.Rendering.DesktopBackdrop.Duplication.ScaleOf(desktop, glassBlurLook.Scale));
		_glassKey = (desktop, blurPercent);
		return _glass;
	}

	private void ReleaseBackdrops()
	{
		if (_renderer != null)
		{
			_renderer.GlassBackdrop = null;
		}
		_glass?.Image.Dispose();
		_glass = null;
		_desktop?.Dispose();
		_desktop = null;
		_glassKey = default((SKImage, int));
	}

	private static void DrawDesktop(SKCanvas canvas, int width, int height, float world)
	{
		canvas.Clear(new SKColor(15, 18, 34));
		using SKPaint sKPaint = new SKPaint
		{
			IsAntialias = true
		};
		using (SKShader shader = SKShader.CreateLinearGradient(new SKPoint(0f, 0f), new SKPoint(width, height), new SKColor[2]
		{
			new SKColor(27, 36, 64),
			new SKColor(15, 18, 34)
		}, SKShaderTileMode.Clamp))
		{
			sKPaint.Shader = shader;
			canvas.DrawRect(0f, 0f, width, height, sKPaint);
		}
		using (SKShader shader2 = SKShader.CreateRadialGradient(new SKPoint((float)width * 0.2f, (float)height * 1.1f), (float)width * 0.6f, new SKColor[2]
		{
			new SKColor(43, 74, 143),
			new SKColor(43, 74, 143, 0)
		}, SKShaderTileMode.Clamp))
		{
			sKPaint.Shader = shader2;
			canvas.DrawRect(0f, 0f, width, height, sKPaint);
		}
		using (SKShader shader3 = SKShader.CreateRadialGradient(new SKPoint((float)width * 0.9f, 0f), (float)width * 0.5f, new SKColor[2]
		{
			new SKColor(107, 43, 110),
			new SKColor(107, 43, 110, 0)
		}, SKShaderTileMode.Clamp))
		{
			sKPaint.Shader = shader3;
			canvas.DrawRect(0f, 0f, width, height, sKPaint);
		}
		sKPaint.Shader = null;
		float num = 40f * world;
		for (int i = 0; i < 2; i++)
		{
			float num2 = (14f + (float)i * 70f) * world;
			float num3 = 44f * world;
			sKPaint.Color = ((i == 0) ? new SKColor(239, 237, 232, 48) : new SKColor(byte.MaxValue, 200, 74, 176));
			canvas.DrawRoundRect(SKRect.Create(num2 + 8f * world, num3, num, num * ((i == 0) ? 1f : 0.8f)), 6f * world, 6f * world, sKPaint);
			sKPaint.Color = new SKColor(239, 237, 232, 96);
			canvas.DrawRoundRect(SKRect.Create(num2, num3 + num + 6f * world, num + 16f * world, 5f * world), 2.5f * world, 2.5f * world, sKPaint);
		}
	}

	private void Skip(int direction)
	{
		_renderer?.SkipDirection(direction);
		_song = (_song + direction + Songs.Length) % Songs.Length;
		_position = 0.0;
		Invalidate();
	}

	private void OnPointer(Point at)
	{
		DpiScale dpi = VisualTreeHelper.GetDpi(this);
		_pointerPx = new SKPoint((float)(at.X * dpi.DpiScaleX), (float)(at.Y * dpi.DpiScaleY));
		IslandRenderer renderer = _renderer;
		if (renderer != null && renderer.PressedHit.Kind == IslandHit.MusicVolume)
		{
			SetVolumeAt(_pointerPx.Value);
		}
		Image image = _image;
		IslandRenderer renderer2 = _renderer;
		bool flag = renderer2 != null;
		if (flag)
		{
			IslandHit kind = renderer2.HitTest(ToStage(_pointerPx.Value).X, ToStage(_pointerPx.Value).Y).Kind;
			bool flag2 = (uint)kind <= 1u;
			flag = !flag2;
		}
		image.Cursor = (flag ? Cursors.Hand : Cursors.Arrow);
		Invalidate();
	}

	private void OnPress(Point at)
	{
		OnPointer(at);
		IslandRenderer renderer = _renderer;
		if (renderer == null)
		{
			return;
		}
		SKPoint? pointerPx = _pointerPx;
		if (pointerPx.HasValue)
		{
			SKPoint valueOrDefault = pointerPx.GetValueOrDefault();
			SKPoint sKPoint = ToStage(valueOrDefault);
			renderer.PressedHit = renderer.HitTest(sKPoint.X, sKPoint.Y);
			if (renderer.PressedHit.Kind == IslandHit.MusicVolume)
			{
				SetVolumeAt(valueOrDefault);
			}
		}
	}

	private void OnRelease(Point at)
	{
		OnPointer(at);
		IslandRenderer renderer = _renderer;
		if (renderer == null)
		{
			return;
		}
		SKPoint? pointerPx = _pointerPx;
		if (!pointerPx.HasValue)
		{
			return;
		}
		SKPoint valueOrDefault = pointerPx.GetValueOrDefault();
		SKPoint sKPoint = ToStage(valueOrDefault);
		Hit pressedHit = renderer.PressedHit;
		renderer.PressedHit = Hit.None;
		Hit hit = renderer.HitTest(sKPoint.X, sKPoint.Y);
		if (hit.Kind != pressedHit.Kind)
		{
			return;
		}
		switch (hit.Kind)
		{
		case IslandHit.PlayPause:
			renderer.Kick(hit.Kind);
			_playing = !_playing;
			break;
		case IslandHit.Next:
			renderer.Kick(hit.Kind);
			Skip(1);
			break;
		case IslandHit.Previous:
			renderer.Kick(hit.Kind);
			Skip(-1);
			break;
		case IslandHit.Progress:
		{
			double num = renderer.ProgressAt(sKPoint.X);
			if (num >= 0.0)
			{
				_position = num * Songs[_song].Length;
			}
			break;
		}
		case IslandHit.AlbumBackground:
			_setBackground(MusicCardStyle.AlbumBackground(_settings.MusicBackground) ? "plain" : "album");
			break;
		case IslandHit.TabsMore:
			_model.ToggleTabs();
			break;
		case IslandHit.MusicMute:
			_muted = !_muted;
			_volumeShownUntil = Now + 0.9;
			break;
		}
		Invalidate();
	}

	private void SetVolumeAt(SKPoint px)
	{
		if (_renderer != null)
		{
			float num = _renderer.SliderAt(IslandHit.MusicVolume, ToStage(px).X, ToStage(px).Y);
			if (!(num < 0f))
			{
				_volume = num;
				_muted = false;
				_volumeShownUntil = Now + 0.9;
			}
		}
	}

	private void OnWheel(object sender, MouseWheelEventArgs e)
	{
		if (_model.Mode == IslandMode.Expanded)
		{
			_volume = MusicCardStyle.WheelStep(_muted ? 0f : _volume, e.Delta);
			_muted = false;
			_volumeShownUntil = Now + 0.9;
			Invalidate();
			e.Handled = true;
		}
	}

	private static SKImage MakeCover(int index)
	{
		using SKSurface sKSurface = SKSurface.Create(new SKImageInfo(240, 240, SKColorType.Rgba8888, SKAlphaType.Premul));
		SKCanvas canvas = sKSurface.Canvas;
		using SKPaint sKPaint = new SKPaint
		{
			IsAntialias = true
		};
		switch (index)
		{
		case 0:
		{
			// Dusk over water: indigo sky warming to rose and peach at the horizon, a soft sun half set,
			// and its reflection in a few fading strokes (no flat yellow disc).
			const float horizon = 150f;
			using (SKShader sky = SKShader.CreateLinearGradient(new SKPoint(0f, 0f), new SKPoint(0f, horizon), new SKColor[4]
			{
				new SKColor(27, 20, 64),
				new SKColor(92, 36, 104),
				new SKColor(194, 65, 107),
				new SKColor(242, 158, 109)
			}, new float[4] { 0f, 0.38f, 0.74f, 1f }, SKShaderTileMode.Clamp))
			{
				sKPaint.Shader = sky;
				canvas.DrawRect(0f, 0f, 240f, horizon, sKPaint);
			}
			using (SKShader water = SKShader.CreateLinearGradient(new SKPoint(0f, horizon), new SKPoint(0f, 240f), new SKColor[3]
			{
				new SKColor(88, 40, 92),
				new SKColor(36, 22, 66),
				new SKColor(18, 14, 40)
			}, new float[3] { 0f, 0.4f, 1f }, SKShaderTileMode.Clamp))
			{
				sKPaint.Shader = water;
				canvas.DrawRect(0f, horizon, 240f, 240f - horizon, sKPaint);
			}
			// A wide warm glow first, then the sun itself, clipped at the horizon.
			using (SKShader glow = SKShader.CreateRadialGradient(new SKPoint(120f, horizon), 120f, new SKColor[2]
			{
				new SKColor(255, 196, 150, 120),
				new SKColor(255, 196, 150, 0)
			}, SKShaderTileMode.Clamp))
			{
				sKPaint.Shader = glow;
				canvas.DrawRect(0f, 30f, 240f, 160f, sKPaint);
			}
			canvas.Save();
			canvas.ClipRect(new SKRect(0f, 0f, 240f, horizon));
			using (SKShader sun = SKShader.CreateRadialGradient(new SKPoint(120f, horizon - 6f), 46f, new SKColor[3]
			{
				new SKColor(255, 240, 222),
				new SKColor(255, 190, 150),
				new SKColor(255, 150, 130)
			}, new float[3] { 0f, 0.7f, 1f }, SKShaderTileMode.Clamp))
			{
				sKPaint.Shader = sun;
				canvas.DrawCircle(120f, horizon + 8f, 44f, sKPaint);
			}
			canvas.Restore();
			sKPaint.Shader = null;
			for (int k = 0; k < 6; k++)
			{
				float w = 70f - (float)k * 10f;
				sKPaint.Color = new SKColor(255, 200, 165, (byte)(150 - k * 22));
				canvas.DrawRoundRect(120f - w / 2f, horizon + 6f + (float)k * 11f, w, 3f, 1.5f, 1.5f, sKPaint);
			}
			break;
		}
		case 1:
		{
			using (SKShader shader2 = SKShader.CreateLinearGradient(new SKPoint(0f, 0f), new SKPoint(240f, 240f), new SKColor[2]
			{
				new SKColor(11, 61, 145),
				new SKColor(0, 180, 216)
			}, SKShaderTileMode.Clamp))
			{
				sKPaint.Shader = shader2;
				canvas.DrawRect(0f, 0f, 240f, 240f, sKPaint);
			}
			sKPaint.Shader = null;
			sKPaint.Style = SKPaintStyle.Stroke;
			sKPaint.StrokeWidth = 6f;
			for (int l = 0; l < 7; l++)
			{
				using SKPath sKPath2 = new SKPath();
				for (int m = 0; m <= 240; m += 8)
				{
					float y = (float)(60 + l * 26) + MathF.Sin((float)m / 22f + (float)l) * 9f;
					if (m == 0)
					{
						sKPath2.MoveTo(m, y);
					}
					else
					{
						sKPath2.LineTo(m, y);
					}
				}
				sKPaint.Color = new SKColor(202, 240, 248, (byte)(255f * (0.25f + (float)l * 0.1f)));
				canvas.DrawPath(sKPath2, sKPaint);
			}
			sKPaint.Style = SKPaintStyle.Fill;
			sKPaint.Color = new SKColor(byte.MaxValue, byte.MaxValue, byte.MaxValue, 208);
			canvas.DrawCircle(178f, 52f, 18f, sKPaint);
			break;
		}
		default:
		{
			canvas.Clear(new SKColor(18, 53, 36));
			(float, float, SKColor)[] array = new(float, float, SKColor)[5]
			{
				(70f, 80f, new SKColor(181, 228, 140)),
				(160f, 70f, new SKColor(byte.MaxValue, 230, 109)),
				(120f, 160f, new SKColor(82, 183, 136)),
				(190f, 175f, new SKColor(217, 237, 146)),
				(50f, 185f, new SKColor(118, 200, 147))
			};
			for (int i = 0; i < array.Length; i++)
			{
				(float, float, SKColor) tuple = array[i];
				float item = tuple.Item1;
				float item2 = tuple.Item2;
				SKColor item3 = tuple.Item3;
				sKPaint.Color = item3;
				for (int j = 0; j < 6; j++)
				{
					canvas.Save();
					canvas.Translate(item + MathF.Cos(j) * 18f, item2 + MathF.Sin(j) * 18f);
					canvas.RotateRadians(j);
					canvas.DrawOval(0f, 0f, 20f, 10f, sKPaint);
					canvas.Restore();
				}
				sKPaint.Color = new SKColor(18, 53, 36);
				canvas.DrawCircle(item, item2, 9f, sKPaint);
			}
			break;
		}
		}
		return sKSurface.Snapshot();
	}
}
