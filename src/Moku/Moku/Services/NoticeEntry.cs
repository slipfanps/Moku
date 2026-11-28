using System;

namespace Moku.Services;

public sealed record NoticeEntry(NotificationItem Item, DateTimeOffset At, Action? Action);
