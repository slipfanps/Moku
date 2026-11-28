using System;
using System.Runtime.CompilerServices;

namespace Moku.Scene;

public sealed record IslandMetrics
{
	public float TopOffset { get; init; } = 6f;

	public float NotchFlare { get; init; } = 10f;

	public float StagePadding { get; init; } = 28f;

	public float IdleWidth { get; init; } = 128f;

	public float IdleHeight { get; init; } = 32f;

	public float CompactWidth { get; init; } = 212f;

	public float CompactHeight { get; init; } = 36f;

	public float CompactTitleWidth { get; init; } = 280f;

	public float HudWidth { get; init; } = 236f;

	public float HudHeight { get; init; } = 36f;

	public float HudSeconds { get; init; } = 1.4f;

	public float BatteryHudSeconds { get; init; } = 2.5f;

	public float NotificationWidth { get; init; } = 380f;

	public float NotificationHeight { get; init; } = 72f;

	public float NotificationSeconds { get; init; } = 5f;

	public float ReminderCardWidth { get; init; } = 480f;

	public float ReminderCardHeight { get; init; } = 88f;

	public float WelcomeSeconds { get; init; } = 10f;

	public float TrialCardWidth { get; init; } = 380f;

	public float TrialCardHeight { get; init; } = 112f;

	public float TrialPillWidth { get; init; } = 150f;

	public float SlimWidth { get; init; } = 96f;

	public float SlimHeight { get; init; } = 5f;

	public float ExpandedWidth { get; init; } = 460f;

	public float ExpandedHeight { get; init; } = 150f;

	public float ExpandedRadius { get; init; } = 36f;

	public float MusicHeight { get; init; } = 166f;

	public float ShelfHeight { get; init; } = 156f;

	public float ShelfRowStep { get; init; } = 96f;

	public int ShelfBaseRows { get; init; } = 1;

	public int ShelfMaxRows { get; init; } = 1;

	public float ShelfMaxHeight => ShelfHeight + (float)(ShelfMaxRows - ShelfBaseRows) * ShelfRowStep;

	public float ClipboardHeight { get; init; } = 196f;

	public float WidgetsHeight { get; init; } = 192f;

	public float WidgetsOneRowHeight { get; init; } = 112f;

	public float TilesHeight { get; init; } = 196f;

	public float ControlsHeight { get; init; } = 244f;

	public float LauncherHeight { get; init; } = 160f;

	public float CapturesHeight { get; init; } = 268f;

	public float NotificationsHeight { get; init; } = 232f;

	public float WebHeight { get; init; } = 232f;

	public float PhoneShareHeight { get; init; } = 210f;

	public float CallHeight { get; init; } = 176f;

	public float MaxExpandedHeight => MathF.Max(MathF.Max(MathF.Max(MathF.Max(ExpandedHeight, MusicHeight), ShelfMaxHeight), MathF.Max(MathF.Max(MathF.Max(PhoneShareHeight, DeckHeight), TilesHeight), MathF.Max(ControlsHeight, MathF.Max(LauncherHeight, MathF.Max(NotificationsHeight, WebHeight))))), MathF.Max(MathF.Max(ClipboardHeight, WidgetsHeight + TickerStripHeight), MathF.Max(CallHeight, CapturesHeight)));

	public float TabsTop { get; init; } = 7f;

	public float TabSize { get; init; } = 16f;

	public float TabSpacing { get; init; } = 22f;

	public float TimerPillWidth { get; init; } = 150f;

	public float ActivityPillWidth { get; init; } = 186f;

	public float DownloadPillWidth { get; init; } = 290f;

	public float RecordingPillWidth { get; init; } = 250f;

	public float AgentPillWidth { get; init; } = 290f;

	public float AgentsHeight { get; init; } = 220f;

	public float DeckHeight { get; init; } = 216f;

	public float TickerStripHeight { get; init; } = 30f;

	public float PrivacyDotRadius { get; init; } = 3.5f;

	public float OverlayWidth { get; init; } = 440f;

	public float OverlayHeight { get; init; } = 24f;

	public float CompactArtSize { get; init; } = 24f;

	public float CompactArtInset { get; init; } = 6f;

	public float CompactArtRadius { get; init; } = 6f;

	public float ExpandedArtSize { get; init; } = 74f;

	public float ExpandedArtInset { get; init; } = 22f;

	public float ExpandedArtTop { get; init; } = 32f;

	public float ExpandedArtRadius { get; init; } = 14f;

	public float TitleSize { get; init; } = 16f;

	public float SubtitleSize { get; init; } = 14f;

	public float ClockSize { get; init; } = 12f;

	public float OverlayRestSlackDip { get; init; } = 6f;

	public float SlimHoverHeight { get; init; } = 9f;

	public float SideIdleWidth { get; init; } = 32f;

	public float SideIdleHeight { get; init; } = 112f;

	public float SideCompactWidth { get; init; } = 40f;

	public float SideCompactHeight { get; init; } = 164f;

	public float SideActivityHeight { get; init; } = 128f;

	public float SideHudHeight { get; init; } = 136f;

	public float SideMargin { get; init; } = 12f;

	public float HiddenHoverHeight { get; init; } = 6f;

	public float HoverSlack { get; init; } = 12f;

	public static readonly IslandMetrics Default = new IslandMetrics();

	[CompilerGenerated]
	private IslandMetrics(IslandMetrics original)
	{
		TopOffset = original.TopOffset;
		NotchFlare = original.NotchFlare;
		StagePadding = original.StagePadding;
		IdleWidth = original.IdleWidth;
		IdleHeight = original.IdleHeight;
		CompactWidth = original.CompactWidth;
		CompactHeight = original.CompactHeight;
		CompactTitleWidth = original.CompactTitleWidth;
		HudWidth = original.HudWidth;
		HudHeight = original.HudHeight;
		HudSeconds = original.HudSeconds;
		BatteryHudSeconds = original.BatteryHudSeconds;
		NotificationWidth = original.NotificationWidth;
		NotificationHeight = original.NotificationHeight;
		NotificationSeconds = original.NotificationSeconds;
		ReminderCardWidth = original.ReminderCardWidth;
		ReminderCardHeight = original.ReminderCardHeight;
		WelcomeSeconds = original.WelcomeSeconds;
		TrialCardWidth = original.TrialCardWidth;
		TrialCardHeight = original.TrialCardHeight;
		TrialPillWidth = original.TrialPillWidth;
		SlimWidth = original.SlimWidth;
		SlimHeight = original.SlimHeight;
		ExpandedWidth = original.ExpandedWidth;
		ExpandedHeight = original.ExpandedHeight;
		ExpandedRadius = original.ExpandedRadius;
		MusicHeight = original.MusicHeight;
		ShelfHeight = original.ShelfHeight;
		ShelfRowStep = original.ShelfRowStep;
		ShelfBaseRows = original.ShelfBaseRows;
		ShelfMaxRows = original.ShelfMaxRows;
		ClipboardHeight = original.ClipboardHeight;
		WidgetsHeight = original.WidgetsHeight;
		WidgetsOneRowHeight = original.WidgetsOneRowHeight;
		TilesHeight = original.TilesHeight;
		ControlsHeight = original.ControlsHeight;
		LauncherHeight = original.LauncherHeight;
		CapturesHeight = original.CapturesHeight;
		NotificationsHeight = original.NotificationsHeight;
		WebHeight = original.WebHeight;
		PhoneShareHeight = original.PhoneShareHeight;
		CallHeight = original.CallHeight;
		TabsTop = original.TabsTop;
		TabSize = original.TabSize;
		TabSpacing = original.TabSpacing;
		TimerPillWidth = original.TimerPillWidth;
		ActivityPillWidth = original.ActivityPillWidth;
		DownloadPillWidth = original.DownloadPillWidth;
		RecordingPillWidth = original.RecordingPillWidth;
		AgentPillWidth = original.AgentPillWidth;
		AgentsHeight = original.AgentsHeight;
		DeckHeight = original.DeckHeight;
		TickerStripHeight = original.TickerStripHeight;
		PrivacyDotRadius = original.PrivacyDotRadius;
		OverlayWidth = original.OverlayWidth;
		OverlayHeight = original.OverlayHeight;
		CompactArtSize = original.CompactArtSize;
		CompactArtInset = original.CompactArtInset;
		CompactArtRadius = original.CompactArtRadius;
		ExpandedArtSize = original.ExpandedArtSize;
		ExpandedArtInset = original.ExpandedArtInset;
		ExpandedArtTop = original.ExpandedArtTop;
		ExpandedArtRadius = original.ExpandedArtRadius;
		TitleSize = original.TitleSize;
		SubtitleSize = original.SubtitleSize;
		ClockSize = original.ClockSize;
		OverlayRestSlackDip = original.OverlayRestSlackDip;
		SlimHoverHeight = original.SlimHoverHeight;
		SideIdleWidth = original.SideIdleWidth;
		SideIdleHeight = original.SideIdleHeight;
		SideCompactWidth = original.SideCompactWidth;
		SideCompactHeight = original.SideCompactHeight;
		SideActivityHeight = original.SideActivityHeight;
		SideHudHeight = original.SideHudHeight;
		SideMargin = original.SideMargin;
		HiddenHoverHeight = original.HiddenHoverHeight;
		HoverSlack = original.HoverSlack;
	}

	public IslandMetrics()
	{
	}
}
