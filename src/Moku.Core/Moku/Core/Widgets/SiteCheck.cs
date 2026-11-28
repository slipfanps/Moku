using System;

namespace Moku.Core.Widgets;

public sealed record SiteCheck(bool Up, int? Status, double? Milliseconds, DateTimeOffset At);
