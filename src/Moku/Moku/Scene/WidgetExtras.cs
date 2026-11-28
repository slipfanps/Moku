using System;
using System.Collections.Generic;
using Moku.Core.Widgets;
using Moku.Services;
using SkiaSharp;

namespace Moku.Scene;

public readonly record struct WidgetExtras(IReadOnlyList<TodoItem>? Todos, ClockCity? City, SKImage? Photo, string PhotoStatus, IReadOnlyList<BluetoothDeviceInfo>? Devices, string Note = "", string CountdownTitle = "", DateOnly? CountdownDate = null, string CalcLine = "", string CalcAnswer = "", RatesSnapshot? Rates = null, IReadOnlyList<SiteStatus>? Sites = null, PingStats? Ping = null, string PingHost = "", AppTimeLog? Screen = null, IReadOnlyList<ClockCity>? Cities = null);
