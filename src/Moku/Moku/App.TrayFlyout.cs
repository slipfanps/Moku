using System;
using System.Collections.Generic;
using System.Linq;
using Moku.Core.Motion;
using Moku.Core.Taskbar;
using Moku.Platform;
using Moku.Scene;
using Moku.Taskbar;
using SkiaSharp;

namespace Moku;

/// <summary>
/// The tray's flyout and the optional top-right status capsule, beside Moku's own taskbar. Nothing unfolds on the bar
/// any more: the bar's chevron (Grouped), its "•••" (the Dock styles) and Minimal's clock open a small flyout above
/// them with the hidden tray icons, and for the Dock styles and Minimal the quick settings and the clock too. With
/// Settings.TrayPlacement "top" the tray, the quick settings and the clock move to a capsule at the top-right corner
/// of the main screen, level with the island, and its chevron opens the same flyout below it. The windows themselves
/// are <see cref="TrayFlyout"/> and <see cref="StatusCapsule"/>; the drag rules come from <see cref="TrayChoice"/>.
/// </summary>
internal sealed partial class App
{
	private enum FlyoutFrom
	{
		None,
		TrayMore,
		Cluster,
		Clock,
		Capsule
	}

	private TrayFlyout? _trayFlyout;

	private FlyoutFrom _flyoutFrom;

	private TaskbarScene? _flyoutScene;

	private StatusCapsule? _capsule;

	private TaskbarScene? _capsuleScene;

	private readonly CapsuleReveal _capsuleReveal = new CapsuleReveal();

	private (Settings Settings, RECT Monitor, bool IslandAtTop, RECT Island) _capsuleBandKey;

	private (int Top, int Height, float Scale, int Right, float Radius) _capsuleBand;

	private bool TrayExtrasAnimating => (_trayFlyout?.Animating ?? false) || (_capsule?.Animating ?? false);

	private bool FlyoutReduceMotion
	{
		get
		{
			if (_profile.StillDecor)
			{
				return true;
			}
			if (_hosts.Count > 0)
			{
				return Primary.Model.ReduceMotion;
			}
			return false;
		}
	}

	private void ToggleTrayFlyout(FlyoutFrom from, SKRectI anchor)
	{
		TrayFlyout? flyout = _trayFlyout;
		if (flyout != null && flyout.IsOpen && _flyoutFrom == from)
		{
			CloseTrayFlyout();
			return;
		}
		OpenTrayFlyout(from, anchor);
	}

	private void OpenTrayFlyout(FlyoutFrom from, SKRectI anchor)
	{
		TaskbarScene? scene = _barScene;
		TaskbarHost? bar = _bar;
		if ((object?)scene == null || bar == null || anchor.Width <= 0)
		{
			return;
		}
		TrayFlyoutContent content = FlyoutContent(scene, from);
		if (content.Items.Count == 0 && !content.Status)
		{
			return;
		}
		StatusCapsule? capsule = (from == FlyoutFrom.Capsule) ? _capsule : null;
		if (from == FlyoutFrom.Capsule && capsule == null)
		{
			return;
		}
		TrayFlyout flyout = _trayFlyout ?? (_trayFlyout = CreateTrayFlyout());
		flyout.Renderer.Theme = bar.Renderer.Theme;
		flyout.Renderer.FlatGlass = _flatMix;
		// Hung from the floating Dock, the flyout wears its dark glass rather than the look's tint.
		flyout.Renderer.Surface = (from != FlyoutFrom.Capsule && scene.Style == BarStyle.MacOS) ? TaskbarRenderer.MacFill : null;
		_flyoutFrom = from;
		_flyoutScene = scene;
		_barTrayExpanded = from == FlyoutFrom.TrayMore || from == FlyoutFrom.Capsule;
		_barClusterOpen = from == FlyoutFrom.Cluster || from == FlyoutFrom.Clock;
		flyout.DropTarget = FlyoutDropTarget(from);
		if (capsule != null)
		{
			flyout.Open(capsule.Monitor, capsule.Scale, anchor, FlyoutSide.Below, content, FlyoutReduceMotion);
		}
		else
		{
			flyout.Open(bar.Monitor, bar.Scale, anchor, FlyoutSide.Above, content, FlyoutReduceMotion);
		}
		if (_capsule != null)
		{
			_capsule.NeedsRedraw = true;
		}
		Wake();
	}

	private void CloseTrayFlyout(bool animate = true)
	{
		bool wasOpen = _trayFlyout?.IsOpen ?? false;
		if (!wasOpen && _flyoutFrom == FlyoutFrom.None)
		{
			return;
		}
		_trayFlyout?.Close(animate);
		_flyoutFrom = FlyoutFrom.None;
		_barTrayExpanded = false;
		_barClusterOpen = false;
		if (_capsule != null)
		{
			_capsule.NeedsRedraw = true;
		}
		Wake();
	}

	// What the flyout holds: for the chevron and the capsule, the icons behind them; for the dock's "•••" and Minimal's
	// clock, whose bars keep no tray at all, every tray icon (those kept out first), then the quick settings and the
	// clock (Minimal's bar already shows the time, so there the row shows only the date).
	private static TrayFlyoutContent FlyoutContent(TaskbarScene scene, FlyoutFrom from)
	{
		var (shown, behind) = TaskbarRenderer.TraySplit(scene);
		switch (from)
		{
		case FlyoutFrom.Cluster:
			return new TrayFlyoutContent(scene, shown.Concat(behind).ToList(), Status: true, StatusTime: true);
		case FlyoutFrom.Clock:
			return new TrayFlyoutContent(scene, shown.Concat(behind).ToList(), Status: true, StatusTime: false);
		default:
			return new TrayFlyoutContent(scene, behind, Status: false, StatusTime: false);
		}
	}

	// Where an icon dragged out of the flyout can be let go to show it: the bar by the chevron, or the capsule. The dock
	// styles and Minimal keep no tray on the bar, so there it has nowhere to go.
	private SKRectI FlyoutDropTarget(FlyoutFrom from)
	{
		return from switch
		{
			FlyoutFrom.TrayMore => _bar?.BodyOnScreen ?? default(SKRectI),
			FlyoutFrom.Capsule => _capsule?.BodyOnScreen ?? default(SKRectI),
			_ => default(SKRectI),
		};
	}

	private SKRectI? FlyoutAnchor(FlyoutFrom from)
	{
		return from switch
		{
			FlyoutFrom.TrayMore => _bar?.SlotOnScreenOf(TaskbarSlotKind.TrayMore),
			FlyoutFrom.Cluster => _bar?.SlotOnScreenOf(TaskbarSlotKind.Cluster),
			FlyoutFrom.Clock => _bar?.SlotOnScreenOf(TaskbarSlotKind.Clock),
			FlyoutFrom.Capsule => _capsule?.SlotOnScreenOf(TaskbarSlotKind.TrayMore),
			_ => null,
		};
	}

	// Whether the bar still has the button the flyout hangs from (the style or the placement may have changed).
	private static bool FlyoutStillFits(TaskbarScene scene, FlyoutFrom from)
	{
		return from switch
		{
			FlyoutFrom.TrayMore => !scene.TrayOnTop && scene.Style == BarStyle.Grouped,
			FlyoutFrom.Cluster => !scene.TrayOnTop && (scene.Style == BarStyle.Dock || scene.Style == BarStyle.MacOS),
			FlyoutFrom.Clock => !scene.TrayOnTop && scene.Style == BarStyle.Minimal,
			FlyoutFrom.Capsule => scene.TrayOnTop,
			_ => false,
		};
	}

	private TrayFlyout CreateTrayFlyout()
	{
		TrayFlyout flyout = new TrayFlyout();
		flyout.IconPressed += OnFlyoutIconPressed;
		flyout.StatusPressed += OnFlyoutStatusPressed;
		flyout.IconDropped += OnFlyoutIconDropped;
		flyout.Dismissed += delegate
		{
			CloseTrayFlyout();
		};
		flyout.CanDrag = delegate(int tray)
		{
			TaskbarScene? scene = _flyoutScene;
			if ((object?)scene == null || scene.AllTray || tray < 0 || tray >= scene.Tray.Count)
			{
				return false;
			}
			return scene.Tray[tray].Key.Length > 0;
		};
		flyout.LabelFor = FlyoutLabel;
		return flyout;
	}

	private static string? FlyoutLabel(TrayFlyoutContent content, FlyoutHit hit)
	{
		TaskbarScene scene = content.Scene;
		switch (hit.Part)
		{
		case FlyoutPart.Icon:
			if (hit.Index >= 0 && hit.Index < content.Items.Count)
			{
				int tray = content.Items[hit.Index];
				if (tray >= 0 && tray < scene.Tray.Count)
				{
					return OneLine(scene.Tray[tray].Title);
				}
			}
			return null;
		case FlyoutPart.Quick:
			return QuickLabel(scene.Quick);
		case FlyoutPart.Clock:
			return TaskbarRenderer.DateLabel(scene.Now);
		default:
			return null;
		}
	}

	// A click on an icon in the flyout reaches its program exactly as one on the bar does (its own menu included);
	// once it is let go, the flyout has done its job.
	private void OnFlyoutIconPressed(int tray, TaskbarButton button, bool down, SKRectI cell)
	{
		TaskbarScene? scene = _flyoutScene;
		if ((object?)scene == null || tray < 0 || tray >= scene.Tray.Count)
		{
			return;
		}
		TrayPress(scene, tray, new TaskbarPress(new TaskbarSlot(TaskbarSlotKind.Tray, TrayFlyoutLayout.Cell, tray), button, down, cell));
		if (!down)
		{
			CloseTrayFlyout();
		}
	}

	private void OnFlyoutStatusPressed(FlyoutPart part)
	{
		CloseTrayFlyout();
		switch (part)
		{
		case FlyoutPart.Quick:
			ShellKeys.Press(91, 65);
			break;
		case FlyoutPart.Clock:
			ShellKeys.Press(91, 78);
			break;
		}
	}

	private void OnFlyoutIconDropped(int tray)
	{
		TaskbarScene? scene = _flyoutScene;
		if ((object?)scene != null)
		{
			SetTrayShown(scene, tray, show: true);
		}
		CloseTrayFlyout();
	}

	// Once a loop pass, after the bar: the capsule follows the placement and the island, the flyout its button.
	private void SyncTrayExtras(double seconds, bool checkTop, bool gameInFront, ref bool near)
	{
		TaskbarHost? bar = _bar;
		TaskbarScene? scene = _barScene;
		if (bar == null || (object?)scene == null)
		{
			return;
		}
		SyncCapsule(bar, scene, seconds, checkTop, gameInFront, ref near);
		SyncFlyout(bar, scene, seconds, gameInFront, ref near);
	}

	private void SyncFlyout(TaskbarHost bar, TaskbarScene scene, double seconds, bool gameInFront, ref bool near)
	{
		TrayFlyout? flyout = _trayFlyout;
		if (flyout == null)
		{
			return;
		}
		flyout.Renderer.Theme = bar.Renderer.Theme;
		if (flyout.Renderer.FlatGlass != _flatMix)
		{
			flyout.Renderer.FlatGlass = _flatMix;
			flyout.NeedsRedraw = true;
		}
		flyout.SyncInterval = FlyoutSyncInterval(bar.RefreshHz, flyout.IsOpen);
		if (!flyout.IsOpen)
		{
			if (_flyoutFrom != FlyoutFrom.None)
			{
				CloseTrayFlyout(animate: false);
			}
			return;
		}
		// The bar stepping aside for a game, or losing the button the flyout hangs from: the flyout goes at once.
		if (gameInFront || bar.Hidden || !FlyoutStillFits(scene, _flyoutFrom) || (_flyoutFrom == FlyoutFrom.Capsule && (_capsule == null || _capsule.Hidden)))
		{
			CloseTrayFlyout(animate: false);
			return;
		}
		if (!object.ReferenceEquals(scene, _flyoutScene))
		{
			_flyoutScene = scene;
			TrayFlyoutContent content = FlyoutContent(scene, _flyoutFrom);
			if (content.Items.Count == 0 && !content.Status)
			{
				CloseTrayFlyout();
				return;
			}
			flyout.Update(content);
		}
		SKRectI? anchor = FlyoutAnchor(_flyoutFrom);
		if (anchor.HasValue)
		{
			flyout.MoveAnchor(anchor.Value);
		}
		flyout.DropTarget = FlyoutDropTarget(_flyoutFrom);
		flyout.Poll(seconds);
		// Polled briskly while open, so a click elsewhere or Esc closes it at once.
		near = true;
	}

	private void SyncCapsule(TaskbarHost bar, TaskbarScene scene, double seconds, bool checkTop, bool gameInFront, ref bool near)
	{
		if (!scene.TrayOnTop)
		{
			DisposeCapsule();
			return;
		}
		StatusCapsule capsule = _capsule ?? (_capsule = CreateCapsule());
		capsule.Renderer.Theme = bar.Renderer.Theme;
		if (capsule.Renderer.FlatGlass != _flatMix)
		{
			capsule.Renderer.FlatGlass = _flatMix;
			capsule.NeedsRedraw = true;
		}
		if (!object.ReferenceEquals(scene, _capsuleScene))
		{
			_capsuleScene = scene;
			capsule.SetLayout(capsule.Renderer.CapsuleLayout(scene));
		}
		var (top, height, scale, right, radius) = CapsuleBand(bar.Monitor);
		capsule.Place(bar.Monitor, scale, top, height, right, radius);
		if (checkTop && capsule.CheckDevice())
		{
			capsule.NeedsRedraw = true;
		}
		capsule.SetGameInFront(gameInFront);
		// One rule for both: the capsule shows exactly while the island shows its pill (its own Occlusion-driven slim,
		// hidden-until-hover and hidden-window state), and comes back when the island does, hover at the top included.
		// Shown with the island as it is hovered, the capsule then stays while the pointer heads from the island to it along
		// the top band, is over it, or its flyout is open (CapsuleReveal); its own corner never reveals it.
		IslandHost? island = CapsuleIsland(bar.Monitor);
		IslandMode mode = island?.Model.Mode ?? IslandMode.Idle;
		bool windowHidden = island?.WindowHidden ?? false;
		bool islandShows = island == null || StatusCapsule.ShowsWithIsland(mode, windowHidden);
		bool holds = StatusCapsule.HoldsAfterIslandHover(mode, windowHidden);
		Win32.GetCursorPos(out POINT cursor);
		SKRectI body = capsule.BodyOnScreen;
		float islandRight = (island != null) ? (float)island.IslandScreenRect().Right : (float)body.Left;
		bool flyoutOpen = _flyoutFrom == FlyoutFrom.Capsule && (_trayFlyout?.IsOpen ?? false);
		bool shown = _capsuleReveal.Update(seconds, islandShows, holds, cursor.X, cursor.Y, islandRight, new StageRect(body.Left, body.Top, body.Right, body.Bottom), CapsuleReveal.BandBelowDip * scale, flyoutOpen);
		capsule.SetIslandShown(shown, islandShows ? "with the island" : (shown ? "heading to it from the island" : "with the island"));
		// Watched briskly while it is held, so the heading and the 400 ms leave are kept.
		near |= shown && !islandShows;
		capsule.SetGlass(BarGlassWanted, GlassFramesPerSecond);
		capsule.SyncInterval = FlyoutSyncInterval(capsule.RefreshHz, shown || flyoutOpen);
		near |= capsule.Poll(seconds, checkTop);
	}

	private StatusCapsule CreateCapsule()
	{
		StatusCapsule capsule = new StatusCapsule();
		capsule.Pressed += OnCapsulePressed;
		capsule.TrayDropped += OnBarTrayDropped;
		capsule.CanDragTray = BarCanDragTray;
		_capsuleScene = null;
		Log.Write("Taskbar: the tray, quick settings and clock sit in the top-right capsule");
		return capsule;
	}

	// The capsule's band: the island's scale (the screen's and the island's own size), level with the island's resting
	// pill when the island sits at the top, a margin in from the right edge (or left of an island resting in that corner),
	// rounded as the island's pill is.
	// The island the capsule goes by: the one on the main screen when there is one (all screens), otherwise the island.
	private IslandHost? CapsuleIsland(MONITORINFO monitor)
	{
		foreach (IslandHost host in _hosts)
		{
			if (SameRect(host.Monitor.rcMonitor, monitor.rcMonitor))
			{
				return host;
			}
		}
		if (_hosts.Count <= 0)
		{
			return null;
		}
		return Primary;
	}

	private (int Top, int Height, float Scale, int Right, float Radius) CapsuleBand(MONITORINFO monitor)
	{
		Settings s = _settings;
		IslandHost? island = CapsuleIsland(monitor);
		bool atTop = island != null && !island.OnSide;
		RECT islandRect = (atTop && island != null) ? island.IslandScreenRect() : default(RECT);
		var was = _capsuleBandKey;
		if (object.ReferenceEquals(s, was.Settings) && atTop == was.IslandAtTop && SameRect(monitor.rcMonitor, was.Monitor) && SameRect(islandRect, was.Island))
		{
			return _capsuleBand;
		}
		_capsuleBandKey = (s, monitor.rcMonitor, atTop, islandRect);
		float scale = (float)Win32.DpiForMonitor(in monitor) / 96f * (float)Math.Clamp(s.Size, 70, 150) / 100f;
		var (bandTop, bandHeight) = StatusCapsuleLayout.Band(atTop, s.Shape == IslandShape.Notch, s.TopGapDip, _metrics.IdleHeight, _metrics.TopOffset);
		int top = monitor.rcMonitor.Top + (int)MathF.Round(bandTop * scale);
		int height = (int)MathF.Round(bandHeight * scale);
		float islandLeft = float.MaxValue;
		if (atTop && island != null && s.Position == IslandPosition.Right && island.Monitor.rcMonitor.Left == monitor.rcMonitor.Left && island.Monitor.rcMonitor.Top == monitor.rcMonitor.Top)
		{
			islandLeft = islandRect.Left;
		}
		StageRect at = StatusCapsuleLayout.Place(monitor.rcMonitor.Right, top, 0f, height, MathF.Round(StatusCapsuleLayout.Margin * scale), islandLeft);
		float radius = Corners.Radius(bandHeight, 0f, _metrics.ExpandedRadius, locked: false, Corners.FromPercent(s.CornerRoundness));
		return _capsuleBand = (top, height, scale, (int)MathF.Round(at.Right), radius);
	}

	private static bool SameRect(RECT a, RECT b)
	{
		if (a.Left == b.Left && a.Top == b.Top && a.Right == b.Right)
		{
			return a.Bottom == b.Bottom;
		}
		return false;
	}

	private void OnCapsulePressed(TaskbarPress press)
	{
		TaskbarScene? scene = _barScene;
		if ((object?)scene == null)
		{
			return;
		}
		TaskbarSlot slot = press.Slot;
		if (slot.Kind == TaskbarSlotKind.Tray)
		{
			if (!press.Down)
			{
				CloseTrayFlyout();
			}
			TrayPress(scene, slot.Index, press);
			return;
		}
		if (press.Down)
		{
			return;
		}
		if (press.Button == TaskbarButton.Right)
		{
			if (!TrayMoreMenu(slot, fromCapsule: true))
			{
				BarMenu(scene, slot);
			}
			return;
		}
		switch (slot.Kind)
		{
		case TaskbarSlotKind.TrayMore:
			ToggleTrayFlyout(FlyoutFrom.Capsule, press.SlotOnScreen);
			break;
		case TaskbarSlotKind.Quick:
			CloseTrayFlyout();
			ShellKeys.Press(91, 65);
			break;
		case TaskbarSlotKind.Clock:
			CloseTrayFlyout();
			ShellKeys.Press(91, 78);
			break;
		}
	}

	private int _trayExtrasFailures;

	// A failing flyout or capsule frame is logged and skipped; it does not count against the bar.
	private bool RenderTrayExtrasGuarded()
	{
		try
		{
			bool drawn = RenderTrayExtras();
			_trayExtrasFailures = 0;
			return drawn;
		}
		catch (Exception ex)
		{
			if (++_trayExtrasFailures == 1 || _trayExtrasFailures % 50 == 0)
			{
				Log.Write($"Taskbar: tray flyout or capsule frame failed ({_trayExtrasFailures} in a row): {ex}");
			}
			return false;
		}
	}

	private bool RenderTrayExtras()
	{
		bool drawn = false;
		StatusCapsule? capsule = _capsule;
		TaskbarScene? scene = _barScene;
		if (capsule != null && (object?)scene != null && (capsule.NeedsRedraw || capsule.Animating))
		{
			TaskbarSlot? slot = capsule.LabelSlot;
			string? label = slot.HasValue ? BarLabel(slot.GetValueOrDefault(), scene) : null;
			drawn |= capsule.Render(scene, label);
		}
		TrayFlyout? flyout = _trayFlyout;
		if (flyout != null && (flyout.NeedsRedraw || flyout.Animating))
		{
			drawn |= flyout.Render();
		}
		return drawn;
	}

	private void PurgeTrayExtrasCaches()
	{
		_capsule?.PurgeCaches();
		_trayFlyout?.PurgeCaches();
	}

	private void DisposeCapsule()
	{
		if (_capsule == null)
		{
			return;
		}
		if (_flyoutFrom == FlyoutFrom.Capsule)
		{
			CloseTrayFlyout(animate: false);
		}
		_capsule.Dispose();
		_capsule = null;
		_capsuleScene = null;
		_capsuleReveal.Reset();
		_capsuleBandKey = default;
	}

	private void DisposeTrayExtras()
	{
		DisposeCapsule();
		_trayFlyout?.Dispose();
		_trayFlyout = null;
		_flyoutFrom = FlyoutFrom.None;
		_flyoutScene = null;
		_barTrayExpanded = false;
		_barClusterOpen = false;
	}
}
