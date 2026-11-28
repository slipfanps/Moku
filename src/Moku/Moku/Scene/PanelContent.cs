using System;
using System.Collections.Generic;
using Moku.Core.Activities;
using Moku.Core.Diagnostics;
using Moku.Core.Integrations;
using Moku.Core.Widgets;
using Moku.Services;
using SkiaSharp;

namespace Moku.Scene;

public readonly record struct PanelContent(IReadOnlyList<ShelfItem> Shelf, bool ShelfDragOver, IReadOnlyList<ClipboardEntry> Clipboard, float ClipboardScroll, string? ClipboardCurrent, string? ClipboardCopied, IReadOnlyList<NoticeEntry> Notices, float NoticesScroll, WebState Web, bool ShelfTabAvailable, bool PhoneTabAvailable, PomodoroTimer Timer, double TimerNow, IReadOnlyList<CalendarEvent> Events, string CalendarStatus, WeatherSnapshot Weather, RemindersState Reminders, StatsSnapshot Stats, IReadOnlyList<WidgetTiles> Widgets, float? Fps, OverlayItem OverlayItems, CallState Call, ObsState Obs, IReadOnlyList<Quote> Ticker, string TickerStatus, IReadOnlyList<Tile> Tiles, PhoneShareState Phone, ControlsState Controls, LauncherState Launcher, IReadOnlyList<DownloadProgress> Downloads, IReadOnlyList<ExportProgress> Exports, PrivacySnapshot Privacy, CameraFrame? CameraFrame, CameraState CameraState, bool CallPreview, string OutputName, string InputName, DevicePickerState Picker, ChatPanelState Chat, AgentsPanelState Agents, Func<string, SKImage?>? ShelfThumbnail = null, float ShelfScroll = 0f, ClipFilter ClipboardFilter = ClipFilter.All, IReadOnlyList<Snippet>? Snippets = null, WidgetExtras Extras = default(WidgetExtras), NoticeEntry? NoticeOpen = null, IReadOnlyList<SensorUse>? PrivacyApps = null, IdleShow Idle = default(IdleShow), DeckPanelState Deck = default(DeckPanelState), ShelfSelection? ShelfSelect = null);
