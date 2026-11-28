using System;

namespace Moku.Core.Widgets;

public sealed record CalendarEvent(string Title, DateTimeOffset Start, DateTimeOffset End, bool AllDay, string Link = "");
