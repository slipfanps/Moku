using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using Moku.Localization;
using Moku.Services;
using Moku.Services.Assistant;

namespace Moku.Configuration;

/// <summary>
/// Settings → Assistant (Моку). Everything below the master switch is hidden while it is off. Keys are stored
/// DPAPI-protected; "Check" sends one tiny request; the speech models download with visible progress.
/// </summary>
internal static partial class SettingsWindow
{
	private static Grid? _assistantDownload;

	private static Button? _assistantDownloadButton;

	private static bool _assistantDownloadHooked;

	private static void AddAssistantPage(StackPanel page, Settings state, Action<Func<Settings, Settings>> update)
	{
		AssistantSettings a = (state.Assistant ?? AssistantSettings.For(state.Language)).Normalized();
		List<FrameworkElement> dependents = new List<FrameworkElement>();
		HashSet<FrameworkElement> advanced = new HashSet<FrameworkElement>();
		void Change(Func<AssistantSettings, AssistantSettings> change)
		{
			update((Settings s) => s with
			{
				Assistant = change((s.Assistant ?? AssistantSettings.For(s.Language)).Normalized())
			});
		}
		AssistantSettings Now()
		{
			return (_assistantState ?? a);
		}
		_assistantState = a;
		void Track(Func<AssistantSettings, AssistantSettings> change)
		{
			_assistantState = change(Now());
			Change(change);
		}
		// Off: nothing below the master switch shows (as on macOS). On: everything, except the
		// «Advanced…» sections until they are unfolded.
		void Show(bool on)
		{
			foreach (FrameworkElement item in dependents)
			{
				item.Visibility = ((!on || (advanced.Contains(item) && !_assistantAdvancedOpen)) ? Visibility.Collapsed : Visibility.Visible);
			}
		}
		void Add(string section, params UIElement[] rows)
		{
			TextBlock textBlock5 = Section(section);
			Border border = Group(rows);
			page.Children.Add(textBlock5);
			page.Children.Add(border);
			dependents.Add(textBlock5);
			dependents.Add(border);
		}
		Grid grid = Row("Voice assistant", "Commands by voice or hotkey, recognised on this PC.", a.Enabled, delegate(bool on)
		{
			Track((AssistantSettings x) => x with
			{
				Enabled = on
			});
			if (on)
			{
				update((Settings s) => s.Hotkeys.Any((HotkeyBinding h) => h.Action == HotkeyAction.Assistant && h.Gesture.Length > 0) ? s : (s with
				{
					Hotkeys = SetHotkey(s.Hotkeys, HotkeyAction.Assistant, "Ctrl+Alt+Space")
				}));
				if (!ModelStore.AllReady(Now().Language))
				{
					AssistantHub.StartDownload?.Invoke();
				}
			}
			Show(on);
			return on;
		});
		// Only shared builders here, so the page follows the window's look: a status goes into the
		// row's own subtitle (SetRowNote) instead of a hand-styled label beside the control.
		Button button = SmallButton("Download", delegate
		{
			AssistantHub.StartDownload?.Invoke();
		});
		Grid grid2 = RowShell("Speech models", "About 240 MB, once; no audio leaves this PC.", button);
		_assistantDownload = grid2;
		_assistantDownloadButton = button;
		RefreshAssistantDownload(Now().Language);
		if (!_assistantDownloadHooked)
		{
			_assistantDownloadHooked = true;
			AssistantHub.DownloadChanged += delegate
			{
				Grid assistantDownload = _assistantDownload;
				assistantDownload?.Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)delegate
				{
					RefreshAssistantDownload((_assistantState ?? AssistantSettings.Default).Language);
				});
			};
		}
		page.Children.Add(Group(grid, grid2));
		dependents.Add(grid2);
		Grid grid3 = ChoiceRow("How to call", "The name is listened for on this PC only.", new(string, string)[3]
		{
			("hotkey", "Hotkey"),
			("word", "Name"),
			("both", "Both")
		}, a.Activation, delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				Activation = key
			});
		});
		// The shared shortcut recorder, as on the Keys page: keycaps, Esc cancels, Backspace clears, and a
		// red line under it when another action already owns the keys.
		IReadOnlyList<HotkeyBinding> hotkeys = state.Hotkeys;
		FrameworkElement grid4 = ShortcutRow("Hotkey", Loc.T("Hotkey"), "", hotkeys.FirstOrDefault((HotkeyBinding h) => h.Action == HotkeyAction.Assistant)?.Gesture ?? "", delegate(string next)
		{
			if (next.Length > 0 && Moku.Core.Rules.HotkeyGesture.TryParse(next, out var wanted))
			{
				foreach (HotkeyBinding binding in hotkeys)
				{
					if (binding.Action != HotkeyAction.Assistant && Moku.Core.Rules.HotkeyGesture.TryParse(binding.Gesture, out var other) && other == wanted)
					{
						string owner = HotkeyAction.All.FirstOrDefault(((string Key, string Label) x) => x.Key == binding.Action).Label ?? binding.Action;
						return Loc.T("{0} is already used for “{1}”.", wanted.ToString(), Loc.T(owner));
					}
				}
			}
			hotkeys = SetHotkey(hotkeys, HotkeyAction.Assistant, next);
			update((Settings s) => s with
			{
				Hotkeys = SetHotkey(s.Hotkeys, HotkeyAction.Assistant, next)
			});
			return null;
		});
		Grid grid5 = Row("Keep listening after an answer", "Go on for 5 s without the name: “and tomorrow?”", a.FollowUp, delegate(bool on)
		{
			Track((AssistantSettings x) => x with
			{
				FollowUp = on
			});
			return on;
		});
		Add("Activation", grid3, grid4, grid5);
		List<(string, string)> list = new List<(string, string)> { ("", Loc.T("Same as Windows")) };
		try
		{
			using MMDeviceEnumerator mMDeviceEnumerator = new MMDeviceEnumerator();
			foreach (MMDevice item2 in mMDeviceEnumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
			{
				using (item2)
				{
					list.Add((item2.ID, item2.FriendlyName));
				}
			}
		}
		catch (Exception ex)
		{
			Log.Write("Assistant settings: microphones: " + ex.Message);
		}
		Grid grid6 = SelectRow("Microphone", "", list, a.Microphone, delegate(string id)
		{
			Track((AssistantSettings x) => x with
			{
				Microphone = id
			});
		});
		Grid grid7 = ChoiceRow("Language", "What you speak and the voice that answers.", new(string, string)[2]
		{
			("ru", "Русский"),
			("en", "English")
		}, a.Language, delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				Language = key,
				Voice = ""
			});
			RefreshAssistantDownload(key);
			if (Now().Enabled && !ModelStore.AllReady(key))
			{
				AssistantHub.StartDownload?.Invoke();
			}
		});
		Add("Microphone and language", grid6, grid7);
		List<(string, string)> list2 = new List<(string, string)> { ("none", Loc.T("None: system commands only")) };
		list2.AddRange(LlmProviders.All.Select((LlmProvider p) => (p.Key, (Loc.Current.Code == "ru") ? p.NameRu : p.Name)));
		Grid? providerRow = null;
		// One shared SecretRow per provider, so each shows its own "key saved" dots; only the chosen one is visible.
		Dictionary<string, Grid> keyRows = new Dictionary<string, Grid>(StringComparer.Ordinal);
		foreach (LlmProvider item in LlmProviders.All.Where((LlmProvider p) => p.NeedsKey))
		{
			string providerKey = item.Key;
			string stored0 = a.StoredKey(providerKey);
			keyRows[providerKey] = SecretRow("API key", KeyNote(stored0), stored0.Length > 0, delegate(string clear)
			{
				if (clear.Length != 0)
				{
					string stored = Secret.Protect(clear);
					Track((AssistantSettings x) => x.WithStoredKey(providerKey, stored));
					SetRowNote(keyRows[providerKey], KeyNote(stored));
				}
			});
		}
		Grid modelRow = TextRow("Model", "Empty: the provider's usual model.", a.Model, delegate(string text)
		{
			Track((AssistantSettings x) => x with
			{
				Model = text.Trim()
			});
		}, 220.0);
		Grid extraRow = TextRow("Folder ID", "The Yandex Cloud folder of the key (b1g…).", a.ProviderExtra, delegate(string text)
		{
			Track((AssistantSettings x) => x with
			{
				ProviderExtra = text.Trim()
			});
		}, 220.0);
		// Google Cloud: an express-mode key needs no project; a standard project key can name its project here.
		Grid projectRow = TextRow("Project ID", "Optional: the Google Cloud project of the key.", a.ProviderExtra, delegate(string text)
		{
			Track((AssistantSettings x) => x with
			{
				ProviderExtra = text.Trim()
			});
		}, 220.0);
		Grid? checkRow = null;
		Button checkButton = null;
		checkButton = SmallButton("Check", async delegate
		{
			AssistantSettings s = Now();
			LlmProvider llmProvider = LlmProviders.Find(s.Provider);
			if (llmProvider == null || AssistantHub.CheckProvider == null || checkRow == null)
			{
				return;
			}
			SetRowNote(checkRow, Loc.T("Checking…"));
			checkButton.IsEnabled = false;
			string text = Secret.Unprotect(s.StoredKey(s.Provider));
			string? error = await AssistantHub.CheckProvider(s, text).ConfigureAwait(continueOnCapturedContext: true);
			checkButton.IsEnabled = true;
			SetRowNote(checkRow, (error == null) ? Loc.T("Works.") : error);
		});
		checkRow = RowShell("Test the connection", "One short request with your key.", checkButton);
		Grid ollamaRow = SelectRow("Installed models", "", new(string, string)[1] { ("", Loc.T("Looking…")) }, a.Model, delegate(string m)
		{
			if (m.Length != 0)
			{
				Track((AssistantSettings x) => x with
				{
					Model = m
				});
				SetTextRow(modelRow, m);
			}
		});
		void ShowProvider(string key)
		{
			LlmProvider llmProvider = LlmProviders.Find(key);
			foreach (KeyValuePair<string, Grid> keyRow in keyRows)
			{
				keyRow.Value.Visibility = ((!(keyRow.Key == key)) ? Visibility.Collapsed : Visibility.Visible);
			}
			modelRow.Visibility = ((llmProvider == null) ? Visibility.Collapsed : Visibility.Visible);
			extraRow.Visibility = ((!(key == "yandex")) ? Visibility.Collapsed : Visibility.Visible);
			projectRow.Visibility = ((!(key == "vertex")) ? Visibility.Collapsed : Visibility.Visible);
			checkRow.Visibility = ((llmProvider == null) ? Visibility.Collapsed : Visibility.Visible);
			ollamaRow.Visibility = ((!(key == "ollama")) ? Visibility.Collapsed : Visibility.Visible);
			SetRowNote(checkRow, Loc.T("One short request with your key."));
			string text = ((llmProvider == null) ? Loc.T("Commands like “louder” or “focus for 25 minutes” work without any AI.") : (Loc.T(llmProvider.KeyHint) + ((!llmProvider.WorksFromRussia) ? (" " + Loc.T("Officially unavailable from Russia.")) : "") + " " + Loc.T("Default model: {0}.", llmProvider.DefaultModel)));
			if (providerRow != null)
			{
				SetRowNote(providerRow, text.Trim());
			}
			if (key == "ollama")
			{
				FillOllamaModels(ollamaRow, Now().Model);
			}
		}
		Grid grid8 = SelectRow("AI for questions", "System commands work without it.", list2, a.Provider, delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				Provider = key,
				Model = ""
			});
			SetTextRow(modelRow, "");
			ShowProvider(key);
		});
		providerRow = grid8;
		List<(string, string)> options = Personas.All.Select((Persona p) => (p.Key, (Loc.Current.Code == "ru") ? p.NameRu : p.Name)).ToList();
		Grid customPrompt = TextRow("Your persona", "Who Moku is, in your words.", a.PersonaPrompt, delegate(string text)
		{
			Track((AssistantSettings x) => x with
			{
				PersonaPrompt = text.Trim()
			});
		}, 260.0);
		Grid grid9 = SelectRow("Personality", "How Moku talks when the AI answers.", options, a.Persona, delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				Persona = key
			});
			customPrompt.Visibility = ((!(key == "custom")) ? Visibility.Collapsed : Visibility.Visible);
		});
		customPrompt.Visibility = ((!(a.Persona == "custom")) ? Visibility.Collapsed : Visibility.Visible);
		List<UIElement> answers = new List<UIElement> { grid8 };
		answers.AddRange(keyRows.Values);
		Grid banterRow = Row("Sharp tongue (18+)", "Snark and swearing; real distress is never joked about.", a.Banter, delegate(bool on)
		{
			Track((AssistantSettings x) => x with
			{
				Banter = on
			});
			return on;
		});
		answers.AddRange(new UIElement[8] { extraRow, projectRow, modelRow, ollamaRow, checkRow, grid9, customPrompt, banterRow });
		Add("Answers", answers.ToArray());
		ShowProvider(a.Provider);
		// Voice: where it is synthesised (Windows / on this PC / cloud), which voice (its licence in the
		// subtitle), its files with download progress, the cloud key and the speaking style.
		bool ru = Loc.Current.Code == "ru";
		VoiceGroup group0 = VoiceCatalog.GroupOf(a.VoiceEngine);
		Grid? voiceRow = null;
		Grid? filesRow = null;
		Grid? styleRow = null;
		Grid? pitchRow = null;
		Grid? listenRow = null;
		Button? filesButton = null;
		// A thin bar beside the Download button: the files can take minutes (Silero installs PyTorch).
		Border filesFill = new Border
		{
			Background = Accent,
			CornerRadius = new CornerRadius(2.0),
			HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
			Width = 0.0
		};
		Border filesBar = new Border
		{
			Width = 140.0,
			Height = 4.0,
			CornerRadius = new CornerRadius(2.0),
			Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(48, 128, 128, 128)),
			VerticalAlignment = System.Windows.VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
			Visibility = Visibility.Collapsed,
			Child = filesFill
		};
		Dictionary<string, Grid> cloudKeys = new Dictionary<string, Grid>(StringComparer.Ordinal);
		List<(string, string)> VoiceItems(VoiceGroup g)
		{
			return (from v in VoiceCatalog.InGroup(g, Now().Language)
				select (v.Key, v.Label(ru))).ToList();
		}
		VoiceOption Chosen()
		{
			AssistantSettings assistantSettings = Now();
			return VoiceCatalog.Resolve(assistantSettings.VoiceEngine, assistantSettings.Voice, assistantSettings.Language);
		}
		int speakersShown = VoiceStore.SpeakersVersion;
		void ShowVoice()
		{
			VoiceOption voiceOption = Chosen();
			if (voiceRow != null)
			{
				SetBriefNote(voiceRow, ru ? voiceOption.LicenseRu : voiceOption.License);
				// A Silero install lists the model's real speakers; show the list it found.
				ComboBox? comboBox0 = FindChild<ComboBox>(voiceRow);
				if (speakersShown != VoiceStore.SpeakersVersion && comboBox0 != null)
				{
					speakersShown = VoiceStore.SpeakersVersion;
					SetPopUpOptions(comboBox0, VoiceItems(VoiceCatalog.GroupOf(voiceOption.Engine)), voiceOption.Key);
				}
			}
			(string, long, long, string, string) voiceDownload = AssistantHub.VoiceDownload;
			bool downloading = voiceDownload.Item3 > 0;
			// A failure belongs to this voice, or to every voice of its engine (Silero voices share one install).
			bool failedHere = !downloading && voiceDownload.Item5.Length > 0 && (voiceDownload.Item1 == voiceOption.Key || voiceDownload.Item1.StartsWith(voiceOption.Engine + ":", StringComparison.Ordinal));
			if (filesRow != null && filesButton != null)
			{
				filesRow.Visibility = ((!VoiceCatalog.NeedsFiles(voiceOption)) ? Visibility.Collapsed : Visibility.Visible);
				if (downloading)
				{
					// One download at a time: show whichever is running, even after switching to another voice
					// (pressing Download again would do nothing until it ends).
					SetRowNote(filesRow, Loc.T("Downloading {0}: {1} of {2} MB", voiceDownload.Item4, voiceDownload.Item2 / 1048576, voiceDownload.Item3 / 1048576));
					filesButton.Visibility = Visibility.Collapsed;
					filesBar.Visibility = Visibility.Visible;
					filesFill.Width = filesBar.Width * Math.Clamp((double)voiceDownload.Item2 / (double)voiceDownload.Item3, 0.02, 1.0);
				}
				else if (VoiceStore.IsReady(voiceOption))
				{
					SetRowNote(filesRow, Loc.T("Ready"));
					filesButton.Visibility = Visibility.Collapsed;
					filesBar.Visibility = Visibility.Collapsed;
				}
				else
				{
					string text = (failedHere ? Loc.T("Download failed: {0}", voiceDownload.Item5) : (Loc.T("{0} MB to download", Math.Max(1L, VoiceStore.MissingBytes(voiceOption) / 1048576)) + ((voiceOption.Engine == VoiceCatalog.Silero) ? (" " + Loc.T("(Python and PyTorch for Silero, CPU only)")) : "")));
					SetRowNote(filesRow, text);
					filesButton.Visibility = Visibility.Visible;
					filesBar.Visibility = Visibility.Collapsed;
				}
			}
			// «Listen» pressed on a voice that had to download first: play it once it is ready.
			if (_assistantPreviewPending.Length > 0 && !downloading)
			{
				string assistantPreviewPending = _assistantPreviewPending;
				_assistantPreviewPending = "";
				if (assistantPreviewPending == voiceOption.Key && VoiceStore.IsReady(voiceOption))
				{
					PlayPreview();
				}
				else if (listenRow != null && assistantPreviewPending == voiceOption.Key)
				{
					SetRowNote(listenRow, failedHere ? Loc.T("The voice did not download, so there is nothing to play yet.") : "");
				}
			}
			foreach (KeyValuePair<string, Grid> cloudKey in cloudKeys)
			{
				cloudKey.Value.Visibility = ((!(cloudKey.Key == voiceOption.Engine)) ? Visibility.Collapsed : Visibility.Visible);
			}
			if (styleRow != null)
			{
				styleRow.Visibility = ((!(voiceOption.Engine == VoiceCatalog.OpenAi) && !(voiceOption.Engine == VoiceCatalog.Yandex)) ? Visibility.Collapsed : Visibility.Visible);
			}
			if (pitchRow != null)
			{
				pitchRow.Visibility = ((!(voiceOption.Engine == VoiceCatalog.OneCore)) ? Visibility.Collapsed : Visibility.Visible);
			}
		}
		// «Listen» plays the voice selected right now, with the speed, style and effect as set, or says why it
		// cannot. A voice still to download starts downloading and plays when it is ready.
		void PlayPreview()
		{
			VoiceOption voiceOption = Chosen();
			AssistantSettings assistantSettings = Now();
			switch (VoicePreview.Blocker(voiceOption, assistantSettings))
			{
			case PreviewBlock.Download:
				_assistantPreviewPending = voiceOption.Key;
				AssistantHub.StartVoiceDownload(voiceOption);
				if (listenRow != null)
				{
					SetRowNote(listenRow, Loc.T("{0} is not downloaded yet. Downloading it now; the sample plays when it is ready.", voiceOption.Label(ru)));
				}
				ShowVoice();
				break;
			case PreviewBlock.Key:
				if (listenRow != null)
				{
					SetRowNote(listenRow, Loc.T("{0} needs a key: paste it in the key row above.", voiceOption.Label(ru)));
				}
				break;
			default:
				_assistantPreviewPending = "";
				if (listenRow != null)
				{
					SetRowNote(listenRow, Loc.T("Getting {0} ready…", voiceOption.Label(ru)));
				}
				AssistantHub.PreviewVoice?.Invoke(assistantSettings, (assistantSettings.Language == "en") ? VoicePreview.SampleEn : VoicePreview.SampleRu);
				break;
			}
		}
		Grid sourceRow = ChoiceRow("Voice source", "Windows voices need nothing; others download or need a key.", new(string, string)[3]
		{
			("system", "System voices"),
			("local", "On this PC"),
			("cloud", "Cloud")
		}, group0 switch
		{
			VoiceGroup.Local => "local",
			VoiceGroup.Cloud => "cloud",
			_ => "system",
		}, delegate(string key)
		{
			VoiceGroup voiceGroup = ((key == "local") ? VoiceGroup.Local : ((key == "cloud") ? VoiceGroup.Cloud : VoiceGroup.System));
			VoiceOption first = VoiceCatalog.InGroup(voiceGroup, Now().Language)[0];
			Track((AssistantSettings x) => x with
			{
				VoiceEngine = first.Engine,
				Voice = first.Id
			});
			ComboBox? comboBox = ((voiceRow != null) ? FindChild<ComboBox>(voiceRow) : null);
			if (comboBox != null)
			{
				SetPopUpOptions(comboBox, VoiceItems(voiceGroup), first.Key);
			}
			ShowVoice();
		});
		voiceRow = SelectRow("Voice", "Pick a voice; its licence shows here.", VoiceItems(group0), Chosen().Key, delegate(string key)
		{
			VoiceOption? voiceOption2 = VoiceCatalog.Find(key, Now().Language);
			if ((object)voiceOption2 != null)
			{
				Track((AssistantSettings x) => x with
				{
					VoiceEngine = voiceOption2.Engine,
					Voice = voiceOption2.Id
				});
				ShowVoice();
			}
		});
		filesButton = SmallButton("Download", delegate
		{
			AssistantHub.StartVoiceDownload(Chosen());
		});
		StackPanel filesControls = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = System.Windows.VerticalAlignment.Center
		};
		filesControls.Children.Add(filesBar);
		filesControls.Children.Add(filesButton);
		filesRow = RowShell("Voice files", "Downloads once, then works offline.", filesControls);
		(string, string, string)[] array2 = new(string, string, string)[3]
		{
			(VoiceCatalog.Yandex, "Yandex Cloud key", "yandex"),
			(VoiceCatalog.OpenAi, "OpenAI key", "openai"),
			(VoiceCatalog.ElevenLabs, "ElevenLabs key", "elevenlabs")
		};
		foreach (var (key2, title, provider) in array2)
		{
			string stored1 = a.StoredKey(provider);
			Grid row2 = null;
			row2 = SecretRow(title, KeyNote(stored1), stored1.Length > 0, delegate(string clear)
			{
				if (clear.Length != 0)
				{
					string stored2 = Secret.Protect(clear);
					Track((AssistantSettings x) => x.WithStoredKey(provider, stored2));
					SetRowNote(row2, KeyNote(stored2));
				}
			});
			cloudKeys[key2] = row2;
		}
		styleRow = TextRow("Speaking style", "OpenAI: how to speak; Yandex: good, neutral or evil.", a.VoiceStyle, delegate(string text)
		{
			Track((AssistantSettings x) => x with
			{
				VoiceStyle = text.Trim()
			});
		}, 240.0);
		_assistantVoiceRefresh = ShowVoice;
		if (!_assistantVoiceHooked)
		{
			_assistantVoiceHooked = true;
			AssistantHub.VoiceDownloadChanged += delegate
			{
				Action assistantVoiceRefresh = _assistantVoiceRefresh;
				System.Windows.Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)delegate
				{
					assistantVoiceRefresh?.Invoke();
				});
			};
		}
		Grid grid10 = Row("Read answers aloud", "Off: Moku only writes.", a.SpeakAnswers, delegate(bool on)
		{
			Track((AssistantSettings x) => x with
			{
				SpeakAnswers = on
			});
			return on;
		});
		Grid grid11 = SliderRow("Speed", "", a.VoiceRate, 50, 200, delegate(int v)
		{
			Track((AssistantSettings x) => x with
			{
				VoiceRate = v
			});
		}, "%");
		pitchRow = SliderRow("Pitch", "", a.VoicePitch, 50, 150, delegate(int v)
		{
			Track((AssistantSettings x) => x with
			{
				VoicePitch = v
			});
		}, "%");
		Grid grid13 = (listenRow = RowShell("Try the voice", "", SmallButton("Listen", PlayPreview)));
		_assistantListenNote = delegate(string note)
		{
			if (listenRow != null && note.Length > 0)
			{
				SetRowNote(listenRow, note);
			}
		};
		if (!_assistantVoiceNoteHooked)
		{
			_assistantVoiceNoteHooked = true;
			AssistantHub.VoiceNoteChanged += delegate
			{
				Action<string> show = _assistantListenNote;
				System.Windows.Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)delegate
				{
					show?.Invoke(AssistantHub.VoiceNote);
				});
			};
		}
		List<UIElement> voiceRows = new List<UIElement> { grid10, sourceRow, voiceRow, filesRow };
		voiceRows.AddRange(cloudKeys.Values);
		List<(string, string)> effects = new List<(string, string)> { ("none", Loc.T("No effect")) };
		effects.AddRange(VoiceEffects.All.Select((VoiceEffect e) => (e.Key, ru ? e.NameRu : e.Name)));
		Grid effectRow = SelectRow("Effect", "A fantasy character over any voice.", effects, a.VoiceEffect, delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				VoiceEffect = key
			});
		});
		Grid effectStrength = SliderRow("Effect strength", "", a.VoiceEffectStrength, 0, 100, delegate(int v)
		{
			Track((AssistantSettings x) => x with
			{
				VoiceEffectStrength = v
			});
		}, "%");
		voiceRows.AddRange(new UIElement[6] { styleRow, grid11, pitchRow, effectRow, effectStrength, grid13 });
		Add("Voice", voiceRows.ToArray());
		ShowVoice();
		// Own voices (RVC, the Applio paths) and web search go under «Advanced…» at the end of the page.
		UIElement[] rvcRows = AssistantRvcRows(Now, Track);
		Grid grid14 = ChoiceRow("When you ask to find something", "", new(string, string)[3]
		{
			("answer", "Answer briefly"),
			("browser", "Open the browser"),
			("ask", "Both")
		}, a.SearchMode, delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				SearchMode = key
			});
		}, 360.0);
		Grid searchKey = null;
		searchKey = SecretRow("Search key", KeyNote(a.SearchKey), a.SearchKey.Length > 0, delegate(string clear)
		{
			if (clear.Length != 0)
			{
				string stored = Secret.Protect(clear);
				Track((AssistantSettings x) => x with
				{
					SearchKey = stored
				});
				SetRowNote(searchKey, KeyNote(stored));
			}
		});
		Grid searchUrl = TextRow("SearXNG address", "Your instance with JSON enabled, e.g. http://localhost:8888.", a.SearchUrl, delegate(string text)
		{
			Track((AssistantSettings x) => x with
			{
				SearchUrl = text.Trim()
			});
		}, 220.0);
		void ShowSearch(string key)
		{
			searchKey.Visibility = ((!(key == "tavily") && !(key == "brave")) ? Visibility.Collapsed : Visibility.Visible);
			searchUrl.Visibility = ((!(key == "searxng")) ? Visibility.Collapsed : Visibility.Visible);
		}
		Grid grid15 = SelectRow("Search service", "Only for spoken answers; the browser needs none.", new(string, string)[4]
		{
			("none", Loc.T("None")),
			("tavily", "Tavily"),
			("brave", "Brave Search"),
			("searxng", "SearXNG")
		}, a.SearchProvider, delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				SearchProvider = key
			});
			ShowSearch(key);
		});
		ShowSearch(a.SearchProvider);
		Grid grid16 = SelectRow("Browser", "Where results and “open YouTube” open.", new(string, string)[6]
		{
			("default", Loc.T("Default browser")),
			("chrome", "Google Chrome"),
			("edge", "Microsoft Edge"),
			("yandex", "Yandex Browser"),
			("firefox", "Firefox"),
			("brave", "Brave")
		}, a.Browser, delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				Browser = key
			});
		});
		Grid grid17 = TextRow("Profile", "Chromium folder (Profile 1) or Firefox profile; empty is the last.", a.BrowserProfile, delegate(string text)
		{
			Track((AssistantSettings x) => x with
			{
				BrowserProfile = text.Trim()
			});
		}, 160.0);
		Grid grid18 = Row("Open in a new window", "Instead of a new tab.", a.BrowserNewWindow, delegate(bool on)
		{
			Track((AssistantSettings x) => x with
			{
				BrowserNewWindow = on
			});
			return on;
		});
		UIElement[] searchRows = new UIElement[7] { grid14, grid15, searchKey, searchUrl, grid16, grid17, grid18 };
		// The island animation and the answer card (moku-anim-spec.md §4–5).
		Grid grid19 = SelectRow("Animation", "How Moku shows listening, thinking and answering.", new(string, string)[5]
		{
			("satellite", Loc.T("Satellite")),
			("matrix", Loc.T("Matrix")),
			("ring", Loc.T("Ring")),
			("horizon", Loc.T("Horizon")),
			("string", Loc.T("String"))
		}, a.Look, delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				Look = key
			});
		});
		Grid lookColorRow = ChoiceRow("Animation colour", "Moku's colour; your voice is always white.", new(string, string)[3]
		{
			("accent", "Accent"),
			("provider", "AI colour"),
			("white", "White")
		}, a.LookColor, delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				LookColor = key
			});
		});
		Grid answerModeRow = SelectRow("Answer on screen", "How long an answer stays in the island.", new(string, string)[3]
		{
			("reading", Loc.T("By reading speed")),
			("pinned", Loc.T("Until I close it")),
			("speaking", Loc.T("Only while it speaks"))
		}, a.AnswerMode, delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				AnswerMode = key
			});
		});
		Grid readingRow = ChoiceRow("Reading speed", "", new(string, string)[3]
		{
			("10", Loc.T("{0} chars/s", 10)),
			("14", Loc.T("{0} chars/s", 14)),
			("18", Loc.T("{0} chars/s", 18))
		}, a.ReadingSpeed.ToString(System.Globalization.CultureInfo.InvariantCulture), delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				ReadingSpeed = int.Parse(key, System.Globalization.CultureInfo.InvariantCulture)
			});
		});
		Grid keepRow = Row("Keep it under the pointer", "The answer does not close while the pointer is over it.", a.KeepUnderCursor, delegate(bool on)
		{
			Track((AssistantSettings x) => x with
			{
				KeepUnderCursor = on
			});
			return on;
		});
		Grid linesRow = ChoiceRow("Lines before “More”", "Longer answers get a “More” button and then scroll.", new(string, string)[3]
		{
			("4", "4"),
			("6", "6"),
			("10", "10")
		}, a.AnswerLines.ToString(System.Globalization.CultureInfo.InvariantCulture), delegate(string key)
		{
			Track((AssistantSettings x) => x with
			{
				AnswerLines = int.Parse(key, System.Globalization.CultureInfo.InvariantCulture)
			});
		});
		Add("Animation", grid19, lookColorRow, answerModeRow, readingRow, keepRow, linesRow);
		Grid grid20 = Row("Remember the conversation", "The last few exchanges, in memory only; audio is never recorded.", a.KeepHistory, delegate(bool on)
		{
			Track((AssistantSettings x) => x with
			{
				KeepHistory = on
			});
			return on;
		});
		Add("Privacy", grid20);
		// «Advanced…»: own voices (RVC, the Applio paths) and web search, folded away by default so the page
		// stays short. Like everything below the master switch, it hides while Moku is off.
		Button advancedButton = null;
		advancedButton = SmallButton(_assistantAdvancedOpen ? "Hide" : "Show", delegate
		{
			_assistantAdvancedOpen = !_assistantAdvancedOpen;
			advancedButton.Content = Loc.T(_assistantAdvancedOpen ? "Hide" : "Show");
			Show(Now().Enabled);
		});
		Grid advancedRow = RowShell("Advanced", "Own voices (RVC) and web search.", advancedButton);
		Border advancedGroup = Group(advancedRow);
		page.Children.Add(advancedGroup);
		dependents.Add(advancedGroup);
		int count = page.Children.Count;
		Add("Own voices (RVC)", rvcRows);
		Add("Web search", searchRows);
		for (int i = count; i < page.Children.Count; i++)
		{
			if (page.Children[i] is FrameworkElement item)
			{
				advanced.Add(item);
			}
		}
		Show(a.Enabled);
	}

	/// <summary>«Advanced…» on the Assistant page is unfolded (kept while the window rebuilds the page).</summary>
	private static bool _assistantAdvancedOpen;

	private static AssistantSettings? _assistantState;

	private static Action? _assistantVoiceRefresh;

	/// <summary>The voice whose sample plays as soon as its download finishes («Listen» on a voice not downloaded yet).</summary>
	private static string _assistantPreviewPending = "";

	private static Action<string>? _assistantListenNote;

	private static bool _assistantVoiceNoteHooked;

	private static bool _assistantVoiceHooked;

	private static void RefreshAssistantDownload(string language)
	{
		Grid assistantDownload = _assistantDownload;
		Button assistantDownloadButton = _assistantDownloadButton;
		if (assistantDownload == null || assistantDownloadButton == null)
		{
			return;
		}
		(long, long, string, string) download = AssistantHub.Download;
		if (download.Item2 > 0)
		{
			SetRowNote(assistantDownload, Loc.T("Downloading {0}: {1} of {2} MB", download.Item3, download.Item1 / 1048576, download.Item2 / 1048576));
			assistantDownloadButton.Visibility = Visibility.Collapsed;
		}
		else if (ModelStore.UpgradeAvailable(language) && download.Item4.Length == 0)
		{
			SetRowNote(assistantDownload, Loc.T("Works. More accurate recognition is available (GigaAM v3): {0} MB", Math.Max(1L, ModelStore.MissingBytes(language) / 1048576)));
			assistantDownloadButton.Visibility = Visibility.Visible;
		}
		else if (ModelStore.AllReady(language))
		{
			SetRowNote(assistantDownload, (download.Item4.Length > 0) ? Loc.T("Download failed: {0}", download.Item4) : Loc.T("Ready"));
			assistantDownloadButton.Visibility = (download.Item4.Length > 0) ? Visibility.Visible : Visibility.Collapsed;
		}
		else
		{
			SetRowNote(assistantDownload, (download.Item4.Length > 0) ? Loc.T("Download failed: {0}", download.Item4) : Loc.T("{0} MB to download", Math.Max(1L, ModelStore.MissingBytes(language) / 1048576)));
			assistantDownloadButton.Visibility = Visibility.Visible;
		}
	}

	private static string KeyNote(string stored)
	{
		if (stored.Length <= 0)
		{
			return Loc.T("No key yet.");
		}
		return Loc.T("A key is saved. Type a new one to replace it.");
	}

	/// <summary>A row's subtitle kept to one sentence (a voice licence can be three); the whole text shows on hover.</summary>
	private static void SetBriefNote(Grid row, string text)
	{
		string text2 = FirstSentence(text);
		SetRowNote(row, text2);
		if (text2.Length < text.Length && row.Children.OfType<StackPanel>().FirstOrDefault() is StackPanel stackPanel)
		{
			stackPanel.ToolTip = text;
		}
	}

	/// <summary>The element with an 8-dip gap on its left, so two buttons in a row never touch.</summary>
	private static T WithLeftGap<T>(T element, double gap) where T : FrameworkElement
	{
		element.Margin = new Thickness(gap, element.Margin.Top, element.Margin.Right, element.Margin.Bottom);
		return element;
	}

	private static void SetTextRow(Grid row, string text)
	{
		TextBox textBox = FindChild<TextBox>(row);
		if (textBox != null)
		{
			textBox.Text = text;
		}
	}

	private static T? FindChild<T>(DependencyObject parent) where T : DependencyObject
	{
		int childrenCount = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
		if (childrenCount == 0 && parent is System.Windows.Controls.Panel panel)
		{
			foreach (UIElement child in panel.Children)
			{
				if (child is T result)
				{
					return result;
				}
				T val = FindChild<T>(child);
				if (val != null)
				{
					return val;
				}
			}
			return null;
		}
		for (int i = 0; i < childrenCount; i++)
		{
			DependencyObject child2 = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
			if (child2 is T result2)
			{
				return result2;
			}
			T val2 = FindChild<T>(child2);
			if (val2 != null)
			{
				return val2;
			}
		}
		return null;
	}

	/// <summary>Fills the "Installed models" pop-up with what Ollama has pulled, through the shared SetPopUpOptions.</summary>
	private static async void FillOllamaModels(Grid row, string current)
	{
		ComboBox? box = FindChild<ComboBox>(row);
		if (box == null)
		{
			return;
		}
		Func<System.Threading.Tasks.Task<IReadOnlyList<string>>> listOllamaModels = AssistantHub.ListOllamaModels;
		IReadOnlyList<string> readOnlyList = ((listOllamaModels != null) ? (await listOllamaModels().ConfigureAwait(continueOnCapturedContext: true)) : Array.Empty<string>());
		List<(string, string)> list = new List<(string, string)>();
		if (readOnlyList.Count == 0)
		{
			list.Add(("", Loc.T("Ollama is not running, or has no models (ollama pull qwen2.5:3b).")));
		}
		else
		{
			list.Add(("", Loc.T("Automatic")));
			list.AddRange(readOnlyList.Select((string m) => (m, m)));
		}
		SetPopUpOptions(box, list, current);
	}
}
