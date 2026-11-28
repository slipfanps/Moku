using System;
using System.Collections.Generic;
using Moku.Services;

namespace Moku.Scene;

public readonly record struct DevicePickerState(DevicePickerKind Kind, IReadOnlyList<AudioOutput> Devices)
{
	public static readonly DevicePickerState Closed = new DevicePickerState(DevicePickerKind.None, Array.Empty<AudioOutput>());
}
