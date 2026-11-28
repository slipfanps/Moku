using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Moku.Localization;

namespace Moku.Configuration;

// A sheet, as in macOS System Settings: an in-window modal for settings that need more room than a
// row. It dims the page, shows a centred 480 px card with a title, its content and a Done button, and
// closes on Done or Esc (and when the page it belongs to goes away). Build the content with the
// shared builders (Group, Row, RowShell, ChoiceRow, SelectRow, TextRow...), as on a page.
internal static partial class SettingsWindow
{
	private const double SheetWidth = 480.0;

	private const double SheetRadius = 12.0;

	private const double SheetPadding = 20.0;

	// What is behind an open sheet. Darker than macOS's own dimming: there the sheet also slides out
	// of the title bar, a still card needs the contrast.
	private static readonly Brush SheetDim = FrozenSheetBrush(Color.FromArgb(0x73, 0, 0, 0));

	private static Action? _closeSheet;

	internal static bool SheetOpen => _closeSheet != null;

	internal static void CloseSheet()
	{
		_closeSheet?.Invoke();
	}

	// anchor: what opened the sheet (focus goes back to it), or anything else on the page.
	private static void ShowSheet(FrameworkElement anchor, string title, string subtitle, IReadOnlyList<UIElement> body, Action? closed = null)
	{
		CloseSheet();
		Window? window = Window.GetWindow(anchor);
		Grid? host = SheetHost(anchor);
		if (window == null || host == null)
		{
			return;
		}
		StackPanel content = new StackPanel
		{
			Margin = new Thickness(SheetPadding, 0.0, SheetPadding, 0.0)
		};
		foreach (UIElement element in body)
		{
			content.Children.Add(element);
		}
		SpaceSheet(content);
		ScrollViewer scroll = new ScrollViewer
		{
			Content = content,
			VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Focusable = false
		};
		StackPanel header = new StackPanel
		{
			Margin = new Thickness(SheetPadding + Look.CardPaddingX, 18.0, SheetPadding + Look.CardPaddingX, 16.0)
		};
		TextBlock heading = new TextBlock
		{
			Text = Loc.T(title),
			TextWrapping = TextWrapping.Wrap
		};
		Look.Text(heading, Look.ToolbarTitleSize, FontWeights.SemiBold, Look.TextPrimary, 20.0);
		header.Children.Add(heading);
		if (subtitle.Length > 0)
		{
			TextBlock under = new TextBlock
			{
				Text = Loc.T(subtitle),
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
			};
			Look.Text(under, Look.SubtitleSize, FontWeights.Normal, Look.TextSecondary, 16.0);
			header.Children.Add(under);
		}
		Action? close = null;
		Button done = SheetButton("Done", primary: true, delegate
		{
			close?.Invoke();
		});
		done.IsDefault = false;
		StackPanel buttons = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(SheetPadding, 20.0, SheetPadding, SheetPadding)
		};
		buttons.Children.Add(done);
		DockPanel dock = new DockPanel();
		DockPanel.SetDock(header, Dock.Top);
		DockPanel.SetDock(buttons, Dock.Bottom);
		dock.Children.Add(header);
		dock.Children.Add(buttons);
		// macOS overlay scrollbar (system layer), so a long sheet shows where it is while it scrolls.
		dock.Children.Add(OverlayScrollbar(scroll));
		Border card = new Border
		{
			Background = Look.ContentBackground,
			BorderBrush = Look.PanelEdge,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(SheetRadius),
			Child = dock,
			Focusable = true,
			FocusVisualStyle = null,
			SnapsToDevicePixels = true,
			UseLayoutRounding = true
		};
		KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Cycle);
		KeyboardNavigation.SetDirectionalNavigation(card, KeyboardNavigationMode.Contained);
		AutomationNameOf(card, title);
		// The shadow is its own layer: an effect on the card itself would draw its text without ClearType.
		Border shadow = new Border
		{
			Background = Look.ContentBackground,
			CornerRadius = new CornerRadius(SheetRadius),
			IsHitTestVisible = false,
			Effect = new DropShadowEffect
			{
				Color = Colors.Black,
				BlurRadius = 40.0,
				ShadowDepth = 12.0,
				Direction = 270.0,
				Opacity = 0.5
			}
		};
		ScaleTransform zoom = new ScaleTransform(1.0, 1.0);
		Grid frame = new Grid
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = zoom,
			Children =
			{
				(UIElement)shadow,
				(UIElement)card
			}
		};
		Grid overlay = new Grid
		{
			Background = SheetDim,
			Children = { (UIElement)frame }
		};
		// Clicks on the dimmed page do nothing, as with a macOS sheet; they don't reach the page either.
		overlay.MouseDown += delegate(object _, MouseButtonEventArgs e)
		{
			e.Handled = true;
		};
		overlay.MouseWheel += delegate(object _, MouseWheelEventArgs e)
		{
			if (!frame.IsMouseOver)
			{
				e.Handled = true;
			}
		};
		Grid.SetRowSpan(overlay, Math.Max(1, host.RowDefinitions.Count));
		Grid.SetColumnSpan(overlay, Math.Max(1, host.ColumnDefinitions.Count));
		System.Windows.Controls.Panel.SetZIndex(overlay, 10000);
		FrameworkElement? page = _scroll?.Content as FrameworkElement;
		if (page != null && !anchor.IsDescendantOf(page))
		{
			page = null;
		}
		Fit();
		host.Children.Add(overlay);
		host.SizeChanged += OnHostSize;
		window.PreviewKeyDown += OnKey;
		if (page != null)
		{
			page.Unloaded += OnPageGone;
		}
		close = Close;
		_closeSheet = Close;
		if (SystemParameters.ClientAreaAnimation)
		{
			Duration duration = new Duration(TimeSpan.FromMilliseconds(180.0));
			CubicEase ease = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			};
			overlay.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(140.0))));
			zoom.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1.0, duration)
			{
				EasingFunction = ease
			});
			zoom.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1.0, duration)
			{
				EasingFunction = ease
			});
		}
		card.Dispatcher.BeginInvoke((Action)delegate
		{
			if (_closeSheet == close)
			{
				card.Focus();
			}
		}, System.Windows.Threading.DispatcherPriority.Input);
		void Fit()
		{
			if (host.ActualWidth > 0.0)
			{
				frame.Width = Math.Min(SheetWidth, Math.Max(240.0, host.ActualWidth - 32.0));
				card.MaxHeight = Math.Max(160.0, host.ActualHeight - 48.0);
				shadow.MaxHeight = card.MaxHeight;
			}
			else
			{
				frame.Width = SheetWidth;
			}
		}
		void OnHostSize(object? sender, SizeChangedEventArgs e)
		{
			Fit();
		}
		void OnPageGone(object? sender, RoutedEventArgs e)
		{
			Close();
		}
		void OnKey(object? sender, KeyEventArgs e)
		{
			if (e.Key != Key.Escape || _closeSheet != close)
			{
				return;
			}
			// An open drop-down inside the sheet takes Esc first.
			for (DependencyObject? node = Keyboard.FocusedElement as DependencyObject; node != null; node = LogicalTreeHelper.GetParent(node) ?? VisualParent(node))
			{
				if (node is ComboBox { IsDropDownOpen: true })
				{
					return;
				}
			}
			e.Handled = true;
			Close();
		}
		void Close()
		{
			if (_closeSheet != close)
			{
				return;
			}
			_closeSheet = null;
			window.PreviewKeyDown -= OnKey;
			host.SizeChanged -= OnHostSize;
			if (page != null)
			{
				page.Unloaded -= OnPageGone;
			}
			// Text fields commit when they lose focus; let them before they leave the tree.
			if (overlay.IsKeyboardFocusWithin)
			{
				Keyboard.ClearFocus();
			}
			// Done means done: edits a row holds until the page is left (the ticker's) are kept now.
			CommitStaged();
			host.Children.Remove(overlay);
			closed?.Invoke();
			if (anchor.IsLoaded && anchor.Focusable && anchor.IsVisible)
			{
				anchor.Focus();
			}
		}
	}

	// The page area to cover: the outermost grid between the anchor and the window's content that the
	// settings code built (not a control template's).
	private static Grid? SheetHost(FrameworkElement anchor)
	{
		Grid? found = null;
		DependencyObject? node = anchor;
		Window? window = Window.GetWindow(anchor);
		while (node != null && node != window && node != _host)
		{
			if (node is Grid grid && grid.TemplatedParent == null && !grid.IsItemsHost)
			{
				found = grid;
			}
			node = VisualParent(node);
		}
		return found;
	}

	private static DependencyObject? VisualParent(DependencyObject node)
	{
		if (node is Visual || node is System.Windows.Media.Media3D.Visual3D)
		{
			return VisualTreeHelper.GetParent(node);
		}
		return null;
	}

	// The rhythm of a page, inside a sheet: group title → card 6, card → its footnote 6, anything →
	// the next group 20. Loose text lines up with the text inside the cards.
	private static void SpaceSheet(Panel panel)
	{
		bool first = true;
		bool afterHeader = false;
		bool afterCard = false;
		foreach (UIElement child in panel.Children)
		{
			if (!(child is FrameworkElement element))
			{
				continue;
			}
			double top = (first ? 0.0 : Look.BlockGap);
			if (element is TextBlock { Tag: SectionTag } section)
			{
				section.Margin = new Thickness(Look.CardPaddingX, top, Look.CardPaddingX, Look.HeaderToCard);
				afterHeader = true;
				afterCard = false;
			}
			else if (element is TextBlock note)
			{
				note.TextWrapping = TextWrapping.Wrap;
				Look.Text(note, Look.CaptionSize, FontWeights.Normal, Look.TextSecondary, 16.0);
				note.Margin = (afterCard ? new Thickness(Look.CardPaddingX, Look.CardToFooter, Look.CardPaddingX, 0.0) : new Thickness(Look.CardPaddingX, afterHeader ? 0.0 : top, Look.CardPaddingX, Look.HeaderToCard));
				afterHeader = !afterCard;
				afterCard = false;
			}
			else
			{
				Thickness margin = element.Margin;
				element.Margin = new Thickness(margin.Left, afterHeader ? 0.0 : top, margin.Right, 0.0);
				afterHeader = false;
				afterCard = true;
			}
			first = false;
		}
	}

	// A push button as macOS draws one: 26 px tall, hugging its label. The default button is accent.
	private static Button SheetButton(string text, bool primary, Action onClick)
	{
		Button button = new Button
		{
			Content = Loc.T(text),
			MinWidth = 72.0,
			Height = Look.ControlHeight,
			Padding = new Thickness(12.0, 0.0, 12.0, 0.0),
			Background = (primary ? Look.Accent : Look.ControlFill),
			Foreground = (primary ? Look.OnAccent : Look.TextPrimary),
			FontFamily = Look.Font,
			FontSize = Look.ControlTextSize,
			FontWeight = FontWeights.Medium,
			Cursor = Cursors.Hand,
			Template = SheetButtonTemplate(primary ? Look.AccentHover : Look.ControlFillHover, primary ? Look.AccentPressed : Look.ControlFill)
		};
		button.Click += delegate
		{
			onClick();
		};
		return button;
	}

	private static ControlTemplate SheetButtonTemplate(Brush hover, Brush pressed)
	{
		FrameworkElementFactory face = new FrameworkElementFactory(typeof(Border), "face");
		face.SetValue(Border.CornerRadiusProperty, new CornerRadius(Look.ControlRadius));
		face.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
		face.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
		FrameworkElementFactory label = new FrameworkElementFactory(typeof(ContentPresenter));
		label.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		label.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		face.AppendChild(label);
		FrameworkElementFactory ring = new FrameworkElementFactory(typeof(Border), "ring");
		ring.SetValue(Border.CornerRadiusProperty, new CornerRadius(Look.ControlRadius + 3.0));
		ring.SetValue(Border.BorderBrushProperty, Look.FocusRing);
		ring.SetValue(Border.BorderThicknessProperty, new Thickness(3.0));
		ring.SetValue(FrameworkElement.MarginProperty, new Thickness(-3.0));
		ring.SetValue(UIElement.VisibilityProperty, Visibility.Hidden);
		ring.SetValue(UIElement.IsHitTestVisibleProperty, false);
		FrameworkElementFactory root = new FrameworkElementFactory(typeof(Grid));
		root.AppendChild(face);
		root.AppendChild(ring);
		ControlTemplate template = new ControlTemplate(typeof(Button))
		{
			VisualTree = root
		};
		Trigger over = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		over.Setters.Add(new Setter(Border.BackgroundProperty, hover, "face"));
		template.Triggers.Add(over);
		Trigger down = new Trigger
		{
			Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty,
			Value = true
		};
		down.Setters.Add(new Setter(Border.BackgroundProperty, pressed, "face"));
		template.Triggers.Add(down);
		Trigger focused = new Trigger
		{
			Property = UIElement.IsKeyboardFocusedProperty,
			Value = true
		};
		focused.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "ring"));
		template.Triggers.Add(focused);
		Trigger disabled = new Trigger
		{
			Property = UIElement.IsEnabledProperty,
			Value = false
		};
		disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.4));
		template.Triggers.Add(disabled);
		return template;
	}

	private static void AutomationNameOf(DependencyObject element, string name)
	{
		System.Windows.Automation.AutomationProperties.SetName(element, Loc.T(name));
	}

	private static Brush FrozenSheetBrush(Color colour)
	{
		SolidColorBrush brush = new SolidColorBrush(colour);
		brush.Freeze();
		return brush;
	}
}
