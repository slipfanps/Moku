using System;
using System.Collections.Generic;
using Moku.Core.Widgets;

namespace Moku.Scene;

public readonly record struct RemindersState(IReadOnlyList<Reminder> Items, bool Open, DateTimeOffset Now);
