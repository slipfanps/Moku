using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using MokuSetup.Core;
using Path = System.Windows.Shapes.Path;

namespace MokuSetup;

/// <summary>Small builders for the pages, so each page reads top to bottom.</summary>
internal static class Ui
{
	public static Brush Res(string key) => (Brush)Application.Current.Resources[key];

	public static TextBlock Title(string text) => new TextBlock
	{
		Text = text,
		FontSize = 22,
		FontWeight = FontWeights.SemiBold,
		Foreground = Res("TextBrush"),
		TextWrapping = TextWrapping.Wrap,
		Margin = new Thickness(0, 0, 0, 16)
	};

	public static TextBlock Body(string text, double bottom = 10) => new TextBlock
	{
		Text = text,
		TextWrapping = TextWrapping.Wrap,
		LineHeight = 20,
		Foreground = Res("BodyBrush"),
		Margin = new Thickness(0, 0, 0, bottom)
	};

	public static TextBlock Muted(string text, double size = 12, double bottom = 0) => new TextBlock
	{
		Text = text,
		FontSize = size,
		TextWrapping = TextWrapping.Wrap,
		LineHeight = size + 5,
		Foreground = Res("SecondaryBrush"),
		Margin = new Thickness(0, 0, 0, bottom)
	};

	public static TextBlock Strong(string text, double size = 13) => new TextBlock
	{
		Text = text,
		FontSize = size,
		FontWeight = FontWeights.SemiBold,
		Foreground = Res("TextBrush"),
		TextWrapping = TextWrapping.Wrap
	};

	public static Border Card(UIElement child, Thickness? padding = null, double bottom = 12) => new Border
	{
		Background = Res("CardBrush"),
		BorderBrush = Res("CardBorderBrush"),
		BorderThickness = new Thickness(1),
		CornerRadius = new CornerRadius(10),
		Padding = padding ?? new Thickness(18, 16, 18, 16),
		Margin = new Thickness(0, 0, 0, bottom),
		Child = child
	};

	public static Border Separator() => new Border
	{
		Height = 1,
		Background = Res("SeparatorBrush"),
		Margin = new Thickness(0, 12, 0, 12)
	};

	public static StackPanel Stack(params UIElement[] children)
	{
		StackPanel panel = new StackPanel();
		foreach (UIElement child in children)
		{
			panel.Children.Add(child);
		}
		return panel;
	}

	public static Button PushButton(string text, string style, Action click)
	{
		Button button = new Button
		{
			Content = text,
			Style = (Style)Application.Current.Resources[style],
			Margin = new Thickness(10, 0, 0, 0)
		};
		button.Click += (_, _) => click();
		return button;
	}

	public static CheckBox Check(object content, bool? isChecked, Action<bool> changed, bool enabled = true)
	{
		CheckBox box = new CheckBox
		{
			Content = content,
			IsChecked = isChecked,
			IsEnabled = enabled
		};
		// Checked/Unchecked rather than Click: keyboard and UI Automation toggles count too.
		box.Checked += (_, _) => changed(true);
		box.Unchecked += (_, _) => changed(false);
		return box;
	}

	/// <summary>A component row: checkbox, name and size on one line, the description under the name.</summary>
	public static Grid ComponentRow(CheckBox box, string name, string size, string description, string? badge = null)
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		box.Content = null;
		box.VerticalAlignment = VerticalAlignment.Top;
		box.Margin = new Thickness(0, 1, 12, 0);
		grid.Children.Add(box);
		StackPanel text = new StackPanel();
		StackPanel head = new StackPanel { Orientation = Orientation.Horizontal };
		head.Children.Add(Strong(name));
		if (badge != null)
		{
			head.Children.Add(new Border
			{
				Background = new SolidColorBrush(Color.FromArgb(0x26, 0x30, 0xD1, 0x58)),
				CornerRadius = new CornerRadius(4),
				Padding = new Thickness(6, 1, 6, 2),
				Margin = new Thickness(8, 0, 0, 0),
				VerticalAlignment = VerticalAlignment.Center,
				Child = new TextBlock { Text = badge, FontSize = 11, FontWeight = FontWeights.Medium, Foreground = Res("GreenBrush") }
			});
		}
		text.Children.Add(head);
		if (description.Length > 0)
		{
			TextBlock desc = Muted(description);
			desc.Margin = new Thickness(0, 3, 0, 0);
			text.Children.Add(desc);
		}
		Grid.SetColumn(text, 1);
		grid.Children.Add(text);
		TextBlock sizeText = new TextBlock { Text = size, Foreground = Res("SecondaryBrush"), Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
		Grid.SetColumn(sizeText, 2);
		grid.Children.Add(sizeText);
		// Clicking the text toggles the box too.
		text.Cursor = box.IsEnabled ? System.Windows.Input.Cursors.Hand : null;
		text.Background = Brushes.Transparent;
		text.MouseLeftButtonUp += (_, _) =>
		{
			if (box.IsEnabled)
			{
				box.IsChecked = box.IsChecked != true;
			}
		};
		return grid;
	}

	/// <summary>The Moku logo: a dark rounded tile with a white capsule and one blue pixel (assets/brand/moku-icon.svg).</summary>
	public static Viewbox Logo(double size)
	{
		Canvas canvas = new Canvas { Width = 120, Height = 120 };
		Rectangle tile = new Rectangle
		{
			Width = 120,
			Height = 120,
			RadiusX = 30,
			RadiusY = 30,
			Fill = new LinearGradientBrush(Color.FromRgb(0x3A, 0x3B, 0x3F), Color.FromRgb(0x15, 0x16, 0x18), 90)
		};
		Rectangle sheen = new Rectangle
		{
			Width = 120,
			Height = 120,
			RadiusX = 30,
			RadiusY = 30,
			Fill = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x38, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.5) }, 90)
		};
		Rectangle capsule = new Rectangle { Width = 52, Height = 22, RadiusX = 11, RadiusY = 11, Fill = new SolidColorBrush(Color.FromRgb(0xF5, 0xF5, 0xF7)) };
		Canvas.SetLeft(capsule, 18);
		Canvas.SetTop(capsule, 49);
		Rectangle pixel = new Rectangle { Width = 22, Height = 22, RadiusX = 4.5, RadiusY = 4.5, Fill = new SolidColorBrush(Color.FromRgb(0x0A, 0x84, 0xFF)) };
		Canvas.SetLeft(pixel, 78);
		Canvas.SetTop(pixel, 49);
		canvas.Children.Add(tile);
		canvas.Children.Add(sheen);
		canvas.Children.Add(capsule);
		canvas.Children.Add(pixel);
		return new Viewbox { Width = size, Height = size, Child = canvas };
	}

	/// <summary>A small status mark for the install checklist.</summary>
	public static FrameworkElement StateMark(StepState state)
	{
		Grid grid = new Grid { Width = 16, Height = 16, Margin = new Thickness(0, 1, 10, 0), VerticalAlignment = VerticalAlignment.Top };
		switch (state)
		{
			case StepState.Done:
				grid.Children.Add(new Ellipse { Fill = Res("GreenBrush") });
				grid.Children.Add(new Path { Data = Geometry.Parse("M4.3,8.3 L7,10.9 L11.8,5.6"), Stroke = Brushes.White, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
				break;
			case StepState.Active:
				grid.Children.Add(new Spinner());
				break;
			case StepState.Failed:
				grid.Children.Add(new Ellipse { Fill = Res("DangerBrush") });
				grid.Children.Add(new Rectangle { Width = 2, Height = 7, Fill = Brushes.White, RadiusX = 1, RadiusY = 1, Margin = new Thickness(0, 0, 0, 3) });
				grid.Children.Add(new Rectangle { Width = 2, Height = 2, Fill = Brushes.White, Margin = new Thickness(0, 9, 0, 0) });
				break;
			case StepState.Skipped:
				grid.Children.Add(new Ellipse { Stroke = Res("TertiaryBrush"), StrokeThickness = 1.5 });
				grid.Children.Add(new Rectangle { Width = 7, Height = 1.6, Fill = Res("TertiaryBrush") });
				break;
			default:
				grid.Children.Add(new Ellipse { Stroke = Res("TertiaryBrush"), StrokeThickness = 1.5, Width = 12, Height = 12 });
				break;
		}
		return grid;
	}
}

/// <summary>A thin progress line with a determinate and a "busy" mode.</summary>
internal sealed class ProgressLine : Border
{
	private readonly Border _fill;

	private readonly Border _chunk;

	private readonly TranslateTransform _move = new TranslateTransform();

	private bool _busy;

	public ProgressLine()
	{
		Height = 6;
		CornerRadius = new CornerRadius(3);
		Background = Ui.Res("TrackBrush");
		ClipToBounds = true;
		Grid grid = new Grid();
		_fill = new Border { Background = Ui.Res("PrimaryBrush"), CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
		_chunk = new Border { Background = Ui.Res("PrimaryBrush"), CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Width = 90, RenderTransform = _move, Visibility = Visibility.Collapsed };
		grid.Children.Add(_fill);
		grid.Children.Add(_chunk);
		Child = grid;
		Clip = null;
		SizeChanged += (_, _) =>
		{
			if (_busy)
			{
				Animate();
			}
		};
	}

	public void Set(double fraction)
	{
		if (fraction < 0)
		{
			if (!_busy)
			{
				_busy = true;
				_fill.Visibility = Visibility.Collapsed;
				_chunk.Visibility = Visibility.Visible;
				Animate();
			}
			return;
		}
		if (_busy)
		{
			_busy = false;
			_move.BeginAnimation(TranslateTransform.XProperty, null);
			_chunk.Visibility = Visibility.Collapsed;
			_fill.Visibility = Visibility.Visible;
		}
		_fill.Width = Math.Max(0, ActualWidth) * Math.Clamp(fraction, 0, 1);
		Tag = fraction;
	}

	private void Animate()
	{
		double width = Math.Max(ActualWidth, 200);
		_move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-_chunk.Width, width, TimeSpan.FromSeconds(1.4)) { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
	}

	protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
	{
		base.OnRenderSizeChanged(sizeInfo);
		if (!_busy && Tag is double fraction)
		{
			_fill.Width = sizeInfo.NewSize.Width * Math.Clamp(fraction, 0, 1);
		}
	}
}

/// <summary>A small spinning arc for the active step.</summary>
internal sealed class Spinner : Grid
{
	public Spinner()
	{
		Width = 14;
		Height = 14;
		Path arc = new Path
		{
			Data = Geometry.Parse("M7,1 A6,6 0 1 1 1,7"),
			Stroke = Ui.Res("PrimaryBrush"),
			StrokeThickness = 2,
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round,
			RenderTransformOrigin = new Point(0.5, 0.5)
		};
		RotateTransform rotate = new RotateTransform();
		arc.RenderTransform = rotate;
		Children.Add(arc);
		rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever });
	}
}
