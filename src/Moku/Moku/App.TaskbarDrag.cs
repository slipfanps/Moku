using System;
using System.Collections.Generic;
using System.Linq;
using Moku.Core.Taskbar;
using Moku.Localization;
using Moku.Platform;
using Moku.Taskbar;
using SkiaSharp;

namespace Moku;

/// <summary>
/// Drag and drop on Moku's own taskbar, as on the Dock: pinned apps are reordered by dragging; a running app dragged
/// across the divider into the pinned apps is pinned where it lands; a pinned app dragged past the divider, or pulled
/// up off the bar, is unpinned (a running one stays among the running apps, one that is not running leaves the bar).
/// Tray icons dragged onto the chevron wait behind it, in the tray flyout, and dragged out of the flyout onto the bar sit
/// on the bar again (see App.TrayFlyout.cs). The drag
/// itself (what lands where, the sliding icons) lives in <see cref="TaskbarHost"/> and <see cref="DockDrag"/>.
/// </summary>
internal sealed partial class App
{
	private void WireBarDrag(TaskbarHost host)
	{
		host.DragItem = BarDragItem;
		host.CanDragTray = BarCanDragTray;
		host.KeysOf = (TaskbarArrangement layout) => TaskbarRenderer.SlotKeys(layout, _barScene);
		host.AppDropped += OnBarAppDropped;
		host.TrayDropped += OnBarTrayDropped;
	}

	// An app can be dragged when it is pinned, or when it runs and could be pinned (Windows says what to start it with).
	private DockEntry? BarDragItem(TaskbarSlot slot)
	{
		TaskbarScene? scene = _barScene;
		if ((object?)scene == null || slot.Kind != TaskbarSlotKind.App || slot.Index < 0 || slot.Index >= scene.Apps.Count)
		{
			return null;
		}
		TaskbarApp app = scene.Apps[slot.Index];
		if (!app.IsPinned && BarLaunchPath(app) == null)
		{
			return null;
		}
		return new DockEntry(-1, app.IsPinned, app.IsRunning, FirstWindowOrder(app));
	}

	private string? BarLaunchPath(TaskbarApp app)
	{
		return app.LaunchPath ?? _shellBridge?.State.Running.GetValueOrDefault(app.AppKey)?.LaunchPath;
	}

	// Where the app's first window sits among all of them: the running apps after the divider keep that order.
	private int FirstWindowOrder(TaskbarApp app)
	{
		if (app.Windows.Count == 0)
		{
			return int.MaxValue;
		}
		IReadOnlyList<TaskWindow> windows = _shellBridge?.State.Windows ?? Array.Empty<TaskWindow>();
		nint handle = app.Windows[0].Handle;
		for (int i = 0; i < windows.Count; i++)
		{
			if (windows[i].Handle == handle)
			{
				return i;
			}
		}
		return int.MaxValue - 1;
	}

	private void OnBarAppDropped(TaskbarSlot slot, DockDrop drop)
	{
		TaskbarScene? scene = _barScene;
		if ((object?)scene == null || slot.Index < 0 || slot.Index >= scene.Apps.Count)
		{
			return;
		}
		TaskbarApp app = scene.Apps[slot.Index];
		string[] pinned = (from a in scene.Apps
			where a.IsPinned
			select a.AppKey).ToArray();
		IReadOnlyList<string> order = DockDrag.PinnedOrder(pinned, app.AppKey, drop);
		switch (drop.Kind)
		{
		case DockDropKind.Move:
			Log.Write($"Taskbar: pin {app.Name} dragged to place {drop.Index + 1}");
			EditBarPins((IReadOnlyList<TaskbarPin> pins) => PinOrder.Follow(pins, TaskbarPins.KeyOf, order));
			break;
		case DockDropKind.Pin:
		{
			string? launch = BarLaunchPath(app);
			if (launch == null)
			{
				return;
			}
			string key = app.AppKey;
			string name = app.Name;
			Log.Write($"Taskbar: {name} dragged among the pins, pinned at place {drop.Index + 1}");
			EditBarPins(delegate(IReadOnlyList<TaskbarPin> pins)
			{
				List<TaskbarPin> list = pins.ToList();
				list.Add(new TaskbarPin(launch, name, key));
				return PinOrder.Follow(list, TaskbarPins.KeyOf, order);
			});
			break;
		}
		case DockDropKind.Unpin:
		case DockDropKind.Remove:
			if (!app.IsPinned)
			{
				return;
			}
			Log.Write($"Taskbar: {app.Name} dragged off the pins" + ((drop.Kind == DockDropKind.Remove) ? ", and off the bar" : ", stays with the running apps"));
			TogglePin(app, BarLaunchPath(app));
			break;
		default:
			return;
		}
		GiveFocusBack();
	}

	// A tray icon can cross the "•••" when there is one and Moku knows the icon's program to remember the choice by.
	private bool BarCanDragTray(TaskbarSlot slot)
	{
		TaskbarScene? scene = _barScene;
		if ((object?)scene == null || scene.AllTray || slot.Kind != TaskbarSlotKind.Tray || slot.Index < 0 || slot.Index >= scene.Tray.Count)
		{
			return false;
		}
		return scene.Tray[slot.Index].Key.Length > 0;
	}

	private void OnBarTrayDropped(TaskbarSlot slot, bool show)
	{
		TaskbarScene? scene = _barScene;
		if ((object?)scene == null)
		{
			return;
		}
		SetTrayShown(scene, slot.Index, show);
		GiveFocusBack();
	}

	// A tray icon shown (dragged out of the flyout onto the bar or the top capsule) or hidden (dragged onto the chevron).
	private void SetTrayShown(TaskbarScene scene, int index, bool show)
	{
		if (index < 0 || index >= scene.Tray.Count)
		{
			return;
		}
		TrayIconState icon = scene.Tray[index];
		if (icon.Key.Length == 0)
		{
			return;
		}
		List<string> onBar = (from i in TaskbarRenderer.TrayOnBar(scene)
			select scene.Tray[i].Key into k
			where k.Length > 0
			select k).ToList();
		IReadOnlyList<string> chosen = TrayChoice.Choose(onBar, icon.Key, show);
		Log.Write("Taskbar: tray icon " + icon.Key + (show ? " dragged out of the flyout" : " dragged behind the chevron"));
		_settingsEdits.Enqueue((Settings s) => s with
		{
			TaskbarTrayShown = chosen
		});
		Wake();
	}

	// Once the user has arranged the tray, exactly the icons kept on the bar show there; until then, Windows' choice.
	private static IReadOnlyList<TrayIconState> ChosenTray(IReadOnlyList<TrayIconState> tray, IReadOnlyList<string>? chosen)
	{
		if (chosen == null)
		{
			return tray;
		}
		return tray.Select((TrayIconState t) => t with
		{
			Shown = TrayChoice.Shown(chosen, t.Key)
		}).ToList();
	}

	// The chevron by the tray (on the bar or in the top capsule): right-clicked, it opens or closes the flyout, and hands
	// the choice of icons back to Windows.
	private bool TrayMoreMenu(TaskbarSlot slot, bool fromCapsule = false)
	{
		if (slot.Kind != TaskbarSlotKind.TrayMore)
		{
			return false;
		}
		bool chosen = _settings.TaskbarTrayShown != null;
		List<TrayMenuItem> items = new List<TrayMenuItem>
		{
			new TrayMenuItem(1, _barTrayExpanded ? Loc.T("Hide the extra icons") : Loc.T("Show hidden icons")),
			new TrayMenuItem(2, Loc.T("Reset hidden icons"), Checked: false, chosen),
			TrayMenuItem.Separator,
			new TrayMenuItem(4, Loc.T("Task Manager")),
			new TrayMenuItem(5, Loc.T("Taskbar settings…"))
		};
		switch (ShowBarMenu(items))
		{
		case 1:
			if (fromCapsule)
			{
				ToggleTrayFlyout(FlyoutFrom.Capsule, _capsule?.SlotOnScreenOf(TaskbarSlotKind.TrayMore) ?? default(SKRectI));
			}
			else
			{
				ToggleTrayFlyout(FlyoutFrom.TrayMore, _bar?.SlotOnScreenOf(TaskbarSlotKind.TrayMore) ?? default(SKRectI));
			}
			break;
		case 2:
			Log.Write("Taskbar: tray icons follow Windows' choice again");
			_settingsEdits.Enqueue((Settings s) => s with
			{
				TaskbarTrayShown = null
			});
			Wake();
			break;
		case 4:
			ShellBridge.Launch("taskmgr.exe");
			break;
		case 5:
			OpenSettingsAt("Taskbar", "Moku taskbar");
			break;
		}
		return true;
	}

	// What the chevron by the tray and the dock's "•••" say under the pointer; nothing while their flyout is open, as it
	// covers the place the label would take.
	private static string? TrayMoreLabel(TaskbarScene scene)
	{
		if (scene.TrayExpanded)
		{
			return null;
		}
		return Loc.T("Show hidden icons") + " · " + Loc.T("drag an icon here to hide it");
	}

	private static string? ClusterLabel(TaskbarScene scene)
	{
		if (scene.ClusterOpen)
		{
			return null;
		}
		return Loc.T("Show more") + " · " + Loc.T("tray, quick settings, clock");
	}
}
