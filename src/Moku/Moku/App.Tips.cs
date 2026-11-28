using System;
using System.Collections.Generic;
using System.Linq;
using Moku.Localization;
using Moku.Scene;
using Moku.Services;

namespace Moku;

// Tips instead of a guided tour. Nothing is outlined or dimmed: the first time something happens
// where a hidden gesture helps, the island says one short line in its own notice, once, and never
// again (Settings.SeenTips). This follows macOS's Tips: teach at the moment it matters.
internal sealed partial class App
{
	private bool _tabsTipArmed;

	// Shown this run, until the queued settings edit has saved them.
	private readonly HashSet<string> _tipsShown = new HashSet<string>();

	private void ShowTipOnce(string id, string title, string body, NoticeGlyph glyph)
	{
		IReadOnlyList<string> seen = _settings.SeenTips ?? Array.Empty<string>();
		if (DemoHud != null || seen.Contains(id) || !_tipsShown.Add(id))
		{
			return;
		}
		_settingsEdits.Enqueue((Settings s) => s with
		{
			SeenTips = (s.SeenTips ?? Array.Empty<string>()).Append(id).Distinct().ToArray()
		});
		Log.Write("Tip shown: " + id + ".");
		ShowNotice(title, body, null, _metrics.HudSeconds + 5f, glyph);
	}

	// The first copy after Moku starts keeping the clipboard.
	private void TipAfterCopy()
	{
		if (_settings.ClipboardEnabled)
		{
			ShowTipOnce("clipboard", Loc.T("Copied text is kept"), Loc.T("Open the island and the Clipboard tab to paste it again, even after a restart."), NoticeGlyph.Files);
		}
	}

	// The first file dropped on the island by hand (captures land there quietly).
	private void TipAfterShelfDrop(IReadOnlyList<ShelfItem> added)
	{
		if (added.Count != 0 && !added.All((ShelfItem i) => _quietShelfAdds.Contains(i.Path)))
		{
			ShowTipOnce("shelf", Loc.T("The file waits on the island"), Loc.T("Drag it out into any folder or app when you're ready."), NoticeGlyph.Files);
		}
	}

	// After the card has been opened once and closed again: the wheel switches tabs.
	private void TipAfterFirstOpen(bool anyOpen)
	{
		if ((_settings.SeenTips ?? Array.Empty<string>()).Contains("tabs") || _tipsShown.Contains("tabs") || !_settings.HasSeenWelcome || Moku.Configuration.SettingsWindow.WelcomeOpen)
		{
			return;
		}
		if (anyOpen)
		{
			_tabsTipArmed = true;
		}
		else if (_tabsTipArmed)
		{
			_tabsTipArmed = false;
			ShowTipOnce("tabs", Loc.T("Scroll to switch tabs"), Loc.T("Over the open island, the mouse wheel moves between music, files, the clipboard and the other tabs."), NoticeGlyph.None);
		}
	}
}
