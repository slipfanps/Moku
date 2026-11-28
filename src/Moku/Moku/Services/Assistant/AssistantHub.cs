using System;
using System.Diagnostics;

namespace Moku.Services.Assistant;

public enum AssistantPhase
{
	Idle,
	Listening,
	Thinking,
	Answering,
	FollowUp
}

/// <summary>
/// What the brow should show right now. Immutable and swapped whole, so the island renderer reads it
/// without locks; <see cref="AssistantHub.Level"/> is read every frame for the voice-following looks.
/// </summary>
public sealed record AssistantView(AssistantPhase Phase, double PhaseAt, string Transcript, string Answer, string Provider, uint Tint, string Look, bool Error = false)
{
	public static readonly AssistantView Off = new AssistantView(AssistantPhase.Idle, 0.0, "", "", "local", LlmProviders.LocalTint, "satellite");

	/// <summary>Moku's voice is playing (or sentences are queued).</summary>
	public bool Speaking { get; init; }

	/// <summary>The answer is still arriving from the AI.</summary>
	public bool Streaming { get; init; }

	/// <summary>When the answer was complete: the stream ended and the voice went quiet (0 until then).</summary>
	public double DoneAt { get; init; }

	/// <summary>When the error was shown (0 for none): the looks play their error beat from here.</summary>
	public double ErrorAt { get; init; }

	/// <summary>Start of the sentence being read aloud, as a character index into <see cref="Answer"/> (-1 when silent).</summary>
	public int SpokenAt { get; init; } = -1;

	/// <summary>«More» was pressed or the wheel turned: the card shows up to 14 lines and then scrolls.</summary>
	public bool Expanded { get; init; }

	/// <summary>The follow-up window: Moku listens without the wake word until then (0 when it does not).</summary>
	public double FollowUntil { get; init; }

	/// <summary>"accent", "provider" or "white" (<see cref="AssistantSettings.LookColor"/>).</summary>
	public string LookColor { get; init; } = "accent";

	/// <summary>Lines before «More» (<see cref="AssistantSettings.AnswerLines"/>).</summary>
	public int Lines { get; init; } = 6;

	/// <summary>The card is held open by a click on its text (until closed).</summary>
	public bool Pinned { get; init; }

	/// <summary>The answer has a «Retry» (an AI error) instead of the copy/replay actions.</summary>
	public bool CanRetry { get; init; }

	public bool Active => Phase != AssistantPhase.Idle;

	/// <summary>Shown with a provider dot and the provider's tint (everything but purely local answers).</summary>
	public bool Remote
	{
		get
		{
			if (Provider != "local")
			{
				return Provider.Length > 0;
			}
			return false;
		}
	}
}

/// <summary>The bridge between the assistant's threads and the island's render loop.</summary>
public static class AssistantHub
{
	private static readonly Stopwatch Clock = Stopwatch.StartNew();

	private static AssistantView _view = AssistantView.Off;

	public static double Now => Clock.Elapsed.TotalSeconds;

	public static AssistantView View
	{
		get
		{
			return System.Threading.Volatile.Read(ref _view);
		}
		set
		{
			System.Threading.Volatile.Write(ref _view, value);
			Changed?.Invoke();
		}
	}

	/// <summary>Voice level 0…1: the microphone while listening, Moku's own voice while answering.</summary>
	public static Func<float> Level { get; set; } = () => 0f;

	/// <summary>Raised from any thread; the app wakes its render loop.</summary>
	public static event Action? Changed;

	/// <summary>Model download progress for the settings page: (done, total, title); total 0 when idle.</summary>
	public static (long Done, long Total, string Title, string Error) Download { get; set; } = (0L, 0L, "", "");

	public static event Action? DownloadChanged;

	/// <summary>Settings page hooks, set by the app once the assistant exists. All return off the UI thread.</summary>
	public static Func<AssistantSettings, string, System.Threading.Tasks.Task<string?>>? CheckProvider { get; set; }

	public static Func<System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<string>>>? ListOllamaModels { get; set; }

	public static Action<AssistantSettings, string>? PreviewVoice { get; set; }

	public static Action? StartDownload { get; set; }

	/// <summary>
	/// Voice download progress: (voice key, done, total, what, error). Total is above 0 while a download runs
	/// (one at a time); after a failure the key and error stay until the next download starts.
	/// </summary>
	public static (string Key, long Done, long Total, string What, string Error) VoiceDownload { get; private set; } = ("", 0L, 0L, "", "");

	public static event Action? VoiceDownloadChanged;

	private static System.Threading.CancellationTokenSource? _voiceDownload;

	/// <summary>Downloads (or, for Silero, installs) a voice off the UI thread; one at a time.</summary>
	public static void StartVoiceDownload(VoiceOption voice)
	{
		if (_voiceDownload != null || VoiceStore.IsReady(voice))
		{
			return;
		}
		System.Threading.CancellationTokenSource cts = (_voiceDownload = new System.Threading.CancellationTokenSource());
		VoiceDownload = (voice.Key, 0L, Math.Max(1L, VoiceStore.MissingBytes(voice)), voice.Name, "");
		VoiceDownloadChanged?.Invoke();
		System.Threading.Tasks.Task.Run(async delegate
		{
			try
			{
				await VoiceStore.Download(voice, delegate(long done, long total, string what)
				{
					VoiceDownload = (voice.Key, done, Math.Max(total, done), what, "");
					VoiceDownloadChanged?.Invoke();
				}, cts.Token).ConfigureAwait(continueOnCapturedContext: false);
				VoiceDownload = ("", 0L, 0L, "", "");
			}
			catch (Exception ex)
			{
				Log.Write("Assistant: voice download failed: " + ex.Message);
				VoiceDownload = (voice.Key, 0L, 0L, voice.Name, ex.Message);
			}
			finally
			{
				_voiceDownload = null;
				cts.Dispose();
				VoiceDownloadChanged?.Invoke();
			}
		});
	}

	internal static void RaiseDownload()
	{
		DownloadChanged?.Invoke();
	}

	/// <summary>
	/// Which voice really spoke the last sentence, or why the chosen one could not (not downloaded, no key,
	/// helper failed) and Windows spoke instead. Shown under «Listen» so a fallback is never silent.
	/// </summary>
	public static string VoiceNote { get; private set; } = "";

	public static event Action? VoiceNoteChanged;

	internal static void SetVoiceNote(string note)
	{
		if (!(VoiceNote == note))
		{
			VoiceNote = note;
			VoiceNoteChanged?.Invoke();
		}
	}
}
