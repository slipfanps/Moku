using System;

namespace Moku.Core.Widgets;

public sealed record Reminder(string Id, string Text, DateTimeOffset Due, ReminderRepeat Repeat = ReminderRepeat.None);
