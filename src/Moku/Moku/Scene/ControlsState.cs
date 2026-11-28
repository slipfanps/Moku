using System;
using System.Collections.Generic;
using Moku.Core.Media;
using Moku.Core.Widgets;
using Moku.Services;
using SkiaSharp;

namespace Moku.Scene;

public readonly record struct AudioMixerState(
	bool Open,
	IReadOnlyList<AudioMixerEntry> Entries,
	float ScrollOffset = 0f,
	string? DraggingKey = null)
{
	public static readonly AudioMixerState Closed = new AudioMixerState(false, Array.Empty<AudioMixerEntry>(), 0f, null);
}

public readonly record struct ControlsState(BrightnessSnapshot Brightness, VolumeSnapshot Volume, bool NightLight, bool NightLightAvailable, bool Bluetooth, bool BluetoothAvailable, bool WiFi, bool WiFiAvailable, bool FocusAssist, bool FocusAssistAvailable, PowerSnapshot Power, string PowerMode, string BatteryDetail, IReadOnlyList<ControlTile>? Tiles = null, string OutputName = "", string InputName = "", MicSnapshot Mic = default(MicSnapshot), AudioMixerState Mixer = default(AudioMixerState), Func<string, SKImage?>? MixerIcon = null);
