using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Integrations;
using Moku.Core.Motion;
using Moku.Core.Widgets;
using Moku.Platform;
using Moku.Scene;
using Moku.Services;
using Moku.Services.Assistant;

namespace Moku;

/// <summary>
/// Moku's hands: runs parsed commands and model tool calls on the island loop, using the services the app
/// already has, and sizes the brow for each assistant state. Nothing is created until the assistant is
/// first turned on, so with it off the app carries no extra threads, models or microphone.
/// </summary>
internal sealed partial class App : IAssistantHost
{
	private AssistantController? _assistant;

	private bool _assistantDemo;

	private double _assistantTickAt;

	[System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
	[return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
	private static extern bool LockWorkStation();

	/// <summary>WM_SYSCOMMAND / SC_MONITORPOWER 2 to HWND_BROADCAST turns the displays off until input.</summary>
	[System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "PostMessageW")]
	[return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
	private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

	private static readonly HttpClient RatesHttp = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(8.0)
	};

	private AssistantSettings AssistantPrefs => (_settings.Assistant ?? AssistantSettings.For(_settings.Language)).Normalized();

	private bool AssistantRussian => AssistantPrefs.Language != "en";

	private string AT(string ru, string en)
	{
		if (!AssistantRussian)
		{
			return en;
		}
		return ru;
	}

	private AssistantController Assistant()
	{
		if (_assistant == null)
		{
			_assistant = new AssistantController(this);
			_assistant.Apply(AssistantPrefs);
			AssistantHub.Changed += Wake;
		}
		return _assistant;
	}

	private void HookAssistantSettings()
	{
		if (AssistantHub.StartDownload == null)
		{
			AssistantHub.CheckProvider = (AssistantSettings s, string key) => Assistant().CheckProvider(s, key);
			AssistantHub.ListOllamaModels = () => Assistant().OllamaModels();
			AssistantHub.PreviewVoice = delegate(AssistantSettings s, string text)
			{
				// The page's whole state, not a few voice fields: the effect, its strength and the RVC voice
				// must sound in the sample too, before the queued settings edit reaches the app.
				AssistantController assistantController = Assistant();
				assistantController.Apply(s);
				assistantController.Preview(text);
			};
			AssistantHub.StartDownload = delegate
			{
				Assistant().EnsureModels();
			};
		}
	}

	/// <summary>Called from ApplySettings: wakes Moku up, reconfigures it, or puts it to sleep.</summary>
	private void ApplyAssistant(Settings s)
	{
		AssistantSettings assistantSettings = (s.Assistant ?? AssistantSettings.For(s.Language)).Normalized();
		HookAssistantSettings();
		if (assistantSettings.Enabled || _assistant != null)
		{
			Assistant().Apply(assistantSettings);
		}
	}

	/// <summary>The assistant's hotkeys; true when the action was Moku's.</summary>
	private bool AssistantHotkey(string action)
	{
		if (action == HotkeyAction.Assistant)
		{
			if (AssistantPrefs.Enabled)
			{
				Assistant().Hotkey();
			}
			else
			{
				Log.Write("Assistant hotkey pressed, but the assistant is off.");
			}
			return true;
		}
		if (action == HotkeyService.AssistantCancel)
		{
			_assistant?.Cancel();
			return true;
		}
		return false;
	}

	/// <summary>
	/// A click on Moku in the island. On the answer card: the action buttons, «More», and the text (which pins
	/// the card). While listening or thinking, a click on the band cancels, as before. True when it was Moku's.
	/// </summary>
	private bool AssistantClicked(Hit hit)
	{
		AssistantController? assistant = _assistant;
		switch (hit.Kind)
		{
		case IslandHit.Assistant:
		{
			AssistantView view = AssistantHub.View;
			if ((view.Phase == AssistantPhase.Answering || view.Phase == AssistantPhase.FollowUp) && view.Answer.Length > 0)
			{
				assistant?.PinAnswer();
			}
			else
			{
				assistant?.Cancel();
			}
			return true;
		}
		case IslandHit.AssistantText:
			assistant?.PinAnswer();
			if (AssistantHub.View.Answer.Length > 0)
			{
				assistant?.ExpandAnswer();
			}
			return true;
		case IslandHit.AssistantMore:
			assistant?.ExpandAnswer();
			return true;
		case IslandHit.AssistantCopy:
			if (assistant != null)
			{
				CopyToClipboard(assistant.CopyAnswer());
			}
			return true;
		case IslandHit.AssistantRepeat:
			assistant?.RepeatAnswer();
			return true;
		case IslandHit.AssistantClose:
			assistant?.Cancel();
			return true;
		case IslandHit.AssistantRetry:
			assistant?.RetryAnswer();
			return true;
		default:
			return false;
		}
	}

	/// <summary>Plain text on the clipboard from the UI thread (the clipboard needs an STA thread).</summary>
	private static void CopyToClipboard(string text)
	{
		if (text.Length == 0)
		{
			return;
		}
		System.Windows.Application? current = System.Windows.Application.Current;
		Action action = delegate
		{
			try
			{
				System.Windows.Clipboard.SetText(text);
			}
			catch (Exception ex)
			{
				Log.Write("Assistant: copy failed: " + ex.Message);
			}
		};
		if (current != null)
		{
			current.Dispatcher.BeginInvoke(action);
		}
		else
		{
			Thread thread = new Thread(action.Invoke);
			thread.SetApartmentState(ApartmentState.STA);
			thread.IsBackground = true;
			thread.Start();
		}
	}

	/// <summary>The wheel over the answer card: the first turn expands a long answer, later turns scroll it.</summary>
	private bool AssistantScrolled(IslandHost host, int delta)
	{
		AssistantView view = AssistantHub.View;
		if (host.Model.Activity != LiveActivity.Assistant || view.Answer.Length == 0 || (view.Phase != AssistantPhase.Answering && view.Phase != AssistantPhase.FollowUp))
		{
			return false;
		}
		if (!view.Expanded)
		{
			_assistant?.ExpandAnswer();
		}
		else
		{
			host.Renderer.AssistantScroll(delta);
		}
		return true;
	}

	/// <summary>A click on the idle island within a minute of an answer brings it back.</summary>
	private bool AssistantReopen(Hit hit, IslandHost host)
	{
		if (hit.Kind != IslandHit.Body || host.Model.Mode == IslandMode.Expanded || AssistantHub.View.Active || host != Primary)
		{
			return false;
		}
		return _assistant?.ReopenAnswer() ?? false;
	}

	/// <summary>
	/// Per loop: Moku's activity and size on the primary island. The card's clock runs here (it pauses while
	/// the pointer is over the card). Esc is taken only while the card shows and the pointer is over the
	/// island, so it is never swallowed in other apps.
	/// </summary>
	private LiveActivity AssistantActivity(IslandModel model, LiveActivity other)
	{
		AssistantView view = AssistantHub.View;
		bool active = view.Active && _hosts.Count > 0 && model == Primary.Model;
		if (model == Primary.Model)
		{
			bool hovered = _hosts.Count > 0 && Primary.Hovered;
			_hotkeys.ArmCancel(view.Active && hovered && !_assistantDemo);
			_assistant?.Pump(hovered);
			double totalSeconds = _clock.Elapsed.TotalSeconds;
			if (totalSeconds - _assistantTickAt > 1.0)
			{
				_assistantTickAt = totalSeconds;
				_assistant?.Tick();
			}
		}
		if (!active)
		{
			return other;
		}
		float x;
		float y;
		bool flag = (view.Phase == AssistantPhase.Answering || view.Phase == AssistantPhase.FollowUp) && view.Answer.Length > 0;
		if (flag)
		{
			x = _metrics.ExpandedWidth;
			// The card never grows past the stage: at most 14 lines, and only as many as fit.
			int maxLines = Math.Max(2, (int)((_metrics.MaxExpandedHeight - IslandRenderer.AssistantCardHeight(0, moreRow: true)) / 18f));
			(int, int) tuple = Primary.Renderer.AssistantAnswerLayout(view.Answer, x, view.Lines, view.Expanded, maxLines);
			y = IslandRenderer.AssistantCardHeight(Math.Max(1, tuple.Item1), !view.Expanded && tuple.Item2 > tuple.Item1);
		}
		else if (view.Phase == AssistantPhase.FollowUp)
		{
			x = 232f;
			y = _metrics.CompactHeight;
		}
		else
		{
			x = 304f;
			y = ((view.Transcript.Length > 0 && !IslandRenderer.AssistantTranscriptInBand(view.Look)) ? (_metrics.CompactHeight + 22f) : _metrics.CompactHeight);
		}
		model.SetAssistantSize(new Vec2(x, y));
		return LiveActivity.Assistant;
	}

	private void StartAssistantDemo()
	{
		_assistantDemo = true;
		Assistant().StartDemo();
	}

	private void DisposeAssistant()
	{
		_assistant?.Dispose();
		_assistant = null;
	}

	IReadOnlyList<(string Path, string Label)> IAssistantHost.LaunchSlotList()
	{
		return _launcher.Slots.Select((LaunchSlot s) => (s.Path, s.Label)).ToArray();
	}

	Task<AssistantReply> IAssistantHost.Run(AssistantIntent intent)
	{
		// Anything that waits, reads processes or windows, or talks to media sessions runs on the pool, never
		// on the island loop; the quick switches below run on the loop as before.
		switch (intent.Kind)
		{
		case IntentKind.Rates:
			return RatesReply(intent.Text);
		case IntentKind.OpenApp:
			return Task.Run(() => OpenAppReply(intent.Text, intent.Query));
		case IntentKind.Stop:
			return Task.Run(() => StopReply(intent.Number != -1));
		case IntentKind.Pause:
			return Task.Run(() => PauseReply());
		case IntentKind.Play:
			if (!_media.Snapshot.HasSession)
			{
				// Nothing to resume: offer the player found on this PC instead of «nothing is playing».
				return Task.Run(() => WantMusicReply());
			}
			break;
		case IntentKind.CloseApp:
			return Task.Run(() => CloseAppReply(intent.Text, intent.Number == 1));
		case IntentKind.FocusApp:
			return Task.Run(() => FocusAppReply(intent.Text));
		case IntentKind.PlayInApp:
			return Task.Run(() => PlayInAppReply(intent.Text, intent.Query));
		case IntentKind.Hotkey:
			return Task.Run(() => HotkeyReply(intent.Text));
		case IntentKind.Window:
			return Task.Run(() => WindowReply(intent.Text, intent.Query));
		case IntentKind.Screenshot:
			if (intent.Text.Length > 0)
			{
				return Task.Run(() => ScreenshotReply(intent));
			}
			break;
		case IntentKind.Wait:
			return WaitReply(intent.Number);
		case IntentKind.ListApps:
			return Task.Run(() => ListAppsReply());
		case IntentKind.RestartShell:
			return Task.Run(() => RestartShellReply());
		case IntentKind.CloseAll:
			return Task.Run(() => CloseAllReply());
		case IntentKind.WindDown:
			return Task.FromResult(WindDownReply());
		case IntentKind.Shutdown:
			return Task.Run(() => ShutdownReply());
		case IntentKind.ShutdownAbort:
			return Task.Run(() => ShutdownAbortReply());
		case IntentKind.WantMusic:
			return Task.Run(() => WantMusicReply());
		case IntentKind.WantWatch:
			return Task.Run(() => WantWatchReply(intent.Text == "movie"));
		}
		TaskCompletionSource<AssistantReply> done = new TaskCompletionSource<AssistantReply>(TaskCreationOptions.RunContinuationsAsynchronously);
		OnLoop(delegate
		{
			try
			{
				done.SetResult(Execute(intent));
			}
			catch (Exception exception)
			{
				done.SetException(exception);
			}
		});
		return done.Task;
	}

	private AssistantReply Execute(AssistantIntent intent)
	{
		double totalSeconds = _clock.Elapsed.TotalSeconds;
		switch (intent.Kind)
		{
		case IntentKind.BrightnessUp:
		case IntentKind.BrightnessDown:
		case IntentKind.BrightnessSet:
		{
			BrightnessSnapshot snapshot = _brightness.Snapshot;
			if (!snapshot.Available)
			{
				return new AssistantReply(AT("Яркость этого экрана не регулируется из Windows.", "This screen's brightness can't be changed from Windows."), Speak: true, Ok: false);
			}
			int num = intent.Number ?? 10;
			int num2 = Math.Clamp(intent.Kind switch
			{
				IntentKind.BrightnessUp => snapshot.Percent + num,
				IntentKind.BrightnessDown => snapshot.Percent - num,
				_ => num,
			}, 0, 100);
			_brightness.Set(num2);
			return new AssistantReply(AT("Яркость ", "Brightness ") + num2 + "%", Speak: false);
		}
		case IntentKind.VolumeUp:
		case IntentKind.VolumeDown:
		case IntentKind.VolumeSet:
		{
			int num3 = (int)Math.Round(_audio.Snapshot.Level * 100f);
			int num4 = intent.Number ?? 10;
			int num5 = Math.Clamp(intent.Kind switch
			{
				IntentKind.VolumeUp => num3 + num4,
				IntentKind.VolumeDown => num3 - num4,
				_ => num4,
			}, 0, 100);
			_audio.SetLevel((float)num5 / 100f);
			if (_audio.Snapshot.Muted && num5 > 0 && intent.Kind != IntentKind.VolumeDown)
			{
				_audio.ToggleMute();
			}
			return new AssistantReply(AT("Громкость ", "Volume ") + num5 + "%", Speak: false);
		}
		case IntentKind.Mute:
		case IntentKind.Unmute:
		{
			bool flag = intent.Kind == IntentKind.Mute;
			if (_audio.Snapshot.Muted != flag)
			{
				_audio.ToggleMute();
			}
			return new AssistantReply(flag ? AT("Звук выключен", "Sound off") : AT("Звук включён", "Sound on"), Speak: false);
		}
		case IntentKind.Pause:
		case IntentKind.Play:
		{
			MediaSnapshot snapshot2 = _media.Snapshot;
			if (!snapshot2.HasSession)
			{
				return new AssistantReply(AT("Сейчас ничего не играет.", "Nothing is playing."), Speak: true, Ok: false);
			}
			bool flag2 = intent.Kind == IntentKind.Play;
			if (snapshot2.IsPlaying != flag2)
			{
				_media.TogglePlayPause();
			}
			return new AssistantReply(flag2 ? AT("Играет", "Playing") : AT("Пауза", "Paused"), Speak: false);
		}
		case IntentKind.Next:
		case IntentKind.Previous:
			if (!_media.Snapshot.HasSession)
			{
				return new AssistantReply(AT("Сейчас ничего не играет.", "Nothing is playing."), Speak: true, Ok: false);
			}
			if (intent.Kind == IntentKind.Next)
			{
				_media.SkipNext();
			}
			else
			{
				_media.SkipPrevious();
			}
			return new AssistantReply((intent.Kind == IntentKind.Next) ? AT("Следующий трек", "Next track") : AT("Предыдущий трек", "Previous track"), Speak: false);
		case IntentKind.NowPlaying:
		{
			MediaSnapshot snapshot3 = _media.Snapshot;
			if (!snapshot3.HasSession || snapshot3.Title.Length == 0)
			{
				return new AssistantReply(AT("Сейчас ничего не играет.", "Nothing is playing."), Speak: true);
			}
			string text = ((snapshot3.Artist.Length > 0) ? (snapshot3.Artist + " — " + snapshot3.Title) : snapshot3.Title);
			return new AssistantReply(AT("Сейчас играет: ", "Now playing: ") + text, Speak: true);
		}
		case IntentKind.FocusStart:
		case IntentKind.BreakStart:
		{
			bool flag3 = intent.Kind == IntentKind.FocusStart;
			if (intent.Duration.HasValue)
			{
				int num6 = (int)Math.Clamp(Math.Round(intent.Duration.Value.TotalSeconds), 60.0, 10800.0);
				if (flag3)
				{
					_timer.FocusSeconds = num6;
				}
				else
				{
					_timer.BreakSeconds = num6;
				}
			}
			_timer.Start(totalSeconds, flag3 ? TimerPhase.Focus : TimerPhase.Break);
			ForEachModel(delegate(IslandModel m)
			{
				m.SetTimerRunning(running: true);
			});
			RefreshDesktopTile(WidgetTiles.Timer);
			TimeSpan span = TimeSpan.FromSeconds(flag3 ? _timer.FocusSeconds : _timer.BreakSeconds);
			if (!flag3 && intent.Text == "watch")
			{
				// «перерыв», «отдохнём», «кофе-брейк»: the break runs and YouTube opens.
				Task.Run(delegate
				{
					OpenWeb("https://www.youtube.com", "");
				});
				return new AssistantReply(BreakFun(SpokenNumbers.SayDuration(span, AssistantRussian)), Speak: true);
			}
			return new AssistantReply((flag3 ? AT("Фокус на ", "Focus for ") : AT("Перерыв на ", "Break for ")) + SpokenNumbers.SayDuration(span, AssistantRussian), Speak: false);
		}
		case IntentKind.TimerStop:
			if (!_timer.IsActive)
			{
				return new AssistantReply(AT("Таймер и так не идёт.", "No timer is running."), Speak: false);
			}
			_timer.Reset();
			ForEachModel(delegate(IslandModel m)
			{
				m.SetTimerRunning(running: false);
			});
			RefreshDesktopTile(WidgetTiles.Timer);
			return new AssistantReply(AT("Таймер остановлен", "Timer stopped"), Speak: false);
		case IntentKind.TimerPause:
			if (!_timer.IsActive)
			{
				return new AssistantReply(AT("Таймер не запущен.", "No timer is running."), Speak: false);
			}
			if (_timer.IsPaused)
			{
				_timer.Resume(totalSeconds);
			}
			else
			{
				_timer.Pause(totalSeconds);
			}
			ForEachModel(delegate(IslandModel m)
			{
				m.SetTimerRunning(_timer.IsActive);
			});
			RefreshDesktopTile(WidgetTiles.Timer);
			return new AssistantReply(_timer.IsPaused ? AT("Таймер на паузе", "Timer paused") : AT("Таймер продолжается", "Timer resumed"), Speak: false);
		case IntentKind.Reminder:
		case IntentKind.Alarm:
		{
			if (!intent.When.HasValue)
			{
				return new AssistantReply(AT("Не понял, когда напомнить.", "I didn't catch when."), Speak: true, Ok: false);
			}
			DateTimeOffset value = intent.When.Value;
			string text2 = ((intent.Text.Length > 0) ? intent.Text : AT("Напоминание", "Reminder"));
			if (intent.Kind == IntentKind.Alarm)
			{
				text2 = AT("Будильник", "Alarm");
			}
			_reminders.Add(text2, value);
			SaveReminders();
			ScheduleReminderWake();
			Wake();
			TimeSpan timeSpan = value - DateTimeOffset.Now;
			string text3 = value.ToString("HH:mm", CultureInfo.InvariantCulture);
			string text4 = ((timeSpan.TotalMinutes < 60.0 && intent.Kind == IntentKind.Reminder) ? (AT("через ", "in ") + SpokenNumbers.SayDuration(timeSpan + TimeSpan.FromSeconds(20.0), AssistantRussian)) : ((value.Date > DateTimeOffset.Now.Date) ? (AT("завтра в ", "tomorrow at ") + text3) : (AT("в ", "at ") + text3)));
			return (intent.Kind == IntentKind.Alarm) ? new AssistantReply(AT("Будильник ", "Alarm ") + text4, Speak: true) : new AssistantReply(AT("Напомню ", "I'll remind you ") + text4 + ": " + text2, Speak: true);
		}
		case IntentKind.NightLightOn:
		case IntentKind.NightLightOff:
		{
			bool flag4 = intent.Kind == IntentKind.NightLightOn;
			if (!NightLight.IsAvailable)
			{
				return new AssistantReply(AT("Ночной свет на этом ПК недоступен.", "Night light isn't available on this PC."), Speak: true, Ok: false);
			}
			if (NightLight.IsOn() != flag4)
			{
				bool? flag5 = NightLight.Toggle();
				if (flag5.HasValue)
				{
					_nightLightOn = flag5 == true;
				}
			}
			return new AssistantReply(flag4 ? AT("Ночной свет включён", "Night light on") : AT("Ночной свет выключен", "Night light off"), Speak: false);
		}
		case IntentKind.FocusAssistOn:
		case IntentKind.FocusAssistOff:
		{
			bool flag6 = intent.Kind == IntentKind.FocusAssistOn;
			if (!FocusAssist.IsAvailable)
			{
				return new AssistantReply(AT("Режим «Не беспокоить» недоступен.", "Do not disturb isn't available."), Speak: true, Ok: false);
			}
			if (FocusAssist.IsOn() != flag6)
			{
				bool? flag7 = FocusAssist.Toggle();
				if (flag7.HasValue)
				{
					_focusOn = flag7 == true;
				}
			}
			return new AssistantReply(flag6 ? AT("Не беспокоить: включено", "Do not disturb on") : AT("Не беспокоить: выключено", "Do not disturb off"), Speak: false);
		}
		case IntentKind.WifiOn:
		case IntentKind.WifiOff:
		case IntentKind.BluetoothOn:
		case IntentKind.BluetoothOff:
		{
			bool flag8 = intent.Kind == IntentKind.WifiOn || intent.Kind == IntentKind.WifiOff;
			bool flag9 = intent.Kind == IntentKind.WifiOn || intent.Kind == IntentKind.BluetoothOn;
			RadioSwitch radioSwitch = (flag8 ? _wifi : _radio);
			string text5 = (flag8 ? "Wi-Fi" : "Bluetooth");
			if (!radioSwitch.IsAvailable)
			{
				return new AssistantReply(text5 + AT(" на этом ПК недоступен.", " isn't available on this PC."), Speak: true, Ok: false);
			}
			if (radioSwitch.IsOn != flag9)
			{
				radioSwitch.Toggle();
			}
			return new AssistantReply(text5 + (flag9 ? AT(" включён", " on") : AT(" выключен", " off")), Speak: false);
		}
		case IntentKind.PowerMode:
		{
			string text6 = intent.Text switch
			{
				"efficiency" => "Best power efficiency",
				"performance" => "Best performance",
				_ => "Balanced",
			};
			if (!Moku.Services.PowerMode.Set(text6))
			{
				return new AssistantReply((text6 == "Best power efficiency") ? AT("Windows разрешает энергосбережение только от батареи.", "Windows only allows that on battery.") : AT("Windows не переключила режим.", "Windows refused that mode."), Speak: true, Ok: false);
			}
			_powerModeName = Moku.Services.PowerMode.Current() ?? "";
			return new AssistantReply(intent.Text switch
			{
				"efficiency" => AT("Режим энергосбережения", "Power saving mode"),
				"performance" => AT("Режим производительности", "Best performance"),
				_ => AT("Сбалансированный режим", "Balanced mode"),
			}, Speak: false);
		}
		case IntentKind.Screenshot:
			TakeScreenshot();
			return new AssistantReply(AT("Скриншот сохранён", "Screenshot saved"), Speak: false);
		case IntentKind.Time:
			return new AssistantReply(AT("Сейчас ", "It's ") + DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture), Speak: true);
		case IntentKind.Date:
		{
			CultureInfo provider = (AssistantRussian ? new CultureInfo("ru-RU") : new CultureInfo("en-US"));
			return new AssistantReply(AT("Сегодня ", "Today is ") + DateTime.Now.ToString(AssistantRussian ? "dddd, d MMMM" : "dddd, MMMM d", provider), Speak: true);
		}
		case IntentKind.Weather:
			return WeatherReply(intent.Tomorrow);
		case IntentKind.TimerStatus:
		{
			if (!_timer.IsActive)
			{
				return new AssistantReply(AT("Таймер не запущен.", "No timer is running."), Speak: true);
			}
			TimeSpan span2 = TimeSpan.FromSeconds(Math.Max(0.0, _timer.Remaining(totalSeconds)));
			string text7 = ((_timer.Phase == TimerPhase.Break) ? AT("до конца перерыва", "of the break") : AT("до перерыва", "until the break"));
			string text8 = ((span2.TotalMinutes >= 1.0) ? SpokenNumbers.SayDuration(span2, AssistantRussian) : (AssistantRussian ? "меньше минуты" : "under a minute"));
			return new AssistantReply(AssistantRussian ? ("Осталось " + text8 + " " + text7 + (_timer.IsPaused ? " (на паузе)" : "")) : (text8 + " left " + text7 + (_timer.IsPaused ? " (paused)" : "")), Speak: true);
		}
		case IntentKind.Lock:
			After(700, delegate
			{
				if (!LockWorkStation())
				{
					Log.Write("Assistant: LockWorkStation failed");
				}
			});
			return new AssistantReply(AT("Блокирую компьютер", "Locking the PC"), Speak: false);
		case IntentKind.ScreenOff:
			After(900, delegate
			{
				PostMessage(new IntPtr(65535), 274u, new IntPtr(61808), new IntPtr(2));
			});
			return new AssistantReply(AT("Выключаю экран — шевельните мышью, чтобы вернуть", "Turning the screen off — move the mouse to wake it"), Speak: false);
		default:
			return new AssistantReply(AT("Эту команду я пока не умею.", "I can't do that one yet."), Speak: true, Ok: false);
		}
	}

	private AssistantReply WeatherReply(bool tomorrow)
	{
		WeatherSnapshot snapshot = _weather.Snapshot;
		if (!snapshot.HasData)
		{
			return new AssistantReply(AT("Погода ещё не загружена: добавьте виджет погоды или город в настройках.", "No weather yet: add the weather widget or a city in settings."), Speak: true, Ok: false);
		}
		string text = (snapshot.Fahrenheit ? "°F" : "°");
		string text2 = WeatherWords(snapshot.Code, snapshot.Icon);
		string text3 = AT($"{snapshot.Place}: сейчас {Math.Round(snapshot.Temperature)}{text}, {text2}. Днём до {Math.Round(snapshot.High)}{text}, ночью {Math.Round(snapshot.Low)}{text}.", $"{snapshot.Place}: {Math.Round(snapshot.Temperature)}{text} now, {text2}. High {Math.Round(snapshot.High)}{text}, low {Math.Round(snapshot.Low)}{text}.");
		if (tomorrow)
		{
			text3 = AT("Прогноз на завтра я пока не знаю. ", "I don't have tomorrow's forecast yet. ") + text3;
		}
		return new AssistantReply(text3, Speak: true);
	}

	private string WeatherWords(int code, WeatherIcon icon)
	{
		if (code >= 0)
		{
			switch (code)
			{
			case 0:
				return AT("ясно", "clear");
			case 1:
			case 2:
				return AT("переменная облачность", "partly cloudy");
			case 3:
				return AT("пасмурно", "overcast");
			case 45:
			case 48:
				return AT("туман", "fog");
			case 51:
			case 53:
			case 55:
			case 56:
			case 57:
				return AT("морось", "drizzle");
			case 61:
			case 63:
			case 66:
			case 80:
			case 81:
				return AT("дождь", "rain");
			case 65:
			case 67:
			case 82:
				return AT("сильный дождь", "heavy rain");
			case 71:
			case 73:
			case 77:
			case 85:
				return AT("снег", "snow");
			case 75:
			case 86:
				return AT("сильный снег", "heavy snow");
			case 95:
			case 96:
			case 99:
				return AT("гроза", "thunderstorm");
			}
		}
		return icon switch
		{
			WeatherIcon.Sun => AT("ясно", "clear"),
			WeatherIcon.Moon => AT("ясно", "clear"),
			WeatherIcon.PartlyCloudy => AT("переменная облачность", "partly cloudy"),
			WeatherIcon.PartlyCloudyNight => AT("переменная облачность", "partly cloudy"),
			WeatherIcon.Fog => AT("туман", "fog"),
			WeatherIcon.Rain => AT("дождь", "rain"),
			WeatherIcon.Snow => AT("снег", "snow"),
			WeatherIcon.Storm => AT("гроза", "thunderstorm"),
			_ => AT("облачно", "cloudy"),
		};
	}

	private async Task<AssistantReply> RatesReply(string spec)
	{
		string[] array = spec.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		string from = ((array.Length != 0) ? array[0] : "USD");
		string against = ((array.Length > 1) ? array[1] : (AssistantRussian ? "RUB" : "USD"));
		if (from == against)
		{
			against = ((from == "USD") ? "EUR" : "USD");
		}
		double? rate = _rates.Snapshot.Rate(from, against);
		if (!rate.HasValue)
		{
			try
			{
				rate = await FetchRate(from, against).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (Exception ex)
			{
				Log.Write("Assistant: rate " + from + "/" + against + " failed: " + ex.Message);
			}
		}
		if (!rate.HasValue)
		{
			return new AssistantReply(AT("Не удалось узнать курс ", "Couldn't get the rate for ") + from + ".", Speak: true, Ok: false);
		}
		CultureInfo provider = (AssistantRussian ? new CultureInfo("ru-RU") : CultureInfo.InvariantCulture);
		string text = rate.Value.ToString((rate.Value >= 1000.0) ? "N0" : "N2", provider);
		string text2 = against switch
		{
			"RUB" => " ₽",
			"USD" => " $",
			"EUR" => " €",
			_ => " " + against,
		};
		string text3 = CurrencyName(from);
		return new AssistantReply(text3 + " — " + text + text2, Speak: true);
	}

	private string CurrencyName(string code)
	{
		if (!AssistantRussian)
		{
			return "1 " + code;
		}
		return code switch
		{
			"USD" => "Доллар",
			"EUR" => "Евро",
			"CNY" => "Юань",
			"GBP" => "Фунт",
			"JPY" => "Иена",
			"KZT" => "Тенге",
			"TRY" => "Лира",
			"BTC" => "Биткоин",
			"ETH" => "Эфир",
			"CHF" => "Франк",
			_ => code,
		};
	}

	private static async Task<double?> FetchRate(string from, string against)
	{
		if (from == "BTC" || from == "ETH")
		{
			string text = ((from == "BTC") ? "bitcoin" : "ethereum");
			string vs = against.ToLowerInvariant();
			using JsonDocument jsonDocument = JsonDocument.Parse(await RatesHttp.GetStringAsync("https://api.coingecko.com/api/v3/simple/price?ids=" + text + "&vs_currencies=" + vs).ConfigureAwait(continueOnCapturedContext: false));
			if (jsonDocument.RootElement.TryGetProperty(text, out var value) && value.TryGetProperty(vs, out var value2))
			{
				return value2.GetDouble();
			}
			return null;
		}
		if (against == "RUB" || from == "RUB")
		{
			using JsonDocument jsonDocument2 = JsonDocument.Parse(await RatesHttp.GetStringAsync("https://www.cbr-xml-daily.ru/daily_json.js").ConfigureAwait(continueOnCapturedContext: false));
			JsonElement property = jsonDocument2.RootElement.GetProperty("Valute");
			double? num = Rub(from);
			double? num2 = Rub(against);
			if (num.HasValue && num2.HasValue && num2.Value > 0.0)
			{
				return num.Value / num2.Value;
			}
			return null;
			double? Rub(string code)
			{
				if (code == "RUB")
				{
					return 1.0;
				}
				if (property.TryGetProperty(code, out var value3))
				{
					return value3.GetProperty("Value").GetDouble() / value3.GetProperty("Nominal").GetDouble();
				}
				return null;
			}
		}
		using JsonDocument jsonDocument3 = JsonDocument.Parse(await RatesHttp.GetStringAsync("https://api.frankfurter.dev/v1/latest?base=" + from + "&symbols=" + against).ConfigureAwait(continueOnCapturedContext: false));
		if (jsonDocument3.RootElement.TryGetProperty("rates", out var value4) && value4.TryGetProperty(against, out var value5))
		{
			return value5.GetDouble();
		}
		return null;
	}

	private const string KinopoiskTop = "https://www.kinopoisk.ru/lists/movies/top250/";

	/// <summary>An app Moku just opened or focused: keys and window commands wait for its window first.</summary>
	private sealed record LaunchMark(string[] Processes, DateTime Until);

	private LaunchMark? _assistantLaunch;

	private AssistantReply OpenAppReply(string spoken, string browser = "")
	{
		return Open(spoken, browser).Reply;
	}

	/// <summary>
	/// Opens an app, site or folder; an app that already has a window is brought forward instead of started
	/// twice. <paramref name="browser"/> (a catalog id) opens a site in that browser.
	/// </summary>
	private (AssistantReply Reply, AppFinder.AppTarget? Target) Open(string spoken, string browser)
	{
		if (spoken.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
		{
			OpenWeb(spoken, browser);
			MarkLaunch(BrowserFor(browser)?.Processes);
			string label = ((spoken == KinopoiskTop) ? AT("топ-250 Кинопоиска", "the Kinopoisk top 250") : (Uri.TryCreate(spoken, UriKind.Absolute, out Uri? uri) ? uri.Host : spoken));
			return (new AssistantReply(AT("Открываю ", "Opening ") + label, Speak: false), null);
		}
		IReadOnlyList<(string, string)> slots = ((IAssistantHost)this).LaunchSlotList();
		AppFinder.AppTarget? appTarget = AppFinder.Locate(spoken, slots);
		if (appTarget == null)
		{
			return (new AssistantReply(AT("Не нашёл приложение «", "Couldn't find \"") + spoken + AT("».", "\"."), Speak: true, Ok: false), null);
		}
		CatalogApp? app = appTarget.App;
		if (app != null && !appTarget.IsWeb && app.Id != "explorer" && app.Processes.Length > 0)
		{
			List<DesktopControl.AppWindow> list = DesktopControl.WindowsOf(app);
			if (list.Count > 0)
			{
				DesktopControl.Activate(list[0].Handle);
				MarkLaunch(app.Processes);
				return (new AssistantReply(AT("Переключаю на ", "Switching to ") + appTarget.Label, Speak: false), appTarget);
			}
		}
		try
		{
			if (appTarget.IsWeb)
			{
				OpenWeb((appTarget.Target == "browser") ? (AssistantRussian ? "https://ya.ru" : "https://www.google.com") : appTarget.Target, browser);
				MarkLaunch(BrowserFor(browser)?.Processes);
			}
			else
			{
				string target = appTarget.Target;
				WindowSwitch.LetClickedAppTakeFocus();
				Process.Start(new ProcessStartInfo(target)
				{
					UseShellExecute = true,
					// OBS and friends look for their files next to the exe.
					WorkingDirectory = ((Path.IsPathRooted(target) && File.Exists(target)) ? (Path.GetDirectoryName(target) ?? "") : "")
				})?.Dispose();
				MarkLaunch(app?.Processes ?? (target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? new string[1] { Path.GetFileNameWithoutExtension(target) } : null));
			}
			string text = ((appTarget.IsWeb && app != null && !app.Is(AppTraits.Site) && app.Id != "browser") ? AT(" (сайт: приложение не нашёл)", " (the website: the app isn't installed)") : "");
			return (new AssistantReply(AT("Открываю ", "Opening ") + appTarget.Label + text, Speak: false), appTarget);
		}
		catch (Exception ex)
		{
			return (new AssistantReply(AT("Не получилось открыть ", "Couldn't open ") + appTarget.Label + ": " + ex.Message, Speak: true, Ok: false), appTarget);
		}
	}

	/// <summary>A page in the given browser (catalog id), else as the assistant settings say (their browser and profile).</summary>
	private void OpenWeb(string url, string browser)
	{
		CatalogApp? catalogApp = ((browser.Length > 0) ? AppCatalog.ById(browser) : null);
		if (catalogApp != null && catalogApp.Id != PreferredBrowser()?.Id && !url.Contains('"'))
		{
			string? text = AppFinder.Resolve(catalogApp, Array.Empty<(string, string)>());
			if (text != null && text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			{
				try
				{
					Process.Start(new ProcessStartInfo(text, "\"" + url + "\"")
					{
						UseShellExecute = true
					})?.Dispose();
					return;
				}
				catch (Exception ex)
				{
					Log.Write("Assistant: " + catalogApp.Id + " did not open " + url + ": " + ex.Message);
				}
			}
		}
		WebSearch.Open(AssistantPrefs, url);
	}

	/// <summary>The browser pages open in: the one picked in the assistant settings, else Windows' default, else the first installed.</summary>
	private CatalogApp? PreferredBrowser()
	{
		string? text = AssistantPrefs.Browser switch
		{
			"chrome" => "chrome",
			"edge" => "edge",
			"firefox" => "firefox",
			"brave" => "brave",
			"yandex" => "yandexbrowser",
			_ => null,
		};
		CatalogApp? catalogApp = ((text != null) ? AppCatalog.ById(text) : null) ?? AppCatalog.DefaultBrowser();
		if (catalogApp != null)
		{
			return catalogApp;
		}
		string[] array = new string[8] { "chrome", "edge", "firefox", "yandexbrowser", "opera", "operagx", "brave", "vivaldi" };
		foreach (string id in array)
		{
			CatalogApp? catalogApp2 = AppCatalog.ById(id);
			if (catalogApp2 != null && AppFinder.Installed(catalogApp2))
			{
				return catalogApp2;
			}
		}
		return null;
	}

	private CatalogApp? BrowserFor(string browser)
	{
		if (browser.Length <= 0)
		{
			return PreferredBrowser();
		}
		return AppCatalog.ById(browser);
	}

	private void MarkLaunch(IReadOnlyList<string>? processes)
	{
		if (processes != null && processes.Count != 0)
		{
			Volatile.Write(ref _assistantLaunch, new LaunchMark(processes.ToArray(), DateTime.UtcNow.AddSeconds(8.0)));
		}
	}

	/// <summary>
	/// Before keys or a window command: if Moku has just opened an app («открой телеграм и вставь»), wait until its
	/// window shows (up to 8 s) and is in front; otherwise a short pause so focus settles.
	/// </summary>
	private async Task SettleForInput()
	{
		LaunchMark? mark = Interlocked.Exchange(ref _assistantLaunch, null);
		if (mark != null)
		{
			while (DateTime.UtcNow < mark.Until)
			{
				List<DesktopControl.AppWindow> list = DesktopControl.WindowsOf(mark.Processes);
				if (list.Count > 0)
				{
					nint front = DesktopControl.Foreground();
					if (!list.Any((DesktopControl.AppWindow w) => w.Handle == front))
					{
						DesktopControl.Activate(list[0].Handle);
					}
					await Task.Delay(400).ConfigureAwait(continueOnCapturedContext: false);
					return;
				}
				await Task.Delay(150).ConfigureAwait(continueOnCapturedContext: false);
			}
		}
		await Task.Delay(120).ConfigureAwait(continueOnCapturedContext: false);
	}

	/// <summary>
	/// «стоп»: every media session that plays is paused (music, video, a browser tab). With nothing playing a
	/// spoken «стоп» only closes Moku (the empty reply below is dismissed); a tool's or a chain's never does.
	/// </summary>
	private async Task<AssistantReply> StopReply(bool mayDismiss)
	{
		int num = await MediaKeys.PauseAll().ConfigureAwait(continueOnCapturedContext: false);
		if (num > 0)
		{
			return new AssistantReply(AT("Всё на паузе", "Paused"), Speak: false);
		}
		MediaSnapshot snapshot = _media.Snapshot;
		if (snapshot.HasSession && snapshot.IsPlaying)
		{
			_media.TogglePlayPause();
			return new AssistantReply(AT("Всё на паузе", "Paused"), Speak: false);
		}
		if (mayDismiss)
		{
			DismissSoon();
			return new AssistantReply("", Speak: false);
		}
		return new AssistantReply(AT("Сейчас ничего не играет.", "Nothing is playing."), Speak: false);
	}

	/// <summary>
	/// Closes Moku's card once the controller has shown the empty reply of a «стоп» with nothing to stop. Guarded:
	/// only an answer card with no text is closed, and only within two seconds.
	/// </summary>
	private void DismissSoon()
	{
		Task.Run(async delegate
		{
			for (int i = 0; i < 20; i++)
			{
				await Task.Delay(100).ConfigureAwait(continueOnCapturedContext: false);
				AssistantView view = AssistantHub.View;
				if (!view.Active)
				{
					break;
				}
				if ((view.Phase == AssistantPhase.Answering || view.Phase == AssistantPhase.FollowUp) && view.Answer.Length == 0)
				{
					OnLoop(delegate
					{
						AssistantView view2 = AssistantHub.View;
						if ((view2.Phase == AssistantPhase.Answering || view2.Phase == AssistantPhase.FollowUp) && view2.Answer.Length == 0)
						{
							_assistant?.Cancel();
						}
					});
					break;
				}
			}
		});
	}

	/// <summary>«пауза»: the island's player, or else whatever other app plays.</summary>
	private async Task<AssistantReply> PauseReply()
	{
		MediaSnapshot snapshot = _media.Snapshot;
		if (snapshot.HasSession && snapshot.IsPlaying)
		{
			_media.TogglePlayPause();
			return new AssistantReply(AT("Пауза", "Paused"), Speak: false);
		}
		if (await MediaKeys.PauseAll().ConfigureAwait(continueOnCapturedContext: false) > 0)
		{
			return new AssistantReply(AT("Пауза", "Paused"), Speak: false);
		}
		return new AssistantReply(AT("Сейчас ничего не играет.", "Nothing is playing."), Speak: true, Ok: false);
	}

	/// <summary>The catalog app a spoken name means, with «браузер» read as the browser pages open in.</summary>
	private CatalogApp? AppNamed(string spoken)
	{
		CatalogApp? catalogApp = AppCatalog.Find(spoken);
		if (catalogApp?.Id == "browser")
		{
			return PreferredBrowser() ?? catalogApp;
		}
		return catalogApp;
	}

	/// <summary>
	/// «закрой телеграм»: its windows are asked to close (the app may ask to save). «убей» / «принудительно» end
	/// its processes. A site closes its tab; the Explorer only its folder windows; Steam quits through steam://exit.
	/// </summary>
	private async Task<AssistantReply> CloseAppReply(string spoken, bool force)
	{
		bool assistantRussian = AssistantRussian;
		CatalogApp? app = AppNamed(spoken);
		string label = app?.Label(assistantRussian) ?? spoken;
		if (app != null && app.Is(AppTraits.Site))
		{
			List<DesktopControl.AppWindow> list = DesktopControl.SiteTabs(app);
			if (list.Count == 0)
			{
				return new AssistantReply(AT("Не вижу открытой вкладки ", "I don't see a tab of ") + label + ".", Speak: true, Ok: false);
			}
			DesktopControl.Activate(list[0].Handle);
			await Task.Delay(300).ConfigureAwait(continueOnCapturedContext: false);
			return DesktopControl.Press("ctrl+w") ? new AssistantReply(AT("Закрываю вкладку ", "Closing the tab of ") + label, Speak: false) : new AssistantReply(AT("Не получилось закрыть вкладку.", "Couldn't close the tab."), Speak: true, Ok: false);
		}
		if (app?.Id == "explorer")
		{
			if (force)
			{
				return new AssistantReply(AT("Проводник принудительно не закрываю. Если он завис, скажите «перезапусти проводник».", "I don't force-close Explorer. If it hangs, say \"restart Explorer\"."), Speak: true, Ok: false);
			}
			return (DesktopControl.CloseWindows(DesktopControl.WindowsOf(app)) > 0) ? new AssistantReply(AT("Закрываю окна проводника", "Closing Explorer windows"), Speak: false) : new AssistantReply(AT("Окон проводника нет.", "No Explorer windows are open."), Speak: true);
		}
		List<DesktopControl.AppWindow> windows = ((app != null) ? DesktopControl.WindowsOf(app) : DesktopControl.WindowsLike(spoken));
		if (app == null && windows.Count > 0)
		{
			label = windows[0].Process;
		}
		List<Process> processes = ((app != null) ? DesktopControl.ProcessesOf(app) : ProcessesOf(windows));
		try
		{
			if (windows.Count == 0 && processes.Count == 0)
			{
				return new AssistantReply(label + AT(" не запущен.", " isn't running."), Speak: true, Ok: false);
			}
			if (force)
			{
				int num = DesktopControl.Kill(processes);
				return (num > 0) ? new AssistantReply(AT("Завершаю ", "Ending ") + label, Speak: false) : new AssistantReply(AT("Не получилось завершить ", "Couldn't end ") + label + ".", Speak: true, Ok: false);
			}
			if (app?.Exit != null && processes.Count > 0)
			{
				Process.Start(new ProcessStartInfo(app.Exit)
				{
					UseShellExecute = true
				})?.Dispose();
				return new AssistantReply(AT("Закрываю ", "Closing ") + label, Speak: false);
			}
			if (windows.Count == 0)
			{
				return new AssistantReply(label + AT(" работает в фоне без окна. Скажите «закрой " + spoken + " принудительно», чтобы завершить.", " runs in the background without a window. Say \"force close " + spoken + "\" to end it."), Speak: true);
			}
			DesktopControl.CloseWindows(windows);
			if (app != null && app.Is(AppTraits.Tray))
			{
				await Task.Delay(1500).ConfigureAwait(continueOnCapturedContext: false);
				if (DesktopControl.IsRunning(app))
				{
					return new AssistantReply(AT("Окно " + label + " закрыто, сама программа осталась в трее. «Закрой " + spoken + " принудительно» завершит её.", label + "'s window is closed; it keeps running in the tray. \"Force close " + spoken + "\" ends it."), Speak: true);
				}
			}
			return new AssistantReply(AT("Закрываю ", "Closing ") + label, Speak: false);
		}
		finally
		{
			foreach (Process item in processes)
			{
				item.Dispose();
			}
		}
	}

	private static List<Process> ProcessesOf(IEnumerable<DesktopControl.AppWindow> windows)
	{
		List<Process> list = new List<Process>();
		foreach (int item in windows.Select((DesktopControl.AppWindow w) => w.Pid).Distinct())
		{
			try
			{
				list.Add(Process.GetProcessById(item));
			}
			catch (ArgumentException)
			{
			}
		}
		return list;
	}

	/// <summary>«переключись на телеграм»: its window comes forward; an app that isn't running is started.</summary>
	private AssistantReply FocusAppReply(string spoken)
	{
		CatalogApp? catalogApp = AppNamed(spoken);
		string text = catalogApp?.Label(AssistantRussian) ?? spoken;
		List<DesktopControl.AppWindow> list = ((catalogApp == null) ? DesktopControl.WindowsLike(spoken) : (catalogApp.Is(AppTraits.Site) ? DesktopControl.SiteTabs(catalogApp) : DesktopControl.WindowsOf(catalogApp)));
		if (list.Count == 0)
		{
			return OpenAppReply(spoken);
		}
		DesktopControl.Activate(list[0].Handle);
		MarkLaunch(new string[1] { list[0].Process });
		return new AssistantReply(AT("Переключаю на ", "Switching to ") + text, Speak: false);
	}

	/// <summary>
	/// «включи музыку в спотифае»: the player starts (or comes forward) and plays through its media session once
	/// it is up. With a track named, its search opens (in the app or on the site): the user picks the track.
	/// </summary>
	private async Task<AssistantReply> PlayInAppReply(string spoken, string query)
	{
		CatalogApp? app = AppNamed(spoken);
		if (app == null)
		{
			return OpenAppReply(spoken);
		}
		string label = app.Label(AssistantRussian);
		if (query.Length > 0)
		{
			string text = Uri.EscapeDataString(query);
			if (app.AppSearch != null && AppFinder.Installed(app))
			{
				try
				{
					Process.Start(new ProcessStartInfo(app.AppSearch.Replace("{q}", text))
					{
						UseShellExecute = true
					})?.Dispose();
					MarkLaunch(app.Processes);
					return new AssistantReply(AT("Открыла поиск «" + query + "» в " + label + ". Выберите трек: включить конкретную песню сама я не могу.", "Opened a search for \"" + query + "\" in " + label + ". Pick the track: I can't choose one myself."), Speak: true);
				}
				catch (Exception ex)
				{
					Log.Write("Assistant: " + app.Id + " search failed: " + ex.Message);
				}
			}
			if (app.WebSearch != null)
			{
				OpenWeb(app.WebSearch.Replace("{q}", text), "");
				return new AssistantReply(AT("Открыла поиск «" + query + "» на " + label + ". Выберите, что включить: сама выбрать не могу.", "Opened a search for \"" + query + "\" on " + label + ". Pick what to play: I can't choose it myself."), Speak: true);
			}
		}
		if (app.Is(AppTraits.Site))
		{
			OpenWeb(app.Web ?? "https://www.youtube.com", "");
			return new AssistantReply(AT("Открываю " + label + ". Выберите, что включить.", "Opening " + label + ". Pick what to play."), Speak: true);
		}
		var (assistantReply, appTarget) = Open(spoken, "");
		if (!assistantReply.Ok)
		{
			return assistantReply;
		}
		string text2 = ((query.Length > 0) ? AT(" Трек по названию выбрать не могу: играет то, что было.", " I can't pick a track by name: it plays what was there.") : "");
		if (appTarget != null && appTarget.IsWeb)
		{
			return new AssistantReply(AT("Открываю " + label + " в браузере. Нажмите плей: в браузере сама включить не могу.", "Opening " + label + " in the browser. Press play: I can't start it there."), Speak: true);
		}
		if (await MediaKeys.PlayIn(app, TimeSpan.FromSeconds(7.0)).ConfigureAwait(continueOnCapturedContext: false))
		{
			return new AssistantReply(AT("Включаю ", "Playing ") + label + text2, text2.Length > 0);
		}
		return new AssistantReply(AT("Открыла " + label + ". Нажмите плей: сама запустить воспроизведение не получилось.", "Opened " + label + ". Press play: I couldn't start playback."), Speak: true);
	}

	/// <summary>One combination from the allowed list, in the window in front (after an app Moku just opened shows up).</summary>
	private async Task<AssistantReply> HotkeyReply(string combo)
	{
		await SettleForInput().ConfigureAwait(continueOnCapturedContext: false);
		if (!DesktopControl.IsAllowed(combo))
		{
			return new AssistantReply(AT("Эту клавишу я не нажимаю.", "I don't press that key."), Speak: true, Ok: false);
		}
		if (!DesktopControl.Press(combo))
		{
			return new AssistantReply(AT("Windows не дала нажать клавиши.", "Windows refused the key press."), Speak: true, Ok: false);
		}
		return new AssistantReply(KeyWords(DesktopControl.Canonical(combo)), Speak: false);
	}

	private string KeyWords(string combo)
	{
		return combo switch
		{
			"ctrl+c" => AT("Копирую", "Copied"),
			"ctrl+v" => AT("Вставляю", "Pasted"),
			"ctrl+x" => AT("Вырезаю", "Cut"),
			"ctrl+a" => AT("Выделяю всё", "Selected all"),
			"ctrl+z" => AT("Отменяю", "Undone"),
			"ctrl+y" => AT("Повторяю", "Redone"),
			"ctrl+s" => AT("Сохраняю", "Saved"),
			"alt+tab" => AT("Переключаю окно", "Switched window"),
			"win+d" => AT("Рабочий стол", "Desktop"),
			"win+m" => AT("Сворачиваю всё", "Minimized everything"),
			"win+shift+m" => AT("Возвращаю окна", "Windows restored"),
			"ctrl+t" => AT("Новая вкладка", "New tab"),
			"ctrl+w" => AT("Закрываю вкладку", "Tab closed"),
			"ctrl+shift+t" => AT("Возвращаю вкладку", "Tab reopened"),
			"f5" => AT("Обновляю", "Refreshed"),
			"pagedown" => AT("Листаю вниз", "Scrolled down"),
			"pageup" => AT("Листаю вверх", "Scrolled up"),
			"win+space" => AT("Меняю раскладку", "Switched the layout"),
			_ => AT("Нажимаю ", "Pressed ") + combo,
		};
	}

	/// <summary>Minimize / maximize / restore / close: the named app's windows, else the window in front.</summary>
	private async Task<AssistantReply> WindowReply(string action, string spoken)
	{
		await SettleForInput().ConfigureAwait(continueOnCapturedContext: false);
		List<DesktopControl.AppWindow> list;
		string text;
		if (spoken.Length > 0)
		{
			CatalogApp? catalogApp = AppNamed(spoken);
			text = catalogApp?.Label(AssistantRussian) ?? spoken;
			list = ((catalogApp != null) ? DesktopControl.WindowsOf(catalogApp) : DesktopControl.WindowsLike(spoken));
			if (list.Count == 0)
			{
				return new AssistantReply(text + AT(" не открыт.", " isn't open."), Speak: true, Ok: false);
			}
		}
		else
		{
			nint front = DesktopControl.Foreground();
			DesktopControl.AppWindow? appWindow = ((front == 0 || DesktopControl.IsShell(front)) ? null : DesktopControl.Windows().FirstOrDefault((DesktopControl.AppWindow w) => w.Handle == front));
			if (appWindow == null)
			{
				return new AssistantReply(AT("Не вижу активного окна.", "There's no window in front."), Speak: true, Ok: false);
			}
			list = new List<DesktopControl.AppWindow> { appWindow };
			text = appWindow.Process;
		}
		switch (action)
		{
		case "minimize":
			foreach (DesktopControl.AppWindow item in list)
			{
				DesktopControl.Minimize(item.Handle);
			}
			return new AssistantReply(AT("Сворачиваю ", "Minimizing ") + text, Speak: false);
		case "maximize":
			DesktopControl.Activate(list[0].Handle);
			DesktopControl.Maximize(list[0].Handle);
			return new AssistantReply(AT("Разворачиваю ", "Maximizing ") + text, Speak: false);
		case "restore":
			DesktopControl.Activate(list[0].Handle);
			DesktopControl.Restore(list[0].Handle);
			return new AssistantReply(AT("Возвращаю окно ", "Restoring ") + text, Speak: false);
		case "close":
			return (DesktopControl.CloseWindows(list) > 0) ? new AssistantReply(AT("Закрываю ", "Closing ") + text, Speak: false) : new AssistantReply(AT("Это окно я не закрываю.", "I don't close that window."), Speak: true, Ok: false);
		default:
			return new AssistantReply(AT("Не знаю такого действия с окном.", "Unknown window action."), Speak: true, Ok: false);
		}
	}

	/// <summary>
	/// Screenshot chains: «сделай скриншот и скопируй» (new, on the clipboard), «скопируй скрин» (the last one of
	/// ten minutes, else a new one), «отправь скрин в телеграм» (on the clipboard and the messenger opened; the
	/// user picks the chat and pastes), «скриншот области» (the Snipping Tool's selection).
	/// </summary>
	private async Task<AssistantReply> ScreenshotReply(AssistantIntent intent)
	{
		string mode = intent.Text;
		if (mode == "area")
		{
			OnLoop(delegate
			{
				RequestShot(CaptureKind.Snip);
			});
			return new AssistantReply(AT("Выделите область экрана", "Select an area of the screen"), Speak: false);
		}
		DateTime now = DateTime.Now;
		string? path = mode switch
		{
			"copy-last" => DesktopControl.NewestScreenshot(now.AddMinutes(-10.0)),
			"copy-it" => DesktopControl.NewestScreenshot(now.AddMinutes(-3.0)),
			"send" => DesktopControl.NewestScreenshot(now.AddMinutes(-3.0)),
			_ => null,
		};
		if (path == null && mode == "copy-it")
		{
			// «скопируй его» with no fresh screenshot: copy what is selected.
			return await HotkeyReply("ctrl+c").ConfigureAwait(continueOnCapturedContext: false);
		}
		if (path == null)
		{
			DateTime since = now.AddSeconds(-1.0);
			OnLoop(TakeScreenshot);
			path = await DesktopControl.WaitForScreenshot(since, TimeSpan.FromSeconds(8.0)).ConfigureAwait(continueOnCapturedContext: false);
			if (path == null)
			{
				return new AssistantReply(AT("Скриншот не получился.", "The screenshot failed."), Speak: true, Ok: false);
			}
		}
		if (!(await DesktopControl.CopyImage(path).ConfigureAwait(continueOnCapturedContext: false)))
		{
			return new AssistantReply(AT("Скриншот сохранён, но скопировать его не вышло.", "The screenshot is saved, but copying it failed."), Speak: true, Ok: false);
		}
		if (!mode.StartsWith("send", StringComparison.Ordinal))
		{
			return new AssistantReply(AT("Скриншот скопирован", "Screenshot copied"), Speak: false);
		}
		CatalogApp? catalogApp = AppNamed(intent.Query);
		string text = catalogApp?.Label(AssistantRussian) ?? intent.Query;
		AssistantReply item = Open(intent.Query, "").Reply;
		if (!item.Ok)
		{
			return new AssistantReply(AT("Скриншот в буфере, но ", "The screenshot is on the clipboard, but ") + item.Text, Speak: true, Ok: false);
		}
		return new AssistantReply(AT("Скриншот в буфере, " + text + " открыт. Выберите чат и вставьте: Ctrl+V или скажите «вставь».", "The screenshot is on the clipboard and " + text + " is open. Pick a chat and paste: Ctrl+V or say \"paste\"."), Speak: true);
	}

	private async Task<AssistantReply> WaitReply(int? milliseconds)
	{
		await Task.Delay(Math.Clamp(milliseconds ?? 1000, 100, 5000)).ConfigureAwait(continueOnCapturedContext: false);
		return new AssistantReply(AT("Жду", "Waited"), Speak: false);
	}

	private AssistantReply ListAppsReply()
	{
		IReadOnlyList<string> readOnlyList = DesktopControl.OpenAppNames(AssistantRussian);
		if (readOnlyList.Count == 0)
		{
			return new AssistantReply(AT("Открытых окон нет.", "No app windows are open."), Speak: true);
		}
		return new AssistantReply(AT("Открыто: ", "Open: ") + string.Join(", ", readOnlyList), Speak: true);
	}

	private async Task<AssistantReply> RestartShellReply()
	{
		bool flag = await DesktopControl.RestartExplorer().ConfigureAwait(continueOnCapturedContext: false);
		return flag ? new AssistantReply(AT("Проводник перезапущен", "Explorer restarted"), Speak: false) : new AssistantReply(AT("Перезапустить проводник не получилось.", "Couldn't restart Explorer."), Speak: true, Ok: false);
	}

	/// <summary>«выключай шарманку»: every user app is asked to close, so each may ask to save. Nothing is killed.</summary>
	private AssistantReply CloseAllReply()
	{
		int num = DesktopControl.CloseAllApps();
		if (num == 0)
		{
			return new AssistantReply(AT("Закрывать нечего.", "Nothing to close."), Speak: true);
		}
		return new AssistantReply(AssistantRussian ? $"Закрываю {num} {SpokenNumbers.Plural(num, "программу", "программы", "программ")}. Если что-то не сохранено, они спросят." : $"Closing {num} app{((num == 1) ? "" : "s")}. Unsaved ones will ask first.", Speak: true);
	}

	/// <summary>«закругляемся, спать пора»: asks first; a yes runs <see cref="IntentKind.Shutdown"/>.</summary>
	private AssistantReply WindDownReply()
	{
		string text = AT("Выключаем компьютер?", "Shall I shut the computer down?");
		PendingConfirm.Ask(new AssistantIntent(IntentKind.Shutdown), text, AssistantHub.Now);
		return new AssistantReply(text, Speak: true);
	}

	/// <summary>The confirmed shutdown, with fixed arguments and 15 s of grace in which «отмена» stops it.</summary>
	private AssistantReply ShutdownReply()
	{
		try
		{
			using Process? process = Process.Start(new ProcessStartInfo("shutdown.exe")
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				ArgumentList = { "/s", "/t", "15" }
			});
		}
		catch (Exception ex)
		{
			return new AssistantReply(AT("Не получилось выключить: ", "Couldn't shut down: ") + ex.Message, Speak: true, Ok: false);
		}
		PendingConfirm.Grace(new AssistantIntent(IntentKind.ShutdownAbort), AssistantHub.Now, 20.0);
		return new AssistantReply(AT("Выключаю через 15 секунд. Скажите «отмена», чтобы остановить.", "Shutting down in 15 seconds. Say \"cancel\" to stop it."), Speak: true);
	}

	private AssistantReply ShutdownAbortReply()
	{
		PendingConfirm.Clear();
		try
		{
			using Process? process = Process.Start(new ProcessStartInfo("shutdown.exe")
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				ArgumentList = { "/a" }
			});
			if (process != null && process.WaitForExit(3000) && process.ExitCode == 1116)
			{
				return new AssistantReply(AT("Выключение и не планировалось.", "No shutdown was scheduled."), Speak: true);
			}
		}
		catch (Exception ex)
		{
			return new AssistantReply(AT("Не получилось отменить выключение: ", "Couldn't cancel the shutdown: ") + ex.Message, Speak: true, Ok: false);
		}
		return new AssistantReply(AT("Выключение отменено.", "Shutdown cancelled."), Speak: true);
	}

	private static readonly string[] MusicOrder = new string[6] { "yandexmusic", "spotify", "vkmusic", "aimp", "winamp", "foobar" };

	/// <summary>
	/// «хочу музыку»: names the player first («Открою Яндекс Музыку?»): one that is already up, else the first
	/// installed of Яндекс Музыка, Spotify, VK Музыка, AIMP, Winamp, foobar2000, else Яндекс Музыка in the browser.
	/// </summary>
	private AssistantReply WantMusicReply()
	{
		CatalogApp? catalogApp = null;
		bool flag = false;
		MediaSnapshot snapshot = _media.Snapshot;
		if (snapshot.HasSession)
		{
			CatalogApp? catalogApp2 = MediaKeys.AppOfSession(snapshot.AppId);
			if (catalogApp2 != null && catalogApp2.Is(AppTraits.Music))
			{
				catalogApp = catalogApp2;
				flag = true;
			}
		}
		if (catalogApp == null)
		{
			string[] musicOrder = MusicOrder;
			foreach (string id in musicOrder)
			{
				CatalogApp? catalogApp3 = AppCatalog.ById(id);
				if (catalogApp3 != null && AppFinder.Installed(catalogApp3))
				{
					catalogApp = catalogApp3;
					flag = true;
					break;
				}
			}
		}
		catalogApp ??= AppCatalog.ById("yandexmusic")!;
		string text = (AssistantRussian ? (AppCatalog.Accusative(catalogApp.NameRu.Contains("Музыка") ? catalogApp.NameRu : catalogApp.Name) + (flag ? "" : " в браузере")) : (catalogApp.Name + (flag ? "" : " in the browser")));
		string text2 = AT("Открою " + text + "?", "Open " + text + "?");
		PendingConfirm.Ask(new AssistantIntent(IntentKind.PlayInApp, null, null, null, catalogApp.Id), text2, AssistantHub.Now);
		return new AssistantReply(text2, Speak: true);
	}

	/// <summary>«хочу что-нибудь посмотреть»: «Открыть YouTube в Chrome?» (or the Kinopoisk top 250 for a film).</summary>
	private AssistantReply WantWatchReply(bool movie)
	{
		CatalogApp? catalogApp = PreferredBrowser();
		string text = (movie ? AT("топ-250 Кинопоиска", "the Kinopoisk top 250") : "YouTube");
		string text2 = ((catalogApp != null) ? AT("Открыть " + text + " в " + catalogApp.Name + "?", "Open " + text + " in " + catalogApp.Name + "?") : AT("Открыть " + text + "?", "Open " + text + "?"));
		PendingConfirm.Ask(new AssistantIntent(IntentKind.OpenApp, null, null, null, movie ? KinopoiskTop : "youtube")
		{
			Query = (catalogApp?.Id ?? "")
		}, text2, AssistantHub.Now);
		return new AssistantReply(text2, Speak: true);
	}

	private string BreakFun(string duration)
	{
		string[] array = (AssistantRussian ? new string[5]
		{
			"Перерыв на " + duration + "! Открываю YouTube, отдыхайте.",
			"Заслуженный отдых: " + duration + ". YouTube уже открывается.",
			"Кофе в руки, YouTube на экран. Перерыв " + duration + ".",
			"Время залипнуть! " + duration + " отдыха, открываю YouTube.",
			"Отдыхаем " + duration + ". Включаю YouTube, а за таймером я присмотрю."
		} : new string[3]
		{
			"Break time: " + duration + "! Opening YouTube.",
			"You've earned it: " + duration + " off. YouTube is on its way.",
			"Coffee in hand, YouTube on screen. Back in " + duration + "."
		});
		return array[Random.Shared.Next(array.Length)];
	}
}
