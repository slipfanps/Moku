using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Deck;

public static class DeckCatalog
{
	public const string MicAction = "pc:mic";

	public const string DesktopAction = "pc:desktop";

	public const string LockAction = "sys:lock";

	public const string SleepAction = "sys:sleep";

	public const string RestartAction = "sys:restart";

	public const string ShutdownAction = "sys:shutdown";

	public const string AppPrefix = "app:";

	public const string ChoicePrefix = "choice:";

	public const int MaxApps = 48;

	public const string FullScreenAction = "movie:full";

	public const string MoviePlayAction = "movie:play";

	public const string MediaPlayAction = "media:play-pause";

	public const string MediaNextAction = "media:next";

	public const string MediaPrevAction = "media:prev";

	public const string ScreenshotAction = "game:shot";

	public const string RecordAction = "game:record";

	public const string SnipAction = "work:snip";

	private const ushort Alt = 18;

	private const ushort Ctrl = 17;

	private const ushort Win = 91;

	private const ushort Tab = 9;

	private const ushort Esc = 27;

	private const ushort Space = 32;

	private const ushort Left = 37;

	private const ushort Right = 39;

	private const ushort F4 = 115;

	private const ushort F5 = 116;

	private const ushort B = 66;

	private const ushort C = 67;

	private const ushort G = 71;

	private const ushort V = 86;

	private const ushort Z = 90;

	private const ushort MediaNext = 176;

	private const ushort MediaPrev = 177;

	private const ushort MediaPlay = 179;

	private const ushort VolumeMute = 173;

	private static readonly (DeckAction Action, ushort[]? Keys)[] Entries = new(DeckAction, ushort[])[32]
	{
		(new DeckAction("media:prev", "Previous", "media", "prev"), new ushort[1] { 177 }),
		(new DeckAction("media:play-pause", "Play", "media", "play-pause"), new ushort[1] { 179 }),
		(new DeckAction("media:next", "Next", "media", "next"), new ushort[1] { 176 }),
		(new DeckAction("media:mute", "Mute", "media", "mute"), new ushort[1] { 173 }),
		(new DeckAction("game:bar", "Game Bar", "game", "game"), new ushort[2] { 91, 71 }),
		(new DeckAction("game:shot", "Screenshot", "game", "camera"), null),
		(new DeckAction("game:clip", "Save clip", "game", "clip"), new ushort[3] { 91, 18, 71 }),
		(new DeckAction("game:record", "Record", "game", "record"), null),
		(new DeckAction("game:switch", "Switch", "game", "switch"), new ushort[2] { 18, 9 }),
		(new DeckAction("pc:mic", "Mic", "game", "mic"), null),
		(new DeckAction("present:start", "Start", "present", "play"), new ushort[1] { 116 }),
		(new DeckAction("present:prev", "Back", "present", "left"), new ushort[1] { 37 }),
		(new DeckAction("present:next", "Next slide", "present", "right"), new ushort[1] { 39 }),
		(new DeckAction("present:black", "Black screen", "present", "blank"), new ushort[1] { 66 }),
		(new DeckAction("present:end", "End", "present", "stop"), new ushort[1] { 27 }),
		(new DeckAction("movie:play", "Play", "movie", "play-pause"), new ushort[1] { 32 }),
		(new DeckAction("movie:back", "Back", "movie", "left"), new ushort[1] { 37 }),
		(new DeckAction("movie:forward", "Forward", "movie", "right"), new ushort[1] { 39 }),
		(new DeckAction("movie:mute", "Mute", "movie", "mute"), new ushort[1] { 173 }),
		(new DeckAction("movie:full", "Full screen", "movie", "full"), null),
		(new DeckAction("work:snip", "Snip", "work", "snip"), null),
		(new DeckAction("work:tasks", "All windows", "work", "tasks"), new ushort[2] { 91, 9 }),
		(new DeckAction("work:switch", "Switch", "work", "switch"), new ushort[2] { 18, 9 }),
		(new DeckAction("work:copy", "Copy", "work", "copy"), new ushort[2] { 17, 67 }),
		(new DeckAction("work:paste", "Paste", "work", "paste"), new ushort[2] { 17, 86 }),
		(new DeckAction("work:undo", "Undo", "work", "undo"), new ushort[2] { 17, 90 }),
		(new DeckAction("work:close", "Close window", "work", "close", Confirm: true), new ushort[2] { 18, 115 }),
		(new DeckAction("pc:desktop", "Desktop", "work", "desktop"), null),
		(new DeckAction("sys:lock", "Lock", "sys", "lock"), null),
		(new DeckAction("sys:sleep", "Sleep", "sys", "sleep", Confirm: true), null),
		(new DeckAction("sys:restart", "Restart", "sys", "restart", Confirm: true), null),
		(new DeckAction("sys:shutdown", "Shut down", "sys", "power", Confirm: true), null)
	};

	private static readonly Dictionary<string, ushort[]> KeysById = Entries.Where(((DeckAction Action, ushort[] Keys) e) => e.Keys != null).ToDictionary<(DeckAction, ushort[]), string, ushort[]>(((DeckAction Action, ushort[] Keys) e) => e.Action.Id, ((DeckAction Action, ushort[] Keys) e) => e.Keys, StringComparer.Ordinal);

	public static IReadOnlyList<DeckAction> Fixed { get; }

	public static IReadOnlyList<ushort>? Keys(string id)
	{
		return KeysById.GetValueOrDefault(id);
	}

	static DeckCatalog()
	{
		List<DeckAction> list = new List<DeckAction>();
		list.AddRange(Entries.Select(((DeckAction Action, ushort[] Keys) e) => e.Action));
		Fixed = new _003C_003Ez__ReadOnlyList<DeckAction>(list);
	}
}
