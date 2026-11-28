using System;
using System.Collections.Generic;
using Moku.Core.Taskbar;
using SkiaSharp;

namespace Moku.Taskbar;

public sealed record TaskbarScene(IReadOnlyList<TaskbarApp> Apps, IReadOnlyDictionary<string, SKImage> AppIcons, IReadOnlyList<TrayIconState> Tray, bool TrayExpanded, QuickStatus Quick, TaskbarExtras Extras, DateTime Now, Func<string, bool> IconLoading)
{
	public BarStyle Style { get; init; }

	// The flyout is open from the dock's "•••" (or Minimal's clock), which then shows as pressed. TrayExpanded is the
	// same for the chevron by the tray. Nothing unfolds on the bar itself any more: the hidden icons open in the flyout.
	public bool ClusterOpen { get; init; }

	// The tray, the quick settings and the clock sit in the top-right capsule (Settings.TrayPlacement "top"), so the bar
	// leaves them out: the Dock styles become a pure app dock.
	public bool TrayOnTop { get; init; }

	// Every tray icon sits on the bar: no cap, nothing behind the "•••".
	public bool AllTray { get; init; }

	// The user has arranged the tray by dragging: the icons marked Shown are exactly those on the bar, with no cap.
	public bool TrayChosen { get; init; }
}
