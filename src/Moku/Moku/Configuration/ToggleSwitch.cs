using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Moku.Configuration;

// macOS's small switch: a 32×18 track, a 14 px white thumb, off #787880 at 36 % with a 1 px edge (3.6:1,
// so the track shows on the card) and on in the switch colour (systemGreen in multicolour, 6.9:1 against
// the card, else the accent), sliding in 150 ms. The control is 24 px tall round the 18 px track, so the
// pointer target meets WCAG 2.5.8. Disabled it keeps its state and fades to 40 %, so an on switch that
// can't change still reads as on.
internal sealed class ToggleSwitch : ToggleButton
{
	private const double TargetHeight = 24.0;

	private static Brush OnBrush = SettingsWindow.Look.SwitchOn;

	private static readonly Brush OffBrush = SettingsWindow.Look.SwitchOff;

	private static readonly Brush OffEdge = SettingsWindow.Look.SwitchOffEdge;

	private static readonly Duration Slide = new Duration(TimeSpan.FromMilliseconds(150L));

	private const double KnobTravel = SettingsWindow.Look.SwitchWidth - SettingsWindow.Look.SwitchHeight;

	private Border? _track;

	private Ellipse? _knob;

	private TranslateTransform? _knobShift;

	private bool _suppress;

	public bool IsOn => base.IsChecked == true;

	public event Action<bool>? Toggled;

	public static void UseAccent(Color color, Color surface)
	{
		OnBrush = Freeze(color.R, color.G, color.B);
	}

	// The settings window's live accent brush: switches already on recolour when it changes.
	public static void UseAccent(Brush brush)
	{
		OnBrush = brush;
	}

	public ToggleSwitch(bool isOn)
	{
		base.Width = SettingsWindow.Look.SwitchWidth;
		base.Height = TargetHeight;
		base.Cursor = Cursors.Hand;
		base.Background = Brushes.Transparent;
		base.BorderThickness = new Thickness(0.0);
		base.Focusable = true;
		base.IsChecked = isOn;
		base.Template = BuildTemplate();
		base.FocusVisualStyle = FocusRing();
		base.Checked += delegate
		{
			OnStateChanged(on: true);
		};
		base.Unchecked += delegate
		{
			OnStateChanged(on: false);
		};
		base.IsEnabledChanged += delegate
		{
			base.Opacity = (base.IsEnabled ? 1.0 : SettingsWindow.Look.DisabledOpacity);
		};
	}

	public void Set(bool on, bool animate)
	{
		if (IsOn != on)
		{
			_suppress = true;
			base.IsChecked = on;
			_suppress = false;
			Render(on, animate);
		}
	}

	public override void OnApplyTemplate()
	{
		base.OnApplyTemplate();
		_track = GetTemplateChild("Track") as Border;
		if (GetTemplateChild("Knob") is Ellipse ellipse)
		{
			_knob = ellipse;
			_knobShift = new TranslateTransform(IsOn ? KnobTravel : 0.0, 0.0);
			ellipse.RenderTransform = _knobShift;
		}
		Render(IsOn, animate: false);
	}

	private void OnStateChanged(bool on)
	{
		Render(on, animate: true);
		if (!_suppress)
		{
			this.Toggled?.Invoke(on);
		}
	}

	private void Render(bool on, bool animate)
	{
		if (_track != null)
		{
			_track.Background = (on ? OnBrush : OffBrush);
			_track.BorderBrush = (on ? OnBrush : OffEdge);
		}
		if (_knobShift != null)
		{
			if (animate)
			{
				_knobShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(on ? KnobTravel : 0.0, Slide)
				{
					EasingFunction = new CubicEase
					{
						EasingMode = EasingMode.EaseOut
					}
				});
			}
			else
			{
				_knobShift.BeginAnimation(TranslateTransform.XProperty, null);
				_knobShift.X = (on ? KnobTravel : 0.0);
			}
		}
	}

	private static ControlTemplate? _cachedTemplate;

	private static Style? _focusRing;

	private static ControlTemplate BuildTemplate()
	{
		if (_cachedTemplate != null)
		{
			return _cachedTemplate;
		}
		FrameworkElementFactory knob = new FrameworkElementFactory(typeof(Ellipse), "Knob");
		knob.SetValue(FrameworkElement.WidthProperty, 14.0);
		knob.SetValue(FrameworkElement.HeightProperty, 14.0);
		knob.SetValue(Shape.FillProperty, Brushes.White);
		knob.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
		knob.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		// 2 px from the track's outer edge, inside its 1 px border.
		knob.SetValue(FrameworkElement.MarginProperty, new Thickness(1.0, 0.0, 0.0, 0.0));
		DropShadowEffect shadow = new DropShadowEffect
		{
			BlurRadius = 3.0,
			ShadowDepth = 0.5,
			Direction = 270.0,
			Opacity = 0.35,
			Color = Colors.Black
		};
		shadow.Freeze();
		knob.SetValue(UIElement.EffectProperty, shadow);
		FrameworkElementFactory track = new FrameworkElementFactory(typeof(Border), "Track");
		track.SetValue(Border.CornerRadiusProperty, new CornerRadius(SettingsWindow.Look.SwitchHeight / 2.0));
		track.SetValue(Border.BackgroundProperty, OffBrush);
		track.SetValue(Border.BorderBrushProperty, OffEdge);
		track.SetValue(Border.BorderThicknessProperty, new Thickness(1.0));
		track.SetValue(FrameworkElement.HeightProperty, SettingsWindow.Look.SwitchHeight);
		track.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		track.AppendChild(knob);
		// The transparent root is the 24 px pointer target; the track sits in its middle.
		FrameworkElementFactory target = new FrameworkElementFactory(typeof(Grid));
		target.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
		target.AppendChild(track);
		ControlTemplate template = new ControlTemplate(typeof(ToggleSwitch))
		{
			VisualTree = target
		};
		template.Seal();
		_cachedTemplate = template;
		return template;
	}

	// The keyboard focus ring: 3 px of half-transparent accent around the track (keyboard only, as
	// WPF shows focus visuals only after Tab). The control is 3 px taller than the track above and below,
	// so the ring reaches 3 px past the track's sides and just fills the control's height.
	private static Style FocusRing()
	{
		if (_focusRing != null)
		{
			return _focusRing;
		}
		double inset = (TargetHeight - SettingsWindow.Look.SwitchHeight) / 2.0;
		FrameworkElementFactory ring = new FrameworkElementFactory(typeof(Border));
		ring.SetValue(Border.BorderBrushProperty, SettingsWindow.Look.FocusRing);
		ring.SetValue(Border.BorderThicknessProperty, new Thickness(3.0));
		ring.SetValue(Border.CornerRadiusProperty, new CornerRadius(SettingsWindow.Look.SwitchHeight / 2.0 + 3.0));
		ring.SetValue(FrameworkElement.MarginProperty, new Thickness(-3.0, inset - 3.0, -3.0, inset - 3.0));
		Style style = new Style(typeof(Control));
		style.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(Control))
		{
			VisualTree = ring
		}));
		style.Seal();
		_focusRing = style;
		return style;
	}

	private static Brush Freeze(byte r, byte g, byte b)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(Color.FromRgb(r, g, b));
		solidColorBrush.Freeze();
		return solidColorBrush;
	}
}
