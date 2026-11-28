using System;
using System.Collections.Generic;
using System.Linq;
using Moku.Core.Integrations;
using Moku.Core.Motion;

namespace Moku.Scene;

public sealed partial class IslandModel
{
	public static readonly CardPanel[] PanelOrder = new CardPanel[13]
	{
		CardPanel.Media,
		CardPanel.Web,
		CardPanel.Notifications,
		CardPanel.Chat,
		CardPanel.Agents,
		CardPanel.Shelf,
		CardPanel.Clipboard,
		CardPanel.Widgets,
		CardPanel.Controls,
		CardPanel.Launcher,
		CardPanel.Deck,
		CardPanel.Tiles,
		CardPanel.Call
	};

	private readonly IslandMetrics _m;

	private float _overlayWidth;

	private readonly SpringVec2 _size;

	private readonly Spring _edgeOffset;

	private readonly Spring _expand;

	private readonly Spring _slim;

	private readonly Spring _hud;

	private readonly SpringVec2 _artPos;

	private readonly Spring _artSize;

	private readonly Spring _artRadius;

	private readonly Spring _pop;

	private readonly Spring _panelFade;

	private bool _hovered;

	private bool _covered;

	private bool _hudActive;

	private HudKind _hudKind;

	private bool _forceSlim;

	private CardPanel _pendingPanel;

	private bool _panelSwitching;

	private bool _mediaOnceClosed;

	private bool _panelAsked;

	private bool _hiddenUntilHover;

	private float? _idleWidth;

	private bool _titleInPill;

	private bool _lockedBrowsing;

	private bool _lockedIntro;

	private bool _hudIsTrialCard;

	private bool _notch;

	private float? _topGap;

	private bool _vertical;

	private float _cornerRoundness = 1f;

	private readonly Spring _captureScroll = new Spring(SpringSpec.FromApple(0.42f, 0.86f));

	private readonly Spring _captureGridScroll = new Spring(SpringSpec.FromApple(0.38f, 1f));

	public IslandMode Mode { get; private set; }

	public bool HasMedia { get; private set; }

	public bool MusicResting { get; private set; }

	public bool RestsOnFace
	{
		get
		{
			if (MusicResting && HasMedia && !Locked && Activity == LiveActivity.None)
			{
				return !TimerRunning;
			}
			return false;
		}
	}

	public bool TimerRunning { get; private set; }

	public bool OverlayActive { get; private set; }

	public LiveActivity Activity { get; private set; }

	public CardPanel Panel { get; private set; }

	// The card's tab row shows a few tabs and a "more" button; this is true while it shows them all.
	// Choosing a tab or closing the island folds it again.
	public bool TabsExpanded { get; private set; }

	// The panel the tab row marks: the one being switched to while the old card is still fading out.
	public CardPanel ChosenPanel => _panelSwitching ? _pendingPanel : Panel;

	public void ToggleTabs()
	{
		TabsExpanded = !TabsExpanded;
	}

	public void CollapseTabs()
	{
		TabsExpanded = false;
	}

	public bool RemembersPanel { get; set; } = true;

	public CardPanel LastPanel { get; set; }

	public bool SlimWhenCovered { get; set; } = true;

	public bool HiddenUntilHover
	{
		get
		{
			return _hiddenUntilHover;
		}
		set
		{
			if (_hiddenUntilHover != value)
			{
				_hiddenUntilHover = value;
				Resolve();
			}
		}
	}

	public float IdleWidth
	{
		get
		{
			return _idleWidth ?? _m.IdleWidth;
		}
		set
		{
			if (_idleWidth != value)
			{
				_idleWidth = value;
				if (Mode == IslandMode.Idle)
				{
					_size.Target = IdleSize();
				}
			}
		}
	}

	public bool TitleInPill
	{
		get
		{
			return _titleInPill;
		}
		set
		{
			if (_titleInPill != value)
			{
				_titleInPill = value;
				Resolve();
			}
		}
	}

	public bool ExtrasEnabled { get; set; } = true;

	public bool ShelfEnabled { get; set; } = true;

	public bool ClipboardEnabled { get; set; } = true;

	public bool CameraEnabled { get; set; } = true;

	public bool PhoneEnabled { get; set; } = true;

	public bool ControlsEnabled { get; set; } = true;

	public bool LauncherEnabled { get; set; } = true;

	public bool DeckEnabled { get; set; } = true;

	public bool NotificationsEnabled { get; set; } = true;

	public bool WebEnabled { get; set; } = true;

	public bool ChatEnabled { get; set; }

	public bool AgentsEnabled { get; set; }

	public bool HasTiles { get; private set; }

	public bool Locked { get; private set; }

	private bool LockedReminder
	{
		get
		{
			if (Locked && _hudActive && _hudKind == HudKind.Reminder)
			{
				return !_hovered;
			}
			return false;
		}
	}

	public bool ShowsTrialCard
	{
		get
		{
			if (Locked)
			{
				return !LockedReminder;
			}
			return false;
		}
	}

	public Vec2 Size => _size.Value;

	public float Width => _size.Value.X;

	public float Height => _size.Value.Y;

	public float EdgeOffset => _edgeOffset.Value;

	public bool Notch
	{
		get
		{
			return _notch;
		}
		set
		{
			if (_notch != value)
			{
				_notch = value;
				Transition(Mode);
			}
		}
	}

	public float TopGap
	{
		get
		{
			return _topGap ?? _m.TopOffset;
		}
		set
		{
			float num = Math.Max(0f, value);
			if (_topGap != num)
			{
				_topGap = num;
				Transition(Mode);
			}
		}
	}

	public bool Vertical
	{
		get
		{
			return _vertical;
		}
		set
		{
			if (_vertical != value)
			{
				_vertical = value;
				Transition(Mode);
			}
		}
	}

	public float CornerRoundness
	{
		get
		{
			return _cornerRoundness;
		}
		set
		{
			if (_cornerRoundness != value)
			{
				_cornerRoundness = value;
				if (Mode != IslandMode.Expanded)
				{
					SetCompactArtTargets();
				}
			}
		}
	}

	public float CornerRadius => Corners.Radius(MathF.Min(Width, Height), ExpandProgress, _m.ExpandedRadius, Locked || Activity == LiveActivity.Assistant, CornerRoundness);

	public float ExpandProgress => Math.Clamp(_expand.Value, 0f, 1f);

	public float SlimProgress => Math.Clamp(_slim.Value, 0f, 1f);

	public float HudProgress => Math.Clamp(_hud.Value, 0f, 1f);

	public float CompactContentAlpha => (1f - Math.Clamp(ExpandProgress / 0.3f, 0f, 1f)) * (1f - SlimProgress) * (1f - HudProgress);

	public float ExpandedContentAlpha => Math.Clamp((ExpandProgress - 0.3f) / 0.5f, 0f, 1f) * Math.Clamp(_panelFade.Value, 0f, 1f);

	public Vec2 ArtOrigin => _artPos.Value;

	public float ArtSize => _artSize.Value;

	public float ArtRadius => _artRadius.Value;

	public float PopScale => _pop.Value;

	public bool IsAnimating
	{
		get
		{
			if (_size.IsSettled && _edgeOffset.IsSettled && _expand.IsSettled && _slim.IsSettled && _hud.IsSettled && _artPos.IsSettled && _artSize.IsSettled && _artRadius.IsSettled && _pop.IsSettled && _panelFade.IsSettled && _captureScroll.IsSettled)
			{
				return !_captureGridScroll.IsSettled;
			}
			return true;
		}
	}

	public bool HasContent
	{
		get
		{
			if (!HasMedia)
			{
				return ExtrasEnabled;
			}
			return true;
		}
	}

	public bool ReduceMotion { get; set; }

	public bool TickerStrip { get; private set; }

	public CaptureKind? Captures { get; private set; }

	public bool CaptureGrid { get; private set; }

	public int CaptureSelected { get; private set; } = -1;

	public float CaptureScroll => _captureScroll.Value;

	public int CaptureFocus => (int)MathF.Round(_captureScroll.Target);

	public float CaptureGridScroll => _captureGridScroll.Value;

	public float CaptureGridTarget => _captureGridScroll.Target;

	public int ShelfRows { get; private set; }

	public int WidgetRows { get; private set; } = 2;

	public bool UprightLevel
	{
		get
		{
			bool flag = Vertical;
			if (flag)
			{
				HudKind hudKind = _hudKind;
				bool flag2 = (uint)hudKind <= 1u;
				flag = flag2;
			}
			if (flag)
			{
				return !ShowsTrialCard;
			}
			return false;
		}
	}

	public float CompactArtLeft => Corners.ConcentricInset(_m.CompactArtInset, Corners.Radius(_m.CompactHeight, 0f, _m.ExpandedRadius, locked: false, CornerRoundness), _m.CompactArtRadius * Math.Clamp(CornerRoundness, 0f, 1f));

	public float TimeScale { get; set; } = 1f;

	public IslandModel(IslandMetrics metrics)
	{
		_m = metrics;
		_overlayWidth = metrics.OverlayWidth;
		_size = new SpringVec2(SpringSpec.Close, new Vec2(_m.IdleWidth, _m.IdleHeight));
		_edgeOffset = new Spring(SpringSpec.Close, _m.TopOffset);
		_expand = new Spring(SpringSpec.Fade);
		_slim = new Spring(SpringSpec.Fade);
		_hud = new Spring(SpringSpec.Fade);
		_artPos = new SpringVec2(SpringSpec.Close, CompactArtOrigin());
		_artSize = new Spring(SpringSpec.Close, _m.CompactArtSize);
		_artRadius = new Spring(SpringSpec.Close, _m.CompactArtRadius);
		_pop = new Spring(SpringSpec.FromApple(0.25f, 0.5f), 1f);
		_panelFade = new Spring(SpringSpec.FromApple(0.22f, 1f), 1f);
	}

	private CardPanel OpeningPanel()
	{
		if (!RemembersPanel || !IsPanelAvailable(LastPanel))
		{
			if (!HasMedia)
			{
				return CardPanel.Widgets;
			}
			return CardPanel.Media;
		}
		return LastPanel;
	}

	private Vec2 IdleSize()
	{
		return Upright(IdleWidth, _m.IdleHeight, _m.SideIdleWidth, _m.SideIdleHeight);
	}

	public void SetLockedIntro(bool intro)
	{
		if (_lockedIntro != intro)
		{
			_lockedIntro = intro;
			Resolve();
		}
	}

	public void SetLocked(bool locked)
	{
		if (Locked != locked)
		{
			Locked = locked;
			_lockedBrowsing = false;
			Resolve();
			if (Mode == IslandMode.Hud)
			{
				Transition(IslandMode.Hud);
			}
		}
	}

	public void OpenWhileLocked(CardPanel panel)
	{
		if (Locked)
		{
			if (!IsPanelAvailable(panel))
			{
				panel = (IsPanelAvailable(CardPanel.Shelf) ? CardPanel.Shelf : CardPanel.Clipboard);
			}
			if (IsPanelAvailable(panel))
			{
				Panel = panel;
				_pendingPanel = panel;
				_panelAsked = true;
				_lockedBrowsing = true;
				Resolve();
			}
		}
	}

	public bool IsPanelAvailable(CardPanel panel)
	{
		if (Locked)
		{
			return IsOpenWhileLocked(panel);
		}
		return panel switch
		{
			CardPanel.Media => HasMedia, 
			CardPanel.Shelf => ShelfEnabled, 
			CardPanel.Clipboard => ClipboardEnabled, 
			CardPanel.Call => CameraEnabled, 
			CardPanel.Phone => false, 
			CardPanel.Controls => ControlsEnabled, 
			CardPanel.Launcher => LauncherEnabled, 
			CardPanel.Notifications => NotificationsEnabled, 
			CardPanel.Web => WebEnabled, 
			CardPanel.Chat => ChatEnabled, 
			CardPanel.Agents => AgentsEnabled, 
			CardPanel.Deck => DeckEnabled, 
			CardPanel.Tiles => HasTiles, 
			_ => true, 
		};
	}

	private bool IsOpenWhileLocked(CardPanel panel)
	{
		if (panel != CardPanel.Shelf || !ShelfEnabled)
		{
			if (panel == CardPanel.Clipboard)
			{
				return ClipboardEnabled;
			}
			return false;
		}
		return true;
	}

	public void SetTiles(bool hasTiles)
	{
		if (HasTiles != hasTiles)
		{
			HasTiles = hasTiles;
			if (!hasTiles && Panel == CardPanel.Tiles)
			{
				AdoptPanel(CardPanel.Widgets);
			}
		}
	}

	private void AdoptPanel(CardPanel panel)
	{
		if (Panel != panel)
		{
			Panel = panel;
			_pendingPanel = panel;
			if (Mode == IslandMode.Expanded)
			{
				_size.Target = new Vec2(_m.ExpandedWidth, PanelHeight(panel));
			}
		}
	}

	public void SetMedia(bool hasMedia)
	{
		if (HasMedia != hasMedia)
		{
			HasMedia = hasMedia;
			if (!hasMedia && Panel == CardPanel.Media && ExtrasEnabled)
			{
				AdoptPanel(CardPanel.Widgets);
			}
			if (hasMedia && Mode != IslandMode.Expanded)
			{
				AdoptPanel(CardPanel.Media);
			}
			Resolve();
		}
	}

	public void SetMusicResting(bool resting)
	{
		if (MusicResting != resting)
		{
			MusicResting = resting;
			Resolve();
		}
	}

	public void SetTimerRunning(bool running)
	{
		if (TimerRunning != running)
		{
			TimerRunning = running;
			Resolve();
		}
	}

	public void SetActivity(LiveActivity activity)
	{
		if (Activity != activity)
		{
			Activity = activity;
			IslandMode mode = Mode;
			Resolve();
			if (mode == Mode && Mode == IslandMode.Compact)
			{
				Transition(IslandMode.Compact);
			}
		}
	}

	public void SetHovered(bool hovered)
	{
		if (_hovered != hovered)
		{
			_hovered = hovered;
			if (!hovered)
			{
				_lockedBrowsing = false;
			}
			Resolve();
		}
	}

	public void SetCovered(bool covered)
	{
		if (_covered != covered)
		{
			_covered = covered;
			Resolve();
		}
	}

	public void SetForceSlim(bool slim)
	{
		if (_forceSlim != slim)
		{
			_forceSlim = slim;
			Resolve();
		}
	}

	public void SetTickerStrip(bool on)
	{
		if (TickerStrip != on)
		{
			TickerStrip = on;
			if (Mode == IslandMode.Expanded && Panel == CardPanel.Widgets)
			{
				Transition(IslandMode.Expanded);
			}
		}
	}

	public void ShowCaptures(CaptureKind kind)
	{
		bool num = !Captures.HasValue;
		Captures = kind;
		CaptureSelected = -1;
		_captureScroll.Snap(0f);
		_captureGridScroll.Snap(0f);
		if (num && Mode == IslandMode.Expanded && Panel == CardPanel.Launcher)
		{
			Transition(IslandMode.Expanded);
		}
	}

	public void CloseCaptures()
	{
		if (Captures.HasValue)
		{
			Captures = null;
			CaptureSelected = -1;
			if (Mode == IslandMode.Expanded && Panel == CardPanel.Launcher)
			{
				Transition(IslandMode.Expanded);
			}
		}
	}

	public void ToggleCaptureGrid()
	{
		CaptureGrid = !CaptureGrid;
		CaptureSelected = -1;
		_captureGridScroll.Snap(0f);
	}

	public void FocusCapture(int index, int count)
	{
		if (count > 0)
		{
			int num = Math.Clamp(index, 0, count - 1);
			if (num != CaptureFocus)
			{
				CaptureSelected = -1;
			}
			_captureScroll.Target = num;
		}
	}

	public void ScrollCaptureGrid(float pixels, float max)
	{
		CaptureSelected = -1;
		_captureGridScroll.Target = Math.Clamp(pixels, 0f, MathF.Max(0f, max));
	}

	public void SelectCapture(int index)
	{
		CaptureSelected = ((CaptureSelected == index) ? (-1) : index);
	}

	public void ShowCaptureActions(int index)
	{
		CaptureSelected = index;
	}

	public void CapturesChanged(int count, float gridMax)
	{
		CaptureSelected = -1;
		if (count > 0 && _captureScroll.Target > (float)(count - 1))
		{
			_captureScroll.Target = count - 1;
		}
		if (count == 0)
		{
			_captureScroll.Snap(0f);
		}
		if (_captureGridScroll.Target > MathF.Max(0f, gridMax))
		{
			_captureGridScroll.Target = MathF.Max(0f, gridMax);
		}
	}

	public void SetShelfRows(int rows)
	{
		if (ShelfRows != rows)
		{
			ShelfRows = rows;
			if (Mode == IslandMode.Expanded && Panel == CardPanel.Shelf)
			{
				Transition(IslandMode.Expanded);
			}
		}
	}

	public void SetWidgetRows(int rows)
	{
		if (WidgetRows != rows)
		{
			WidgetRows = rows;
			if (Mode == IslandMode.Expanded && Panel == CardPanel.Widgets)
			{
				Transition(IslandMode.Expanded);
			}
		}
	}

	public void SetOverlay(bool active)
	{
		if (OverlayActive != active)
		{
			OverlayActive = active;
			Resolve();
		}
	}

	public void SetOverlayWidth(float width)
	{
		if (!(Math.Abs(_overlayWidth - width) < 0.5f))
		{
			_overlayWidth = width;
			if (Mode == IslandMode.Overlay)
			{
				Transition(IslandMode.Overlay);
			}
		}
	}

	public void SetHud(bool active, HudKind kind)
	{
		if (_hudActive != active || (active && _hudKind != kind))
		{
			_hudActive = active;
			_hudKind = kind;
			if (Mode == IslandMode.Hud && active)
			{
				Transition(IslandMode.Hud);
			}
			else
			{
				Resolve();
			}
		}
	}

	public void SetPanel(CardPanel panel)
	{
		TabsExpanded = false;
		if (panel != Panel && IsPanelAvailable(panel))
		{
			if (Mode != IslandMode.Expanded)
			{
				Panel = panel;
				_panelAsked = true;
			}
			else
			{
				_pendingPanel = panel;
				_panelSwitching = true;
				_panelFade.Target = 0f;
			}
		}
	}

	public void NextPanel(int direction)
	{
		CardPanel[] array = PanelOrder.Where(IsPanelAvailable).ToArray();
		if (array.Length >= 2)
		{
			int num = Array.IndexOf(array, Panel);
			SetPanel(array[((num + direction) % array.Length + array.Length) % array.Length]);
		}
	}

	public void Pulse()
	{
		if (!ReduceMotion && _pop.Value < 1.02f)
		{
			_pop.Target = 1.035f;
		}
	}

	private void Resolve()
	{
		IslandMode islandMode;
		if (Activity == LiveActivity.Assistant && !Locked)
		{
			islandMode = IslandMode.Compact;
		}
		else if (_forceSlim && !_hovered)
		{
			islandMode = IslandMode.Slim;
		}
		else
		{
			IslandMode islandMode2;
			if (Locked)
			{
				islandMode2 = LockedMode();
			}
			else
			{
				bool flag = _hudActive;
				if (flag)
				{
					HudKind hudKind = _hudKind;
					bool flag2 = (((uint)(hudKind - 7) <= 3u || hudKind == HudKind.Reminder) ? true : false);
					flag = flag2;
				}
				islandMode2 = (flag ? IslandMode.Hud : ((_hovered && HasContent) ? IslandMode.Expanded : ((!OverlayActive) ? ((!_hovered) ? (_hudActive ? IslandMode.Hud : ((HiddenUntilHover && Activity == LiveActivity.None) ? IslandMode.Hidden : ((_covered && SlimWhenCovered) ? IslandMode.Slim : (((HasMedia && !RestsOnFace) || TimerRunning || Activity != 0) ? IslandMode.Compact : IslandMode.Idle)))) : IslandMode.Idle) : (_hudActive ? IslandMode.Hud : IslandMode.Overlay))));
			}
			islandMode = islandMode2;
		}
		IslandMode islandMode3 = islandMode;
		if (islandMode3 == IslandMode.Expanded && Panel == CardPanel.Media && !HasMedia)
		{
			AdoptPanel(CardPanel.Widgets);
		}
		if (islandMode3 != Mode || (islandMode3 == IslandMode.Hud && ShowsTrialCard != _hudIsTrialCard))
		{
			Transition(islandMode3);
		}
		else if (islandMode3 == IslandMode.Compact && _size.Target != CompactPillSize())
		{
			_size.Target = CompactPillSize();
		}
	}

	private IslandMode LockedMode()
	{
		if (!_lockedBrowsing || !_hovered)
		{
			if (!_hovered && !LockedReminder && !_lockedIntro)
			{
				if (!_covered || !SlimWhenCovered)
				{
					return IslandMode.Compact;
				}
				return IslandMode.Slim;
			}
			return IslandMode.Hud;
		}
		return IslandMode.Expanded;
	}

	private void Transition(IslandMode mode)
	{
		if (mode != IslandMode.Expanded && Mode == IslandMode.Expanded)
		{
			LastPanel = (_panelSwitching ? _pendingPanel : Panel);
			TabsExpanded = false;
		}
		if (mode != IslandMode.Expanded && Mode == IslandMode.Expanded && HasMedia)
		{
			_mediaOnceClosed = true;
		}
		bool panelAsked = _panelAsked;
		if (mode == IslandMode.Expanded && Mode != IslandMode.Expanded)
		{
			_mediaOnceClosed = false;
			if (!_panelAsked)
			{
				Panel = (_pendingPanel = OpeningPanel());
			}
			_panelAsked = false;
		}
		if (mode == IslandMode.Expanded && Mode != IslandMode.Expanded && Activity == LiveActivity.Agent && !HasMedia && AgentsEnabled && !panelAsked)
		{
			Panel = CardPanel.Agents;
		}
		Mode = mode;
		bool flag = mode == IslandMode.Expanded;
		SpringSpec spec = ((flag && !ReduceMotion) ? SpringSpec.Open : SpringSpec.Close);
		_size.Spec = spec;
		_artPos.Spec = spec;
		_artSize.Spec = spec;
		_artRadius.Spec = spec;
		bool flag2;
		switch (mode)
		{
		case IslandMode.Idle:
			_size.Target = IdleSize();
			SetCompactArtTargets();
			break;
		case IslandMode.Compact:
			_size.Target = CompactPillSize();
			SetCompactArtTargets();
			break;
		case IslandMode.Slim:
			_size.Target = Upright(_m.SlimWidth, _m.SlimHeight, _m.SlimHeight, _m.SlimWidth);
			SetCompactArtTargets();
			break;
		case IslandMode.Hud:
		{
			_hudIsTrialCard = ShowsTrialCard;
			SpringVec2 size = _size;
			Vec2 target;
			if (_hudIsTrialCard)
			{
				target = new Vec2(_m.TrialCardWidth, _m.TrialCardHeight);
			}
			else
			{
				Vec2 vec;
				if (_hudKind == HudKind.Reminder)
				{
					vec = new Vec2(_m.ReminderCardWidth, _m.ReminderCardHeight);
				}
				else
				{
					HudKind hudKind = _hudKind;
					flag2 = (uint)(hudKind - 7) <= 1u;
					vec = (flag2 ? new Vec2(_m.NotificationWidth, (_hudKind == HudKind.Notification) ? NoticeHeight() : _m.NotificationHeight) : (UprightLevel ? new Vec2(_m.SideCompactWidth, _m.SideHudHeight) : new Vec2(_m.HudWidth, _m.HudHeight)));
				}
				target = vec;
			}
			size.Target = target;
			SetCompactArtTargets();
			break;
		}
		case IslandMode.Overlay:
			_size.Target = new Vec2(_overlayWidth, _m.OverlayHeight);
			SetCompactArtTargets();
			break;
		case IslandMode.Hidden:
			_size.Target = Upright(_m.SlimWidth, 0f, 0f, _m.SlimWidth);
			SetCompactArtTargets();
			break;
		case IslandMode.Expanded:
			_size.Target = new Vec2(_m.ExpandedWidth, PanelHeight(Panel));
			_artPos.Target = new Vec2(_m.ExpandedArtInset, _m.ExpandedArtTop);
			_artSize.Target = _m.ExpandedArtSize;
			_artRadius.Target = _m.ExpandedArtRadius;
			break;
		}
		Spring edgeOffset = _edgeOffset;
		flag2 = ((mode == IslandMode.Slim || mode == IslandMode.Hidden) ? true : false);
		edgeOffset.Target = ((flag2 || Notch) ? 0f : TopGap);
		_expand.Target = (flag ? 1f : 0f);
		_slim.Target = ((mode == IslandMode.Slim) ? 1f : 0f);
		_hud.Target = ((mode == IslandMode.Hud) ? 1f : 0f);
	}

	private readonly Dictionary<CardPanel, float> _fitHeights = new Dictionary<CardPanel, float>();

	private float _noticeFit = float.NaN;

	// A notification pop-up is as tall as its text (a title and up to two body lines), within bounds.
	public void FitNotice(float height)
	{
		if (!float.IsFinite(height))
		{
			return;
		}
		float num = Math.Clamp(MathF.Ceiling(height), _m.NotificationHeight - 8f, _m.NotificationHeight + 24f);
		if (float.IsFinite(_noticeFit) && MathF.Abs(_noticeFit - num) < 0.5f)
		{
			return;
		}
		_noticeFit = num;
		if (Mode == IslandMode.Hud && _hudKind == HudKind.Notification && !_hudIsTrialCard)
		{
			_size.Target = new Vec2(_m.NotificationWidth, NoticeHeight());
		}
	}

	private float NoticeHeight()
	{
		if (!float.IsFinite(_noticeFit))
		{
			return _m.NotificationHeight;
		}
		return _noticeFit;
	}

	// The renderer reports how tall a card's content runs; the card becomes that plus a 16-dip foot,
	// never taller than its usual height (lists past that scroll).
	public void FitPanel(CardPanel panel, float contentHeight)
	{
		if (!float.IsFinite(contentHeight))
		{
			UnfitPanel(panel);
			return;
		}
		float num = MathF.Ceiling(contentHeight + 16f);
		if (_fitHeights.TryGetValue(panel, out var value) && MathF.Abs(value - num) < 0.5f)
		{
			return;
		}
		_fitHeights[panel] = num;
		Refit(panel);
	}

	public void UnfitPanel(CardPanel panel)
	{
		if (_fitHeights.Remove(panel))
		{
			Refit(panel);
		}
	}

	private void Refit(CardPanel panel)
	{
		if (Mode == IslandMode.Expanded && Panel == panel && !_panelSwitching)
		{
			_size.Target = new Vec2(_m.ExpandedWidth, PanelHeight(panel));
		}
	}

	public float PanelHeight(CardPanel panel)
	{
		float num = UsualPanelHeight(panel);
		if (_fitHeights.TryGetValue(panel, out var value))
		{
			return Math.Clamp(value, MathF.Min(96f, num), num);
		}
		return num;
	}

	private float UsualPanelHeight(CardPanel panel)
	{
		return panel switch
		{
			CardPanel.Shelf => _m.ShelfHeight + (float)Math.Clamp(ShelfRows - _m.ShelfBaseRows, 0, _m.ShelfMaxRows - _m.ShelfBaseRows) * _m.ShelfRowStep, 
			CardPanel.Phone => _m.PhoneShareHeight, 
			CardPanel.Controls => _m.ControlsHeight, 
			CardPanel.Launcher => (!Captures.HasValue) ? _m.LauncherHeight : _m.CapturesHeight, 
			CardPanel.Clipboard => _m.ClipboardHeight, 
			CardPanel.Notifications => _m.NotificationsHeight, 
			CardPanel.Web => _m.WebHeight, 
			CardPanel.Tiles => _m.TilesHeight, 
			CardPanel.Widgets => ((WidgetRows == 1) ? _m.WidgetsOneRowHeight : _m.WidgetsHeight) + (TickerStrip ? _m.TickerStripHeight : 0f), 
			CardPanel.Call => _m.CallHeight, 
			CardPanel.Agents => _m.AgentsHeight, 
			CardPanel.Deck => _m.DeckHeight, 
			CardPanel.Media => _m.MusicHeight, 
			_ => _m.ExpandedHeight, 
		};
	}

	private Vec2 Upright(float width, float height, float sideWidth, float sideHeight)
	{
		if (!Vertical)
		{
			return new Vec2(width, height);
		}
		return new Vec2(sideWidth, sideHeight);
	}

	private Vec2 CompactPillSize()
	{
		if (Activity == LiveActivity.Assistant && AssistantSize.X > 0f)
		{
			return AssistantSize;
		}
		if (!Vertical)
		{
			return new Vec2(CompactPillWidth(), _m.CompactHeight);
		}
		return new Vec2(_m.SideCompactWidth, (HasMedia && !Locked) ? _m.SideCompactHeight : _m.SideActivityHeight);
	}

	private float CompactPillWidth()
	{
		if (this != null)
		{
			if (Locked)
			{
				return _m.TrialPillWidth;
			}
			if (HasMedia)
			{
				return TitleInPill ? _m.CompactTitleWidth : _m.CompactWidth;
			}
			switch (Activity)
			{
			case LiveActivity.Download:
				return _m.DownloadPillWidth;
			case LiveActivity.Export:
				return _m.DownloadPillWidth;
			case LiveActivity.Call:
				return _m.ActivityPillWidth;
			case LiveActivity.Recording:
				return _m.RecordingPillWidth;
			case LiveActivity.Agent:
				return _m.AgentPillWidth;
			}
		}
		return _m.TimerPillWidth;
	}

	private void SetCompactArtTargets()
	{
		_artPos.Target = CompactArtOrigin();
		_artSize.Target = _m.CompactArtSize;
		_artRadius.Target = _m.CompactArtRadius;
	}

	private Vec2 CompactArtOrigin()
	{
		if (!Vertical)
		{
			return new Vec2(CompactArtLeft, (_m.CompactHeight - _m.CompactArtSize) / 2f);
		}
		return new Vec2((_m.SideCompactWidth - _m.CompactArtSize) / 2f, (_m.SideCompactWidth - _m.CompactArtSize) / 2f);
	}

	public void Update(float dt)
	{
		dt *= TimeScale;
		_size.Update(dt);
		_edgeOffset.Update(dt);
		_expand.Update(dt);
		_slim.Update(dt);
		_hud.Update(dt);
		_artPos.Update(dt);
		_artSize.Update(dt);
		_artRadius.Update(dt);
		_pop.Update(dt);
		_panelFade.Update(dt);
		_captureScroll.Update(dt);
		_captureGridScroll.Update(dt);
		if (_pop.IsSettled && _pop.Target > 1f)
		{
			_pop.Target = 1f;
		}
		if (_mediaOnceClosed && Mode != IslandMode.Expanded && ExpandProgress < 0.02f)
		{
			_mediaOnceClosed = false;
			if (HasMedia && !_panelSwitching)
			{
				Panel = (_pendingPanel = CardPanel.Media);
			}
		}
		if (_panelSwitching && _panelFade.Value < 0.08f)
		{
			_panelSwitching = false;
			Panel = _pendingPanel;
			if (Mode == IslandMode.Expanded)
			{
				_size.Target = new Vec2(_m.ExpandedWidth, PanelHeight(Panel));
			}
			_panelFade.Target = 1f;
		}
	}

	public void SnapToTargets()
	{
		_size.Snap(_size.Target);
		_edgeOffset.Snap(_edgeOffset.Target);
		_expand.Snap(_expand.Target);
		_slim.Snap(_slim.Target);
		_hud.Snap(_hud.Target);
		_artPos.Snap(_artPos.Target);
		_artSize.Snap(_artSize.Target);
		_artRadius.Snap(_artRadius.Target);
		_pop.Snap(1f);
		_panelFade.Snap(1f);
	}
}
