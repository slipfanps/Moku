using System;
using System.Collections.Generic;
using Moku.Core.Integrations;
using Moku.Services;
using SkiaSharp;

namespace Moku.Scene;

public readonly record struct LauncherState(IReadOnlyList<LaunchSlot> Slots, bool Recording, bool RecordingSupported, Func<CaptureKind, IReadOnlyList<CaptureItem>>? Captures = null, Func<string, SKImage?>? Thumbnail = null);
