using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Moku.Configuration;
using Moku.Localization;
using Windows.Media.SpeechSynthesis;

namespace Moku.Services.Assistant;

/// <summary>
/// Moku's voice. Sentence by sentence, so a streamed answer starts speaking before the model has finished.
/// The chosen engine (Windows, Piper/Supertonic, Silero, a cloud voice) synthesises on this thread; any
/// failure or a voice that is not downloaded falls back to Windows. <see cref="Stages"/> run between
/// synthesis and playback (the hook for voice conversion). Playback goes into one WASAPI shared-mode
/// <see cref="Output"/> kept open between sentences; <see cref="Level"/> follows the speech envelope for the
/// answering animation.
/// </summary>
internal sealed class Speaker : IDisposable
{
	/// <summary>
	/// One shared-mode output that stays open while Moku talks and a little after. Sentences go in already at
	/// the device's own rate and channel count; silence fills the gaps, so the stream never ends on its own.
	/// A Bluetooth speaker then does not fall asleep between sentences (waking up it swallowed whole short
	/// phrases), and when the device drops the stream (a Bluetooth profile switch, a new default device) the
	/// failure is logged and a fresh output plays the rest.
	/// </summary>
	internal sealed class Output : ISampleProvider, IDisposable
	{
		private readonly object _gate = new object();

		private readonly Queue<float[]> _chunks = new Queue<float[]>();

		private float[]? _current;

		private int _offset;

		private long _left;

		private readonly Action<float>? _meter;

		private readonly WasapiOut _device;

		public WaveFormat WaveFormat { get; }

		public string Name { get; }

		/// <summary>Set when the device stopped the stream (with its exception, if it gave one).</summary>
		public volatile bool Stopped;

		public Exception? Failure { get; private set; }

		/// <summary>Samples (all channels) queued but not yet taken by the device.</summary>
		public long Left
		{
			get
			{
				lock (_gate)
				{
					return _left;
				}
			}
		}

		public Output(Action<float>? meter = null)
		{
			_meter = meter;
			using MMDeviceEnumerator mMDeviceEnumerator = new MMDeviceEnumerator();
			MMDevice defaultAudioEndpoint = mMDeviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
			Name = defaultAudioEndpoint.FriendlyName;
			WaveFormat mixFormat = defaultAudioEndpoint.AudioClient.MixFormat;
			WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(mixFormat.SampleRate, Math.Clamp(mixFormat.Channels, 1, 8));
			_device = new WasapiOut(defaultAudioEndpoint, AudioClientShareMode.Shared, useEventSync: true, 80);
			_device.Init(this);
			_device.PlaybackStopped += delegate(object? _, StoppedEventArgs e)
			{
				Failure = e.Exception;
				Stopped = true;
			};
			_device.Play();
		}

		/// <summary>The clip at the device's rate (WDL resampler) and channel count, interleaved.</summary>
		public float[] Convert(VoiceClip clip)
		{
			return Convert(clip, WaveFormat.SampleRate, WaveFormat.Channels);
		}

		internal static float[] Convert(VoiceClip clip, int rate, int channels)
		{
			ISampleProvider sampleProvider = new ClipProvider(clip);
			if (clip.SampleRate != rate)
			{
				sampleProvider = new NAudio.Wave.SampleProviders.WdlResamplingSampleProvider(sampleProvider, rate);
			}
			List<float> list = new List<float>((int)((long)clip.Samples.Length * (long)rate / Math.Max(1, clip.SampleRate)) + 4096);
			float[] array = new float[8192];
			int num;
			while ((num = sampleProvider.Read(array, 0, array.Length)) > 0)
			{
				for (int i = 0; i < num; i++)
				{
					list.Add(array[i]);
				}
			}
			float[] array2 = new float[list.Count * channels];
			for (int j = 0; j < list.Count; j++)
			{
				for (int k = 0; k < channels; k++)
				{
					array2[j * channels + k] = list[j];
				}
			}
			return array2;
		}

		public void Enqueue(float[] samples)
		{
			if (samples.Length == 0)
			{
				return;
			}
			lock (_gate)
			{
				_chunks.Enqueue(samples);
				_left += samples.Length;
			}
		}

		/// <summary>Drops everything not yet played and returns it (to replay on a fresh output).</summary>
		public float[] Clear()
		{
			lock (_gate)
			{
				List<float> list = new List<float>((int)Math.Min(_left, 50000000L));
				if (_current != null)
				{
					for (int i = _offset; i < _current.Length; i++)
					{
						list.Add(_current[i]);
					}
				}
				foreach (float[] chunk in _chunks)
				{
					list.AddRange(chunk);
				}
				_chunks.Clear();
				_current = null;
				_offset = 0;
				_left = 0L;
				return list.ToArray();
			}
		}

		public int Read(float[] buffer, int offset, int count)
		{
			int num = 0;
			lock (_gate)
			{
				while (num < count)
				{
					if (_current == null || _offset >= _current.Length)
					{
						if (_chunks.Count == 0)
						{
							break;
						}
						_current = _chunks.Dequeue();
						_offset = 0;
					}
					int num2 = Math.Min(count - num, _current.Length - _offset);
					// Element by element: NAudio hands over a byte[] dressed as float[] (WaveBuffer), and
					// Array.Copy/Array.Clear check the real element type and throw. That exception, swallowed
					// by PlaybackStopped, used to end every sentence in its first millisecond.
					for (int j = 0; j < num2; j++)
					{
						buffer[offset + num + j] = _current[_offset + j];
					}
					_offset += num2;
					num += num2;
					_left -= num2;
				}
			}
			if (_meter != null)
			{
				double num3 = 0.0;
				for (int i = 0; i < num; i++)
				{
					num3 += (double)(buffer[offset + i] * buffer[offset + i]);
				}
				_meter((num > 0) ? ((float)Math.Sqrt(num3 / (double)num)) : 0f);
			}
			for (int k = offset + num; k < offset + count; k++)
			{
				buffer[k] = 0f;
			}
			return count;
		}

		public void Dispose()
		{
			try
			{
				_device.Stop();
			}
			catch (Exception)
			{
			}
			_device.Dispose();
		}
	}

	private sealed class ClipProvider : ISampleProvider
	{
		private readonly float[] _samples;

		private int _position;

		public WaveFormat WaveFormat { get; }

		public ClipProvider(VoiceClip clip)
		{
			_samples = clip.Samples;
			WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(clip.SampleRate, 1);
		}

		public int Read(float[] buffer, int offset, int count)
		{
			int num = Math.Min(count, _samples.Length - _position);
			if (num <= 0)
			{
				return 0;
			}
			for (int i = 0; i < num; i++)
			{
				buffer[offset + i] = _samples[_position + i];
			}
			_position += num;
			return num;
		}
	}

	private readonly BlockingCollection<(string Text, int Generation)> _queue = new BlockingCollection<(string, int)>();

	private readonly Thread _thread;

	private volatile int _generation;

	private volatile float _level;

	private volatile bool _speaking;

	private volatile int _pending;

	/// <summary>The open output; created and closed on the voice thread only.</summary>
	private Output? _output;

	private DateTime _outputUsed;

	private volatile bool _warm;

	/// <summary>Why the chosen voice did not speak the current sentence (null when it did); voice thread only.</summary>
	private string? _fallback;

	/// <summary>How long the output stays open after the last sentence (and after <see cref="Warm"/>).</summary>
	private static readonly TimeSpan KeepOpen = TimeSpan.FromSeconds(20.0);

	private CancellationTokenSource _cancel = new CancellationTokenSource();

	private readonly OneCoreVoice _oneCore = new OneCoreVoice();

	private SherpaVoice? _sherpa;

	private SileroVoice? _silero;

	private TeraVoice? _tera;

	private Tera2Voice? _tera2;

	private CloudVoice? _cloud;

	private volatile AssistantSettings _settings = AssistantSettings.Default;

	/// <summary>Post-processing between synthesis and playback (voice conversion goes here later).</summary>
	public static readonly List<IVoiceStage> Stages = new List<IVoiceStage>();

	/// <summary>Voice, speed, pitch, style and keys all come from here; set it whenever the settings change.</summary>
	public AssistantSettings Settings
	{
		get
		{
			return _settings;
		}
		set
		{
			_settings = value;
		}
	}

	public float Level
	{
		get
		{
			if (!_speaking)
			{
				return 0f;
			}
			return _level;
		}
	}

	/// <summary>True while anything is queued or playing.</summary>
	public bool Busy
	{
		get
		{
			if (!_speaking)
			{
				return _pending > 0;
			}
			return true;
		}
	}

	public event Action<bool>? SpeakingChanged;

	/// <summary>Raised on the voice thread as each sentence starts playing (the answer card scrolls to it).</summary>
	public event Action<string>? SentenceStarted;

	public Speaker()
	{
		_thread = new Thread(Run)
		{
			IsBackground = true,
			Name = "Moku voice"
		};
		_thread.Start();
	}

	public static IReadOnlyList<(string Name, string Language)> Voices()
	{
		try
		{
			return SpeechSynthesizer.AllVoices.Select((VoiceInformation v) => (v.DisplayName, v.Language)).ToArray();
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: voices unavailable: " + ex.Message);
			return Array.Empty<(string, string)>();
		}
	}

	public void Say(string text)
	{
		string text2 = Clean(text);
		if (text2.Length != 0)
		{
			Interlocked.Increment(ref _pending);
			_queue.Add((text2, _generation));
		}
	}

	public void Stop()
	{
		Interlocked.Increment(ref _generation);
		CancellationTokenSource cancellationTokenSource = Interlocked.Exchange(ref _cancel, new CancellationTokenSource());
		cancellationTokenSource.Cancel();
		_output?.Clear();
	}

	/// <summary>Opens the output ahead of an answer (when Moku starts listening), so a sleeping Bluetooth speaker is awake by then.</summary>
	public void Warm()
	{
		_warm = true;
	}

	private static string Clean(string text)
	{
		string text2 = text.Replace("**", "").Replace("__", "").Replace("`", "")
			.Replace("#", "")
			.Replace("•", "")
			.Trim();
		return text2;
	}

	private void Run()
	{
		while (!_queue.IsCompleted)
		{
			(string, int) item;
			try
			{
				if (!_queue.TryTake(out item, 250))
				{
					Idle();
					continue;
				}
			}
			catch (InvalidOperationException)
			{
				break;
			}
			var (text, num) = item;
			Interlocked.Decrement(ref _pending);
			if (num != _generation)
			{
				continue;
			}
			try
			{
				AssistantSettings settings = _settings;
				VoiceOption voiceOption = VoiceCatalog.Resolve(settings.VoiceEngine, settings.Voice, settings.Language);
				ReleaseUnused(voiceOption.Engine);
				CancellationToken token = _cancel.Token;
				Stopwatch stopwatch = Stopwatch.StartNew();
				bool ru = Loc.Current.Code == "ru";
				_fallback = null;
				var (voiceClip, text2) = Synthesize(text, voiceOption, settings, token);
				long elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
				string text3 = ((_fallback == null) ? Loc.T("Speaking: {0}", voiceOption.Label(ru)) : Loc.T("{0} could not speak ({1}), so the Windows voice spoke.", voiceOption.Label(ru), _fallback));
				RvcModel? rvcModel = ((settings.RvcVoice.Length > 0) ? RvcVoices.Find(settings.RvcVoice) : null);
				if ((object)rvcModel != null)
				{
					try
					{
						voiceClip = RvcHelper.Shared.Convert(voiceClip, rvcModel, settings, token);
						text2 = text2 + " → RVC " + rvcModel.Name;
						text3 = text3 + " → RVC " + rvcModel.Name;
					}
					catch (OperationCanceledException)
					{
						throw;
					}
					catch (Exception ex)
					{
						Log.Write("Assistant: RVC " + rvcModel.Name + " skipped (" + ex.Message + ")");
						text3 = text3 + " " + Loc.T("RVC {0} skipped: {1}", rvcModel.Name, ex.Message);
					}
				}
				VoiceEffect? voiceEffect = VoiceEffects.Find(settings.VoiceEffect);
				if ((object)voiceEffect != null && settings.VoiceEffectStrength > 0)
				{
					voiceClip = VoiceEffects.Apply(voiceClip, voiceEffect, (double)settings.VoiceEffectStrength / 100.0);
					text2 = text2 + " + " + voiceEffect.Name;
					text3 = text3 + " + " + (ru ? voiceEffect.NameRu : voiceEffect.Name);
				}
				AssistantHub.SetVoiceNote(text3);
				foreach (IVoiceStage stage in Stages)
				{
					voiceClip = stage.Process(voiceClip, token);
				}
				if (num == _generation && voiceClip.Samples.Length != 0)
				{
					Log.Write($"Assistant: speaking {voiceClip.Seconds:0.0} s with {text2} (synthesis {elapsedMilliseconds} ms): \"{((text.Length > 60) ? (text.Substring(0, 60) + "…") : text)}\"");
					SentenceStarted?.Invoke(text);
					Play(voiceClip, num);
				}
			}
			catch (OperationCanceledException)
			{
			}
			catch (Exception ex2)
			{
				Log.Write("Assistant: speech output failed: " + ex2.Message);
			}
			if (_pending <= 0 || num != _generation)
			{
				SetSpeaking(on: false);
			}
		}
		_output?.Dispose();
		_output = null;
		_oneCore.Dispose();
		_sherpa?.Dispose();
		_silero?.Dispose();
		_tera?.Dispose();
		_tera2?.Dispose();
		_cloud?.Dispose();
		RvcHelper.Shared.Stop();
	}

	/// <summary>Between sentences: opens the output when asked to warm up, closes it after <see cref="KeepOpen"/> of silence.</summary>
	private void Idle()
	{
		if (_warm)
		{
			_warm = false;
			try
			{
				Open();
				_outputUsed = DateTime.UtcNow;
			}
			catch (Exception ex)
			{
				Log.Write("Assistant: audio output did not open: " + ex.Message);
			}
			// A TeraTTS voice takes ~3 s to load: do it while the user is still speaking.
			try
			{
				AssistantSettings settings = _settings;
				if (settings.VoiceEngine == VoiceCatalog.Tera)
				{
					VoiceOption voice = VoiceCatalog.Resolve(settings.VoiceEngine, settings.Voice, settings.Language);
					ReleaseUnused(voice.Engine);
					(_tera ?? (_tera = new TeraVoice())).Prepare(voice);
				}
				else if (settings.VoiceEngine == VoiceCatalog.Tera2)
				{
					VoiceOption voice2 = VoiceCatalog.Resolve(settings.VoiceEngine, settings.Voice, settings.Language);
					if (VoiceStore.IsReady(voice2))
					{
						ReleaseUnused(voice2.Engine);
						(_tera2 ?? (_tera2 = new Tera2Voice())).Prepare();
					}
				}
			}
			catch (Exception ex2)
			{
				Log.Write("Assistant: voice did not preload: " + ex2.Message);
			}
		}
		Output? output = _output;
		if (output != null && (output.Stopped || (output.Left == 0 && DateTime.UtcNow - _outputUsed > KeepOpen)))
		{
			if (output.Stopped)
			{
				Log.Write("Assistant: audio output stopped while idle" + ((output.Failure != null) ? (": " + output.Failure.Message) : ""));
			}
			output.Dispose();
			_output = null;
		}
	}

	private Output Open()
	{
		Output? output = _output;
		if (output != null && !output.Stopped)
		{
			return output;
		}
		output?.Dispose();
		output = (_output = new Output(Meter));
		Log.Write($"Assistant: audio output open on {output.Name} ({output.WaveFormat.SampleRate} Hz, {output.WaveFormat.Channels} ch)");
		return output;
	}

	private void Meter(float rms)
	{
		float num = Math.Clamp(rms * 4.5f, 0f, 1f);
		_level = ((num > _level) ? (_level * 0.3f + num * 0.7f) : (_level * 0.8f + num * 0.2f));
	}

	/// <summary>The chosen voice, or Windows when it cannot speak right now. Returns the clip and who spoke.</summary>
	private (VoiceClip Clip, string Who) Synthesize(string text, VoiceOption voice, AssistantSettings s, CancellationToken cancel)
	{
		SpeakOptions speakOptions = new SpeakOptions(s.VoiceRate, s.VoicePitch, s.Language, s.VoiceStyle, KeyFor(voice.Engine, s), (s.Provider == "yandex") ? s.ProviderExtra : "");
		if (voice.Engine != VoiceCatalog.OneCore)
		{
			try
			{
				IVoiceEngine voiceEngine = EngineFor(voice.Engine);
				string text2 = ((voice.Engine == VoiceCatalog.Supertonic || voice.Engine == VoiceCatalog.Silero || voice.Engine == VoiceCatalog.Tera || voice.Engine == VoiceCatalog.Tera2) ? TtsText.ForVoice(text, s.Language) : text);
				return (voiceEngine.Synthesize(text2, voice, speakOptions, cancel), voice.Name);
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (Exception ex2)
			{
				Log.Write("Assistant: " + voice.Name + " failed (" + ex2.Message + "); speaking with Windows instead.");
				_fallback = (VoiceCatalog.NeedsFiles(voice) && !VoiceStore.IsReady(voice)) ? Loc.T("it is not downloaded yet, press Download") : ((voice.Group == VoiceGroup.Cloud && KeyFor(voice.Engine, s).Length == 0) ? Loc.T("it needs a key") : ex2.Message);
			}
		}
		VoiceOption voice2 = ((voice.Engine == VoiceCatalog.OneCore) ? voice : VoiceCatalog.Resolve(VoiceCatalog.OneCore, "", s.Language));
		return (_oneCore.Synthesize(text, voice2, speakOptions, cancel), "Windows " + ((voice2.Id.Length > 0) ? voice2.Id : "voice"));
	}

	private static string KeyFor(string engine, AssistantSettings s)
	{
		return engine switch
		{
			VoiceCatalog.Yandex => Secret.Unprotect(s.KeyYandex),
			VoiceCatalog.OpenAi => Secret.Unprotect(s.KeyOpenAi),
			VoiceCatalog.ElevenLabs => Secret.Unprotect(s.KeyElevenLabs),
			_ => "",
		};
	}

	private IVoiceEngine EngineFor(string engine)
	{
		switch (engine)
		{
		case VoiceCatalog.Piper:
		case VoiceCatalog.Supertonic:
			return _sherpa ?? (_sherpa = new SherpaVoice());
		case VoiceCatalog.Silero:
			return _silero ?? (_silero = new SileroVoice());
		case VoiceCatalog.Tera:
			return _tera ?? (_tera = new TeraVoice());
		case VoiceCatalog.Tera2:
			return _tera2 ?? (_tera2 = new Tera2Voice());
		case VoiceCatalog.Yandex:
		case VoiceCatalog.OpenAi:
		case VoiceCatalog.ElevenLabs:
			return _cloud ?? (_cloud = new CloudVoice());
		default:
			return _oneCore;
		}
	}

	/// <summary>Frees the heavy engines (a loaded neural model, the Silero helper) once another voice is chosen.</summary>
	private void ReleaseUnused(string engine)
	{
		bool flag = engine == VoiceCatalog.Piper || engine == VoiceCatalog.Supertonic;
		if (!flag && _sherpa != null)
		{
			_sherpa.Dispose();
			_sherpa = null;
		}
		if (engine != VoiceCatalog.Silero && _silero != null)
		{
			_silero.Dispose();
			_silero = null;
		}
		if (engine != VoiceCatalog.Tera && _tera != null)
		{
			_tera.Dispose();
			_tera = null;
		}
		if (engine != VoiceCatalog.Tera2 && _tera2 != null)
		{
			_tera2.Dispose();
			_tera2 = null;
		}
	}

	/// <summary>
	/// Queues the clip into the open output and waits until the device has taken it (plus a little for the
	/// device's own latency, which is large on Bluetooth). A dropped stream is reopened up to twice and the
	/// unplayed rest goes on; every drop is logged with the device's reason.
	/// </summary>
	private void Play(VoiceClip clip, int generation)
	{
		Output output = Open();
		float[] samples = output.Convert(clip);
		output.Enqueue(samples);
		SetSpeaking(on: true);
		Stopwatch stopwatch = Stopwatch.StartNew();
		int num = 0;
		while (true)
		{
			if (generation != _generation)
			{
				output.Clear();
				break;
			}
			if (output.Stopped)
			{
				float[] array = output.Clear();
				Log.Write($"Assistant: audio output on {output.Name} dropped after {stopwatch.ElapsedMilliseconds} ms of {clip.Seconds:0.0} s" + ((output.Failure != null) ? (" (" + output.Failure.Message + ")") : "") + ((num < 2) ? "; reopening" : ""));
				WaveFormat waveFormat = output.WaveFormat;
				output.Dispose();
				_output = null;
				if (num++ >= 2 || array.Length == 0)
				{
					break;
				}
				output = Open();
				bool flag = output.WaveFormat.SampleRate == waveFormat.SampleRate && output.WaveFormat.Channels == waveFormat.Channels;
				output.Enqueue(flag ? array : output.Convert(clip));
			}
			if (output.Left == 0)
			{
				Thread.Sleep(Math.Min(400, 150 + (int)(Math.Max(0.0, clip.Seconds * 1000.0 - (double)stopwatch.ElapsedMilliseconds))));
				break;
			}
			Thread.Sleep(30);
		}
		_outputUsed = DateTime.UtcNow;
	}

	private void SetSpeaking(bool on)
	{
		if (_speaking != on)
		{
			_speaking = on;
			if (!on)
			{
				_level = 0f;
			}
			SpeakingChanged?.Invoke(on);
		}
	}

	/// <summary>Splits streamed text into speakable sentences; returns the unfinished tail.</summary>
	public static string TakeSentences(string buffer, List<string> into)
	{
		int num = 0;
		for (int i = 0; i < buffer.Length; i++)
		{
			char c = buffer[i];
			if ((c == '.' || c == '!' || c == '?' || c == '…' || c == '\n' || c == ';') && i + 1 < buffer.Length && char.IsWhiteSpace(buffer[i + 1]) && i - num >= 12)
			{
				into.Add(buffer.Substring(num, i + 1 - num).Trim());
				num = i + 1;
			}
		}
		return buffer.Substring(num);
	}

	public void Dispose()
	{
		Stop();
		_queue.CompleteAdding();
		_thread.Join(2000);
	}
}
