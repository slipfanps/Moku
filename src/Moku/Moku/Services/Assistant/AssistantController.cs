using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Moku.Configuration;

namespace Moku.Services.Assistant;

/// <summary>What an executed command says back. <see cref="Speak"/> is false for plain switches (volume, media).</summary>
public sealed record AssistantReply(string Text, bool Speak, bool Ok = true);

/// <summary>The app side the assistant drives. Every call may come from a worker thread.</summary>
internal interface IAssistantHost
{
	Task<AssistantReply> Run(AssistantIntent intent);

	IReadOnlyList<(string Path, string Label)> LaunchSlotList();
}

/// <summary>
/// Moku's brain stem: idle → listening → thinking → answering → a 5-second follow-up window → idle.
/// Owns the ear (<see cref="SpeechEngine"/>), the voice (<see cref="Speaker"/>) and the model client, and
/// publishes <see cref="AssistantView"/> for the brow. Nothing here runs on the island or settings threads.
/// </summary>
internal sealed class AssistantController : IDisposable
{
	private readonly IAssistantHost _host;

	private readonly SpeechEngine _ear = new SpeechEngine();

	private readonly Speaker _voice = new Speaker();

	private readonly LlmClient _llm = new LlmClient();

	private readonly WebSearch _search = new WebSearch();

	private readonly object _gate = new object();

	private AssistantSettings _settings = AssistantSettings.Default;

	private CancellationTokenSource? _turn;

	private CancellationTokenSource? _download;

	private readonly List<JsonObject> _history = new List<JsonObject>();

	private Timer? _after;

	private int _session;

	private double _lastTranscribe;

	private string _lastAnswer = "";

	public AssistantSettings Settings => _settings;

	public bool Active => AssistantHub.View.Active;

	public AssistantController(IAssistantHost host)
	{
		_host = host;
		_ear.Partial += OnPartial;
		_ear.Finished += OnFinished;
		_ear.WakeHeard += OnWake;
		_ear.Failed += OnEarFailed;
		// The card's clock follows the voice in Pump; here the microphone only stops hearing Moku herself.
		_voice.SpeakingChanged += delegate(bool on)
		{
			_ear.SetMuted(on);
		};
		_voice.SentenceStarted += OnSentence;
		AssistantHub.Level = delegate
		{
			AssistantView view = AssistantHub.View;
			return (view.Phase == AssistantPhase.Answering) ? _voice.Level : ((view.Phase == AssistantPhase.Listening) ? _ear.Level : 0f);
		};
	}

	private bool _demo;

	public void Apply(AssistantSettings settings)
	{
		AssistantSettings settings2 = _settings;
		_settings = settings.Normalized();
		if (_demo)
		{
			return;
		}
		_voice.Settings = _settings;
		if (!_settings.Enabled)
		{
			Cancel();
			_ear.Stop();
			_download?.Cancel();
			return;
		}
		if (!ModelStore.AllReady(_settings.Language))
		{
			if (!settings2.Enabled || settings2.Language != _settings.Language)
			{
				EnsureModels();
			}
			return;
		}
		_ear.Configure(_settings);
		if (AssistantHub.View.Look != _settings.Look)
		{
			Publish(AssistantHub.View with
			{
				Look = _settings.Look
			});
		}
	}

	/// <summary>Downloads whatever speech models are missing; progress goes to <see cref="AssistantHub.Download"/>.</summary>
	public void EnsureModels()
	{
		if (_download != null || ModelStore.MissingBytes(_settings.Language) == 0)
		{
			return;
		}
		CancellationTokenSource cts = (_download = new CancellationTokenSource());
		string language = _settings.Language;
		Task.Run(async delegate
		{
			try
			{
				AssistantHub.Download = (0L, ModelStore.MissingBytes(language), "", "");
				AssistantHub.RaiseDownload();
				await ModelStore.DownloadMissing(language, delegate(long done, long total, string title)
				{
					AssistantHub.Download = (done, total, title, "");
					AssistantHub.RaiseDownload();
				}, cts.Token).ConfigureAwait(continueOnCapturedContext: false);
				AssistantHub.Download = (0L, 0L, "", "");
				AssistantHub.RaiseDownload();
				if (_settings.Enabled)
				{
					_ear.Configure(_settings);
				}
			}
			catch (OperationCanceledException)
			{
				AssistantHub.Download = (0L, 0L, "", "");
				AssistantHub.RaiseDownload();
			}
			catch (Exception ex2)
			{
				Log.Write("Assistant: model download failed: " + ex2.Message);
				AssistantHub.Download = (0L, 0L, "", ex2.Message);
				AssistantHub.RaiseDownload();
			}
			finally
			{
				_download = null;
				cts.Dispose();
			}
		});
	}

	/// <summary>The push-to-talk key: starts listening, or cancels whatever Moku is doing.</summary>
	public void Hotkey()
	{
		if (!_settings.Enabled)
		{
			return;
		}
		AssistantView view = AssistantHub.View;
		if (view.Phase == AssistantPhase.Idle || view.Phase == AssistantPhase.FollowUp)
		{
			if (!ModelStore.AllReady(_settings.Language))
			{
				EnsureModels();
				Say(T("Скачиваю модели речи, это один раз.", "Downloading the speech models, just once."), error: true, speak: false);
			}
			else
			{
				StartListening();
			}
		}
		else
		{
			Cancel();
		}
	}

	private void StartListening(float timeout = 6f)
	{
		_voice.Stop();
		_turn?.Cancel();
		Interlocked.Increment(ref _session);
		_after?.Dispose();
		_after = null;
		Publish(Fresh(AssistantPhase.Listening));
		_ear.Listen(timeout);
		_ear.PrepareTranscriber();
		_lastTranscribe = AssistantHub.Now;
		if (_settings.SpeakAnswers)
		{
			_voice.Warm();
		}
	}

	public void Cancel()
	{
		_turn?.Cancel();
		_voice.Stop();
		_ear.Cancel();
		_after?.Dispose();
		_after = null;
		if (!_settings.KeepHistory)
		{
			lock (_history)
			{
				_history.Clear();
			}
		}
		AssistantView view = AssistantHub.View;
		if (view.Answer.Length > 0 && (view.Phase == AssistantPhase.Answering || view.Phase == AssistantPhase.FollowUp))
		{
			_lastCard = view;
			_lastCardAt = AssistantHub.Now;
		}
		_panelUntil = 0.0;
		_awaitingVoice = false;
		if (view.Active)
		{
			Publish(AssistantView.Off with
			{
				Look = _settings.Look,
				LookColor = _settings.LookColor,
				PhaseAt = AssistantHub.Now
			});
		}
	}

	private void OnWake()
	{
		_voice.Stop();
		_turn?.Cancel();
		Interlocked.Increment(ref _session);
		_after?.Dispose();
		_after = null;
		Publish(Fresh(AssistantPhase.Listening));
		_ear.PrepareTranscriber();
		_lastTranscribe = AssistantHub.Now;
		if (_settings.SpeakAnswers)
		{
			_voice.Warm();
		}
	}

	private void OnPartial(string text)
	{
		AssistantView view = AssistantHub.View;
		if (view.Phase == AssistantPhase.FollowUp && text.Length > 0)
		{
			Publish(view with
			{
				Phase = AssistantPhase.Listening,
				PhaseAt = AssistantHub.Now,
				Transcript = Shown(text),
				Answer = ""
			});
		}
		else if (view.Phase == AssistantPhase.Listening)
		{
			Publish(view with
			{
				Transcript = Shown(text)
			});
		}
	}

	private static string Shown(string text)
	{
		string text2 = StripWake(text);
		if (text2.Length <= 0)
		{
			return "";
		}
		return char.ToUpper(text2[0]) + text2.Substring(1);
	}

	private static string StripWake(string text, bool startedWithWake = false)
	{
		return SpeechEngine.StripWake(text, startedWithWake);
	}

	/// <summary>The grammar and the stream read the same command with the same numbers: safe to act without waiting.</summary>
	internal static bool Agree(AssistantIntent grammar, AssistantIntent stream)
	{
		if (grammar.Kind != IntentKind.None && grammar.Kind == stream.Kind && grammar.Number == stream.Number && grammar.Duration == stream.Duration && grammar.When == stream.When && grammar.Tomorrow == stream.Tomorrow)
		{
			return grammar.Text == stream.Text;
		}
		return false;
	}

	private void OnEarFailed(string what)
	{
		string text = what switch
		{
			"microphone" => T("Микрофон недоступен. Проверьте его в настройках Windows.", "The microphone is unavailable. Check it in Windows settings."),
			"models" => T("Модели речи ещё не скачаны.", "The speech models are not downloaded yet."),
			_ => T("Распознавание речи не запустилось: ", "Speech recognition failed to start: ") + what,
		};
		Say(text, error: true, speak: false);
	}

	private void OnFinished(Utterance u)
	{
		int session = _session;
		Task.Run(() => Handle(u, session));
	}

	private async Task Handle(Utterance u, int session)
	{
		AssistantView view = AssistantHub.View;
		if (view.Phase != AssistantPhase.Listening && view.Phase != AssistantPhase.FollowUp)
		{
			return;
		}
		string text = StripWake(u.GrammarText, u.StartedWithWake);
		string text2 = StripWake(u.StreamText, u.StartedWithWake);
		if (u.HeardSpeech && u.StartedWithWake && text.Length == 0 && text2.Length == 0)
		{
			// Only the name («Моку…» and a pause): keep listening for the command instead of giving up.
			if (session == _session)
			{
				StartListening(6f);
			}
			return;
		}
		if (!u.HeardSpeech || (text.Length == 0 && text2.Length == 0 && u.Audio.Length < 8000))
		{
			if (session == _session)
			{
				// The follow-up window passed in silence: the answer stays until its own time is up.
				if (view.Phase == AssistantPhase.FollowUp && view.Answer.Length > 0 && _panelUntil > AssistantHub.Now)
				{
					Publish(AssistantHub.View with
					{
						Phase = AssistantPhase.Answering,
						FollowUntil = 0.0
					});
				}
				else
				{
					GoIdle();
				}
			}
			return;
		}
		// Two live guesses: the Vosk command grammar (it forces any speech into command words) and the
		// streaming zipformer. When both read the same command it runs at once. Anything else waits for the
		// whole-phrase model (GigaAM, the most accurate by far), and the live guesses only stand in when it
		// heard nothing.
		AssistantIntent grammar = ((text.Length > 0) ? IntentParser.Parse(text, _settings.Language) : AssistantIntent.None);
		AssistantIntent stream = ((text2.Length > 0) ? IntentParser.Parse(text2, _settings.Language) : AssistantIntent.None);
		AssistantIntent assistantIntent = ((grammar.Kind != IntentKind.None) ? grammar : stream);
		string text3 = ((text2.Length > 0) ? text2 : text);
		bool flag = _settings.Language != "en" && ModelStore.Offline != null;
		if (flag && Agree(grammar, stream))
		{
			assistantIntent = stream;
		}
		else if (flag)
		{
			Publish(AssistantHub.View with
			{
				Phase = AssistantPhase.Thinking,
				PhaseAt = AssistantHub.Now,
				Transcript = Shown(text3),
				Provider = "local",
				Tint = LlmProviders.LocalTint
			});
			string text4 = await Task.Run(() => _ear.Transcribe(u.Audio)).ConfigureAwait(continueOnCapturedContext: false);
			_lastTranscribe = AssistantHub.Now;
			if (session != _session)
			{
				return;
			}
			string text5 = StripWake(text4.ToLowerInvariant(), u.StartedWithWake);
			if (text5.Length > 0)
			{
				text3 = text5;
				assistantIntent = IntentParser.Parse(text5, _settings.Language);
			}
		}
		Log.Write($"Assistant: heard \"{text3}\" → {assistantIntent.Kind}");
		if (session != _session)
		{
			return;
		}
		Publish(AssistantHub.View with
		{
			Transcript = Shown(text3)
		});
		// A pending «Открыть YouTube?» / «Выключаем компьютер?» question takes the answer before anything else.
		if (PendingConfirm.TryResolve(text3, AssistantHub.Now, out AssistantIntent? confirmed, out string confirmReply))
		{
			if (confirmed != null)
			{
				AssistantReply r = await RunCommand(confirmed).ConfigureAwait(continueOnCapturedContext: false);
				if (session == _session)
				{
					Say(r.Text, !r.Ok, r.Speak);
				}
			}
			else
			{
				Say(confirmReply, error: false, speak: true);
			}
			return;
		}
		switch (assistantIntent.Kind)
		{
		case IntentKind.Cancel:
			Cancel();
			return;
		case IntentKind.None:
		{
			// Distress, insults, everyday talk, dialogue chains, then the sharp tongue — all before the AI,
			// which tends to answer them blandly. What is left goes to the AI with the recent local talk.
			string? text4 = LocalTalk(text3, chat: false);
			if (text4 != null)
			{
				Say(text4, error: false, speak: true);
				return;
			}
			await Ask(Shown(text3), session).ConfigureAwait(continueOnCapturedContext: false);
			return;
		}
		case IntentKind.Search:
			await SearchFor(assistantIntent.Text, session).ConfigureAwait(continueOnCapturedContext: false);
			return;
		case IntentKind.Chat:
		{
			string? local = (assistantIntent.Text is "greet" or "howareyou" or "thanks" or "bye" or "here") ? LocalTalk(text3, chat: true) : null;
			if (local != null)
			{
				Say(local, error: false, speak: true);
			}
			else if (!SmallTalk.AlwaysLocal(assistantIntent.Text) && Target() != null)
			{
				await Ask(Shown(text3), session).ConfigureAwait(continueOnCapturedContext: false);
			}
			else
			{
				string answer = (assistantIntent.Text == "joke" && _settings.Language != "en") ? TalkJokes.Joke(_settings.Banter) : SmallTalk.Answer(assistantIntent.Text, _settings.Language != "en", DateTime.Now);
				TalkMemory.Add(text3, answer, DateTime.Now);
				Say(answer, error: false, speak: true);
			}
			return;
		}
		case IntentKind.Repeat:
			if (_lastAnswer.Length > 0)
			{
				Say(_lastAnswer, error: false, speak: true);
			}
			else
			{
				Say(T("Пока нечего повторить.", "Nothing to repeat yet."), error: true, speak: false);
			}
			return;
		}
		AssistantReply assistantReply = await RunCommand(assistantIntent).ConfigureAwait(continueOnCapturedContext: false);
		if (session == _session)
		{
			Say(assistantReply.Text, !assistantReply.Ok, assistantReply.Speak);
		}
	}

	/// <summary>
	/// The offline answer to a phrase, or null to hand it to the AI (or "didn't get it"). Order: distress
	/// (always the caring answer), insults (<see cref="Comebacks"/>), everyday talk (<see cref="TalkPack"/>),
	/// a live or new dialogue chain (<see cref="TalkChain"/>), then the sharp tongue (<see cref="Banter"/>).
	/// Every local exchange is remembered for the AI handoff.
	/// </summary>
	private string? LocalTalk(string heard, bool chat)
	{
		string? reply = LocalTalkCore(heard, chat);
		if (reply != null)
		{
			TalkMemory.Add(heard, reply, DateTime.Now);
		}
		return reply;
	}

	private string? LocalTalkCore(string heard, bool chat)
	{
		if (_settings.Language == "en")
		{
			return null;
		}
		bool sharp = _settings.Banter;
		DateTime now = DateTime.Now;
		bool noAi = Target() == null;
		string? care = Banter.Match(heard, sharpTongue: false);
		if (care is "care" or "gentle")
		{
			TalkChain.Reset();
			return Banter.Reply(care);
		}
		string? group = Comebacks.Match(heard);
		if (group != null)
		{
			TalkChain.Reset();
			return Comebacks.Reply(group, sharp);
		}
		string? talk = TalkPack.Answer(heard, russian: true, now, sharp) ?? TalkChain.Respond(heard, now, sharp, softUnknown: noAi);
		if (talk != null || chat)
		{
			return talk;
		}
		return Banter.Answer(heard, sharp, noAi);
	}

	/// <summary>Runs one command, or every part of a compound one in order, and joins what they say.</summary>
	private async Task<AssistantReply> RunCommand(AssistantIntent intent)
	{
		if (intent.Kind == IntentKind.Multi)
		{
			List<AssistantReply> list = new List<AssistantReply>();
			foreach (AssistantIntent part in intent.Parts)
			{
				list.Add(await RunCommand(part).ConfigureAwait(continueOnCapturedContext: false));
			}
			return new AssistantReply(string.Join(". ", list.Select((AssistantReply r) => r.Text.TrimEnd('.'))), list.Any((AssistantReply r) => r.Speak && r.Ok), list.All((AssistantReply r) => r.Ok));
		}
		try
		{
			return await _host.Run(intent).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: command failed: " + ex);
			return new AssistantReply(T("Не получилось: ", "That failed: ") + ex.Message, Speak: false, Ok: false);
		}
	}

	/// <summary>
	/// Shows a local answer and, with "Read answers aloud" on, speaks it. One plain switch, no guessing what
	/// deserves a voice (the user asked for exactly that): command confirmations, "didn't get that" and
	/// errors are read too. <paramref name="speak"/> is kept only as a note of what the reply is.
	/// </summary>
	private void Say(string text, bool error, bool speak)
	{
		double now = AssistantHub.Now;
		Publish(Fresh(AssistantPhase.Answering, AssistantHub.View.Transcript, text, error) with
		{
			ErrorAt = (error ? now : 0.0)
		});
		if (!error)
		{
			_lastAnswer = text;
		}
		if (_settings.SpeakAnswers)
		{
			_voice.Say(text);
		}
		Settle(text, error, _settings.SpeakAnswers);
	}

	/// <summary>A new view with the look, its colour and the line count from the settings.</summary>
	private AssistantView Fresh(AssistantPhase phase, string transcript = "", string answer = "", bool error = false)
	{
		return new AssistantView(phase, AssistantHub.Now, transcript, answer, "local", LlmProviders.LocalTint, _settings.Look, error)
		{
			LookColor = _settings.LookColor,
			Lines = _settings.AnswerLines
		};
	}

	private LlmTarget? Target()
	{
		LlmProvider llmProvider = LlmProviders.Find(_settings.Provider);
		if (llmProvider == null)
		{
			return null;
		}
		string text = Secret.Unprotect(_settings.StoredKey(llmProvider.Key));
		if (llmProvider.NeedsKey && text.Length == 0)
		{
			return null;
		}
		return new LlmTarget(llmProvider, _settings.Model, text, _settings.ProviderExtra);
	}

	private async Task Ask(string question, int session)
	{
		LlmTarget target = Target();
		if (target == null)
		{
			Say((LlmProviders.Find(_settings.Provider) == null) ? ((_settings.Language == "en") ? "I didn't get that. Say \"what can you do\" for commands, or connect an AI in settings for questions." : Banter.NotUnderstood(question, _settings.Banter)) : T("Для этой нейросети нужен ключ API в настройках.", "This provider needs an API key in settings."), error: true, speak: false);
			return;
		}
		CancellationTokenSource cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(60.0));
		CancellationTokenSource cancellationTokenSource2 = Interlocked.Exchange(ref _turn, cancellationTokenSource);
		cancellationTokenSource2?.Cancel();
		CancellationToken cancel = cancellationTokenSource.Token;
		_lastQuestion = question;
		_panelUntil = double.PositiveInfinity;
		Publish(AssistantHub.View with
		{
			Phase = AssistantPhase.Thinking,
			PhaseAt = AssistantHub.Now,
			Provider = target.Provider.Key,
			Tint = target.Provider.Tint,
			Answer = "",
			Error = false,
			ErrorAt = 0.0,
			DoneAt = 0.0,
			CanRetry = false,
			Expanded = false,
			Pinned = false,
			FollowUntil = 0.0,
			SpokenAt = -1,
			LookColor = _settings.LookColor,
			Lines = _settings.AnswerLines
		});
		List<JsonObject> messages;
		bool russian = _settings.Language != "en";
		DateTime talkNow = DateTime.Now;
		lock (_history)
		{
			// 18+ only with the sharp tongue on and mat in the recent talk; Personas falls back otherwise.
			bool profane = TalkMemory.Profane(question, talkNow) || _history.Any((JsonObject m) => Comebacks.HasMat(m["content"]?.ToString() ?? ""));
			// The last minutes of offline talk join the history, so the AI picks up the same conversation.
			foreach (TalkMemory.Line line in TalkMemory.Drain(talkNow))
			{
				_history.Add(new JsonObject
				{
					["role"] = line.User ? "user" : "assistant",
					["content"] = line.Text
				});
			}
			while (_history.Count > 12 || (_history.Count > 0 && _history[0]["role"]?.ToString() != "user"))
			{
				_history.RemoveAt(0);
			}
			messages = new List<JsonObject>();
			messages.Add(new JsonObject
			{
				["role"] = "system",
				["content"] = Personas.SystemPrompt(_settings, profane) + " " + AssistantTools.Guide(russian)
			});
			messages.AddRange(_history.Select((JsonObject m) => (JsonObject)m.DeepClone()));
			messages.Add(new JsonObject
			{
				["role"] = "user",
				["content"] = question
			});
		}
		int count = messages.Count;
		StringBuilder shown = new StringBuilder();
		StringBuilder unspoken = new StringBuilder();
		bool flag = WebSearch.Configured(_settings);
		try
		{
			string text = await _llm.Chat(target, messages, AssistantTools.Functions(flag), delegate(string piece)
			{
				if (session == _session && !cancel.IsCancellationRequested)
				{
					shown.Append(piece);
					unspoken.Append(piece);
					AssistantView view = AssistantHub.View;
					Publish(view with
					{
						Phase = AssistantPhase.Answering,
						PhaseAt = ((view.Phase == AssistantPhase.Answering) ? view.PhaseAt : AssistantHub.Now),
						Answer = Tidy(shown.ToString()),
						Streaming = true
					});
					if (_settings.SpeakAnswers)
					{
						List<string> list = new List<string>();
						string value = Speaker.TakeSentences(unspoken.ToString(), list);
						unspoken.Clear().Append(value);
						foreach (string item in list)
						{
							_voice.Say(item);
						}
					}
				}
			}, (string name, JsonObject args) => RunTool(name, args, session), cancel).ConfigureAwait(continueOnCapturedContext: false);
			if (session != _session)
			{
				return;
			}
			if (_settings.SpeakAnswers && unspoken.ToString().Trim().Length > 0)
			{
				_voice.Say(unspoken.ToString());
			}
			if (text.Trim().Length == 0)
			{
				text = T("Готово.", "Done.");
			}
			Publish(AssistantHub.View with
			{
				Phase = AssistantPhase.Answering,
				Answer = Tidy(text),
				Streaming = false
			});
			_lastAnswer = Tidy(text);
			lock (_history)
			{
				_history.AddRange(messages.Skip(count - 1));
				while (_history.Count > 12)
				{
					_history.RemoveAt(0);
				}
			}
			Settle(Tidy(text), error: false, _settings.SpeakAnswers);
		}
		catch (OperationCanceledException)
		{
			if (session == _session && cancel.IsCancellationRequested && AssistantHub.View.Active)
			{
				Say(T("Нейросеть не ответила вовремя.", "The model did not answer in time."), error: true, speak: false);
				Publish(AssistantHub.View with
				{
					CanRetry = true
				});
			}
		}
		catch (Exception ex2)
		{
			Log.Write("Assistant: " + target.Provider.Name + " failed: " + ex2.Message);
			if (session == _session)
			{
				string text2 = target.Provider.Name + ": " + ex2.Message;
				Publish(AssistantHub.View with
				{
					Phase = AssistantPhase.Answering,
					PhaseAt = AssistantHub.Now,
					Answer = text2,
					Error = true,
					ErrorAt = AssistantHub.Now,
					Streaming = false,
					CanRetry = true
				});
				Settle(text2, error: true, spoken: false);
			}
		}
	}

	private static string Tidy(string text)
	{
		return text.Replace("**", "").Replace("##", "").Replace("`", "")
			.Trim();
	}

	private async Task<string> RunTool(string name, JsonObject args, int session)
	{
		if (session != _session)
		{
			return "cancelled";
		}
		Log.Write("Assistant: tool " + name + " " + args.ToJsonString());
		if (name == "web_search")
		{
			string query = args["query"]?.ToString() ?? "";
			try
			{
				var (text, readOnlyList) = await _search.Search(_settings, Secret.Unprotect(_settings.SearchKey), query, CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
				StringBuilder stringBuilder = new StringBuilder();
				if (text.Length > 0)
				{
					stringBuilder.Append("Answer: ").AppendLine(text);
				}
				foreach (SearchHit item in readOnlyList)
				{
					stringBuilder.Append("- ").Append(item.Title).Append(": ")
						.Append(item.Snippet)
						.Append(" (")
						.Append(item.Url)
						.AppendLine(")");
				}
				return (stringBuilder.Length > 0) ? stringBuilder.ToString() : "No results.";
			}
			catch (Exception ex)
			{
				return "Search failed: " + ex.Message;
			}
		}
		AssistantIntent assistantIntent = AssistantTools.ToIntent(name, args, DateTimeOffset.Now);
		if ((object)assistantIntent == null)
		{
			return "Unknown or incomplete tool call.";
		}
		if (assistantIntent.Kind == IntentKind.Search)
		{
			WebSearch.Open(_settings, assistantIntent.Text);
			return "Opened in the browser.";
		}
		try
		{
			AssistantReply assistantReply = await _host.Run(assistantIntent).ConfigureAwait(continueOnCapturedContext: false);
			return (assistantReply.Ok ? "Done: " : "Failed: ") + assistantReply.Text;
		}
		catch (Exception ex2)
		{
			return "Failed: " + ex2.Message;
		}
	}

	private async Task SearchFor(string query, int session)
	{
		if (query.Trim().Length == 0)
		{
			Say(T("Что найти?", "What should I look for?"), error: false, speak: true);
			return;
		}
		if (_settings.SearchMode == "browser" || !WebSearch.Configured(_settings))
		{
			WebSearch.Open(_settings, query);
			Say(T("Открываю поиск: ", "Searching for ") + query, error: false, speak: false);
			return;
		}
		if (Target() != null)
		{
			await Ask(T("Найди в интернете и ответь кратко: ", "Search the web and answer briefly: ") + query, session).ConfigureAwait(continueOnCapturedContext: false);
		}
		else
		{
			Publish(AssistantHub.View with
			{
				Phase = AssistantPhase.Thinking,
				PhaseAt = AssistantHub.Now
			});
			try
			{
				var (text, readOnlyList) = await _search.Search(_settings, Secret.Unprotect(_settings.SearchKey), query, CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
				string text2 = ((text.Length > 0) ? text : (readOnlyList.FirstOrDefault()?.Snippet ?? T("Ничего не нашлось.", "Nothing found.")));
				if (text2.Length > 300)
				{
					text2 = text2.Substring(0, 300) + "…";
				}
				if (session == _session)
				{
					Say(text2, error: false, speak: true);
				}
			}
			catch (Exception ex)
			{
				Say(T("Поиск не сработал: ", "Search failed: ") + ex.Message, error: true, speak: false);
			}
		}
		if (_settings.SearchMode == "ask")
		{
			WebSearch.Open(_settings, query);
		}
	}

	// The answer card's clock (the animation spec, §5). Reading time T = 1.5 s + chars / speed, started when
	// the stream ends, never at the first token. Unspoken: clamp(T, 5, 30). Spoken: never while the voice
	// plays, then clamp(0.6·T, 5, 15). Errors: clamp(T, 6, 12). The 5 s follow-up runs inside that hold with
	// the card still open, and it closes at the later of the two. The pointer over the card pauses it.
	private double _panelUntil;

	private double _panelHold;

	private bool _awaitingVoice;

	private double _pumpAt;

	private string _lastQuestion = "";

	private AssistantView? _lastCard;

	private double _lastCardAt = -1000.0;

	private int _spokenSearch;

	internal static double ReadSeconds(string text, int charsPerSecond)
	{
		return 1.5 + (double)text.Length / (double)Math.Max(1, charsPerSecond);
	}

	/// <summary>How long the card stays once the answer is complete and quiet (∞ for «until I close it»).</summary>
	internal static double HoldSeconds(string text, bool error, bool spoken, AssistantSettings s)
	{
		if (s.AnswerMode == "pinned")
		{
			return double.PositiveInfinity;
		}
		double num = ReadSeconds(text, s.ReadingSpeed);
		if (error)
		{
			return Math.Clamp(num, 6.0, 12.0);
		}
		if (spoken)
		{
			if (!(s.AnswerMode == "speaking"))
			{
				// A fast voice ends before the eyes do: the text stays a good while after it.
				return Math.Clamp(0.6 * num, 5.0, 15.0);
			}
			return 1.2;
		}
		return Math.Clamp(num, 5.0, 30.0);
	}

	/// <summary>The answer is final: start its clock now, or once the voice has read it.</summary>
	private void Settle(string text, bool error, bool spoken)
	{
		_awaitingVoice = spoken;
		_panelHold = HoldSeconds(text, error, spoken, _settings);
		_panelUntil = double.PositiveInfinity;
		_spokenSearch = 0;
		if (!spoken)
		{
			StartHold();
		}
	}

	private void StartHold()
	{
		_awaitingVoice = false;
		double now = AssistantHub.Now;
		_panelUntil = now + _panelHold;
		AssistantView view = AssistantHub.View;
		if (view.Phase != AssistantPhase.Answering)
		{
			return;
		}
		Publish(view with
		{
			DoneAt = ((view.DoneAt > 0.0 || view.Error) ? view.DoneAt : now),
			Speaking = false,
			SpokenAt = -1
		});
		if (!view.Error && _settings.FollowUp && ModelStore.AllReady(_settings.Language))
		{
			Publish(AssistantHub.View with
			{
				Phase = AssistantPhase.FollowUp,
				FollowUntil = now + 5.0
			});
			_ear.Listen(5f);
			_panelUntil = Math.Max(_panelUntil, now + 5.0);
		}
	}

	/// <summary>
	/// Every island frame: tracks the voice, closes the card when its time is up, and pauses that time
	/// while the pointer is over the card (it resumes with at least 2 s left).
	/// </summary>
	public void Pump(bool hovered)
	{
		double now = AssistantHub.Now;
		double num = Math.Clamp(now - _pumpAt, 0.0, 0.25);
		_pumpAt = now;
		if (_demo)
		{
			return;
		}
		AssistantView view = AssistantHub.View;
		if ((view.Phase != AssistantPhase.Answering && view.Phase != AssistantPhase.FollowUp) || view.Answer.Length == 0)
		{
			return;
		}
		bool busy = _voice.Busy;
		if (view.Speaking != busy)
		{
			Publish(view with
			{
				Speaking = busy,
				SpokenAt = (busy ? view.SpokenAt : (-1))
			});
		}
		if (_awaitingVoice)
		{
			if (!busy && !view.Streaming)
			{
				StartHold();
			}
		}
		else if (!view.Streaming && !busy && !view.Pinned && !_ear.Listening && !double.IsInfinity(_panelUntil))
		{
			if (hovered && _settings.KeepUnderCursor)
			{
				_panelUntil = Math.Max(_panelUntil + num, now + 2.0);
			}
			else if (now >= _panelUntil)
			{
				Log.Write("Assistant: answer card closed by its timer");
				GoIdle();
			}
		}
	}

	/// <summary>The answer as plain text for the clipboard; copying adds 3 s to the card.</summary>
	public string CopyAnswer()
	{
		AssistantView view = AssistantHub.View;
		if (!double.IsInfinity(_panelUntil))
		{
			_panelUntil += 3.0;
		}
		return view.Answer;
	}

	/// <summary>«Read it again»: the card stays until the voice has finished and the hold has passed again.</summary>
	public void RepeatAnswer()
	{
		AssistantView view = AssistantHub.View;
		if (view.Answer.Length != 0)
		{
			_voice.Stop();
			_voice.Say(view.Answer);
			_awaitingVoice = true;
			_spokenSearch = 0;
			_panelHold = HoldSeconds(view.Answer, error: false, spoken: true, _settings);
			if (view.Phase == AssistantPhase.FollowUp)
			{
				_ear.Cancel();
				Publish(AssistantHub.View with
				{
					Phase = AssistantPhase.Answering,
					FollowUntil = 0.0
				});
			}
		}
	}

	/// <summary>«More»: up to 14 lines, then the card scrolls. Adds time to read it.</summary>
	public void ExpandAnswer()
	{
		AssistantView view = AssistantHub.View;
		if (!view.Expanded)
		{
			Publish(view with
			{
				Expanded = true
			});
			if (!double.IsInfinity(_panelUntil))
			{
				_panelUntil = Math.Max(_panelUntil, AssistantHub.Now + Math.Clamp(ReadSeconds(view.Answer, _settings.ReadingSpeed) * 0.5, 4.0, 20.0));
			}
		}
	}

	/// <summary>A click on the answer's text keeps the card open until it is closed.</summary>
	public void PinAnswer()
	{
		AssistantView view = AssistantHub.View;
		if (!view.Pinned && view.Answer.Length > 0)
		{
			Publish(view with
			{
				Pinned = true
			});
		}
	}

	/// <summary>«Retry» on an AI error: asks the same question again.</summary>
	public void RetryAnswer()
	{
		if (_lastQuestion.Length != 0)
		{
			int session = Interlocked.Increment(ref _session);
			string question = _lastQuestion;
			Task.Run(() => Ask(question, session));
		}
	}

	/// <summary>A click on the idle island within a minute brings the last answer back.</summary>
	public bool ReopenAnswer()
	{
		AssistantView? lastCard = _lastCard;
		if (lastCard == null || AssistantHub.View.Active || AssistantHub.Now - _lastCardAt > 60.0)
		{
			return false;
		}
		Interlocked.Increment(ref _session);
		double now = AssistantHub.Now;
		Publish(lastCard with
		{
			Phase = AssistantPhase.Answering,
			PhaseAt = now,
			Speaking = false,
			Streaming = false,
			SpokenAt = -1,
			FollowUntil = 0.0,
			Pinned = false,
			DoneAt = now
		});
		_awaitingVoice = false;
		_panelUntil = now + HoldSeconds(lastCard.Answer, lastCard.Error, spoken: false, _settings);
		return true;
	}

	/// <summary>The voice started a sentence: point the card's auto-scroll at it.</summary>
	private void OnSentence(string sentence)
	{
		AssistantView view = AssistantHub.View;
		if ((view.Phase != AssistantPhase.Answering && view.Phase != AssistantPhase.FollowUp) || view.Answer.Length == 0)
		{
			return;
		}
		string text = sentence.Trim();
		string value = ((text.Length > 14) ? text.Substring(0, 14) : text);
		int num = ((value.Length > 0) ? view.Answer.IndexOf(value, Math.Min(_spokenSearch, view.Answer.Length), StringComparison.Ordinal) : (-1));
		if (num < 0 && value.Length > 0)
		{
			num = view.Answer.IndexOf(value, StringComparison.Ordinal);
		}
		if (num >= 0)
		{
			_spokenSearch = num + 1;
			Publish(view with
			{
				SpokenAt = num
			});
		}
	}

	private void GoIdle()
	{
		AssistantView view0 = AssistantHub.View;
		if (view0.Answer.Length > 0 && (view0.Phase == AssistantPhase.Answering || view0.Phase == AssistantPhase.FollowUp))
		{
			_lastCard = view0;
			_lastCardAt = AssistantHub.Now;
		}
		_panelUntil = 0.0;
		_awaitingVoice = false;
		if (!_settings.KeepHistory)
		{
			lock (_history)
			{
				_history.Clear();
			}
		}
		if (AssistantHub.View.Active)
		{
			Publish(AssistantView.Off with
			{
				Look = _settings.Look,
				PhaseAt = AssistantHub.Now
			});
		}
		if (AssistantHub.Now - _lastTranscribe > 120.0 && _lastTranscribe > 0.0)
		{
			_ear.ReleaseTranscriber();
			_lastTranscribe = 0.0;
		}
	}

	/// <summary>Called by the island loop about once a second; releases GigaAM after two idle minutes.</summary>
	public void Tick()
	{
		if (!AssistantHub.View.Active && _lastTranscribe > 0.0 && AssistantHub.Now - _lastTranscribe > 120.0)
		{
			_ear.ReleaseTranscriber();
			_lastTranscribe = 0.0;
		}
	}

	private void Publish(AssistantView view)
	{
		AssistantHub.View = view;
	}

	private string T(string ru, string en)
	{
		if (!(_settings.Language == "en"))
		{
			return ru;
		}
		return en;
	}

	/// <summary>Tests the chosen provider and key from the settings page.</summary>
	public Task<string?> CheckProvider(AssistantSettings s, string clearKey)
	{
		LlmProvider llmProvider = LlmProviders.Find(s.Provider);
		if (llmProvider == null)
		{
			return Task.FromResult<string>(null);
		}
		return _llm.Check(new LlmTarget(llmProvider, s.Model, clearKey, s.ProviderExtra), CancellationToken.None);
	}

	public Task<IReadOnlyList<string>> OllamaModels()
	{
		return _llm.OllamaModels(CancellationToken.None);
	}

	/// <summary>The settings page's sample: cuts off whatever Moku is saying so the new voice plays at once.</summary>
	public void Preview(string text)
	{
		_voice.Stop();
		_voice.Say(text);
	}

	/// <summary>
	/// <c>--demo-assistant</c>: walks every look through every state with sample text and providers, for screenshots,
	/// without models or a microphone.
	/// </summary>
	public void StartDemo()
	{
		_demo = true;
		_ear.Stop();
		Task.Run(async delegate
		{
			await Task.Delay(2500).ConfigureAwait(continueOnCapturedContext: false);
			string[] looks = AssistantSettings.Looks;
			(string, uint)[] providers = new(string, uint)[3]
			{
				("anthropic", LlmProviders.TintOf("anthropic")),
				("yandex", LlmProviders.TintOf("yandex")),
				("ollama", LlmProviders.TintOf("ollama"))
			};
			int i = 0;
			while (true)
			{
				string look = looks[i % looks.Length];
				(string, uint) tuple = providers[i % providers.Length];
				double now = AssistantHub.Now;
				Publish(new AssistantView(AssistantPhase.Listening, now, "", "", "local", LlmProviders.LocalTint, look)
				{
					LookColor = _settings.LookColor,
					Lines = _settings.AnswerLines
				});
				string phrase = T("…сделай потише и поставь фокус на двадцать пять минут", "…turn it down a little and start a 25-minute focus");
				for (int j = 1; j <= phrase.Length; j += 3)
				{
					await Task.Delay(70).ConfigureAwait(continueOnCapturedContext: false);
					Publish(AssistantHub.View with
					{
						Transcript = phrase.Substring(0, j).TrimStart('…')
					});
				}
				Publish(AssistantHub.View with
				{
					Transcript = T("Сделай потише и поставь фокус на двадцать пять минут", "Turn it down a little and start a 25-minute focus")
				});
				await Task.Delay(1200).ConfigureAwait(continueOnCapturedContext: false);
				Publish(AssistantHub.View with
				{
					Phase = AssistantPhase.Thinking,
					PhaseAt = AssistantHub.Now,
					Provider = tuple.Item1,
					Tint = tuple.Item2
				});
				await Task.Delay(3200).ConfigureAwait(continueOnCapturedContext: false);
				if (i % 3 == 2)
				{
					// Every third round shows the error beat and the «Retry» card.
					Publish(AssistantHub.View with
					{
						Phase = AssistantPhase.Answering,
						PhaseAt = AssistantHub.Now,
						Answer = T("Claude: сеть недоступна. Проверьте подключение и попробуйте ещё раз.", "Claude: no connection. Check your network and try again."),
						Error = true,
						ErrorAt = AssistantHub.Now,
						CanRetry = true
					});
					await Task.Delay(4000).ConfigureAwait(continueOnCapturedContext: false);
				}
				else
				{
					string answer = ((i % 3 == 0) ? T("Громкость 30%. Фокус на 25 минут запущен — скажу, когда пора отдохнуть.", "Volume at 30%. Focus is on for 25 minutes — I'll tell you when to take a break.") : T("Небо голубое, потому что воздух рассеивает короткие волны сильнее длинных. Синий свет рассеивается примерно в пять раз сильнее красного, и он приходит к нам со всех сторон неба. На закате путь света через атмосферу длиннее, синий успевает рассеяться по дороге, и остаются оранжевые и красные тона. А ещё наши глаза чувствительнее к синему, чем к фиолетовому, поэтому небо кажется именно голубым.", "The sky looks blue because air scatters short waves of light more than long ones. Blue light scatters about five times more than red, so it reaches us from every part of the sky. At sunset the light travels through much more air, the blue is scattered away on the way, and the oranges and reds are left. Our eyes are also more sensitive to blue than to violet, which is why the sky looks blue rather than purple."));
					Publish(AssistantHub.View with
					{
						Phase = AssistantPhase.Answering,
						PhaseAt = AssistantHub.Now,
						Answer = "",
						Streaming = true,
						Speaking = true
					});
					for (int k = 1; k <= answer.Length; k += 4)
					{
						await Task.Delay(30).ConfigureAwait(continueOnCapturedContext: false);
						Publish(AssistantHub.View with
						{
							Answer = answer.Substring(0, k)
						});
					}
					Publish(AssistantHub.View with
					{
						Answer = answer,
						Streaming = false
					});
					await Task.Delay(2500).ConfigureAwait(continueOnCapturedContext: false);
					Publish(AssistantHub.View with
					{
						Speaking = false,
						DoneAt = AssistantHub.Now
					});
					await Task.Delay(1500).ConfigureAwait(continueOnCapturedContext: false);
					Publish(AssistantHub.View with
					{
						Phase = AssistantPhase.FollowUp,
						FollowUntil = AssistantHub.Now + 5.0
					});
					await Task.Delay(3000).ConfigureAwait(continueOnCapturedContext: false);
				}
				Publish(AssistantView.Off with
				{
					Look = look,
					PhaseAt = AssistantHub.Now
				});
				await Task.Delay(1500).ConfigureAwait(continueOnCapturedContext: false);
				i++;
			}
		});
		AssistantHub.Level = delegate
		{
			double now = AssistantHub.Now;
			double num = 0.5 + 0.5 * Math.Sin(now * 2.1) * Math.Sin(now * 0.7 + 1.0);
			double num2 = Math.Max(0.0, Math.Sin(now * 13.0)) * 0.6 + Math.Max(0.0, Math.Sin(now * 7.3 + 2.0)) * 0.4;
			return (float)Math.Clamp(num * num2 * 1.2, 0.05, 1.0);
		};
	}

	public void Dispose()
	{
		_turn?.Cancel();
		_download?.Cancel();
		_after?.Dispose();
		_ear.Dispose();
		_voice.Dispose();
		_llm.Dispose();
		_search.Dispose();
	}
}
