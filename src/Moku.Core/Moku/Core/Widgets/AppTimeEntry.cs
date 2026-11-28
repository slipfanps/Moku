using System;

namespace Moku.Core.Widgets;

public sealed record AppTimeEntry(string App, TimeSpan Time, bool Game);
