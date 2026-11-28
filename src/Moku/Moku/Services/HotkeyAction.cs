using System.Collections.Generic;

namespace Moku.Services;

public static class HotkeyAction
{
	public const string ToggleCard = "toggle-card";

	public const string PlayPause = "play-pause";

	public const string Timer = "timer";

	public const string Hide = "hide";

	public const string MicMute = "mic-mute";

	public const string ObsRecord = "obs-record";

	public const string ObsStream = "obs-stream";

	public const string Output = "output";

	public const string PowerMode = "power-mode";

	public const string ColorPick = "color-pick";

	public const string Screenshot = "screenshot";

	public const string ScreenRecord = "screen-record";

	public const string NewReminder = "new-reminder";

	public const string ChatDrawer = "chat-drawer";

	public const string AudioMixer = "audio-mixer";

	public const string Assistant = "assistant";

	public const string LaunchSlot1 = "launch-slot-1";

	public const string LaunchSlot2 = "launch-slot-2";

	public const string LaunchSlot3 = "launch-slot-3";

	public const string LaunchSlot4 = "launch-slot-4";

	public const string LaunchSlot5 = "launch-slot-5";

	public const string LaunchSlot6 = "launch-slot-6";

	public static readonly IReadOnlyList<(string Key, string Label)> All = new global::_003C_003Ez__ReadOnlyArray<(string, string)>(new(string, string)[22]
	{
		("toggle-card", "Open or close the island"),
		("play-pause", "Play / pause"),
		("timer", "Start, pause or resume the timer"),
		("hide", "Hide or show Moku"),
		("mic-mute", "Mute or unmute the microphone"),
		("obs-record", "OBS: start or stop recording"),
		("obs-stream", "OBS: start or stop streaming"),
		("output", "Switch to the next audio output"),
		("power-mode", "Cycle the Windows power mode"),
		("color-pick", "Copy the colour under the cursor"),
		("screenshot", "Screenshot of every monitor, to Pictures and the shelf"),
		("screen-record", "Start or stop recording the screen"),
		("new-reminder", "New reminder"),
		("chat-drawer", "Open or close the stream chat"),
		("audio-mixer", "Open or close the audio mixer"),
		("assistant", "Talk to Moku (press again to cancel)"),
		("launch-slot-1", "Open launcher slot 1"),
		("launch-slot-2", "Open launcher slot 2"),
		("launch-slot-3", "Open launcher slot 3"),
		("launch-slot-4", "Open launcher slot 4"),
		("launch-slot-5", "Open launcher slot 5"),
		("launch-slot-6", "Open launcher slot 6")
	});
}
