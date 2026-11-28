using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SherpaOnnx;

namespace Moku.Services.Assistant;

/// <summary>One spoken phrase: what the command grammar heard, what the open recogniser heard, and the audio.</summary>
internal sealed record Utterance(string GrammarText, string StreamText, float[] Audio, bool HeardSpeech, bool StartedWithWake);

/// <summary>
/// The offline ear. Runs on its own thread so neither the island loop nor the settings window ever waits on it.
/// Idle with the wake word on: Silero VAD gates everything, and only speech is shown to the spotter.
/// Listening: Vosk (closed command grammar) and the streaming zipformer (live text) hear the phrase together;
/// GigaAM v2 transcribes the whole phrase afterwards when it turns out to be a question.
/// </summary>
internal sealed class SpeechEngine : IDisposable
{
	private enum Mode
	{
		Off,
		Wake,
		Command
	}

	private const int Window = 512;

	private const float EndSilenceSeconds = 0.8f;

	private readonly AudioInput _input = new AudioInput();

	private readonly object _gate = new object();

	private Thread? _thread;

	private volatile bool _disposed;

	private volatile bool _muted;

	private Mode _mode;

	private Mode _wanted;

	private bool _alwaysOn;

	private volatile bool _preload;

	private double _preloadTried = -100.0;

	private volatile bool _reload;

	private string _device = "";

	private string _language = "ru";

	private float _noSpeechTimeout = 6f;

	private bool _startedWithWake;

	private VoiceActivityDetector? _vad;

	private OnlineRecognizer? _online;

	private OfflineRecognizer? _offline;

	private VoskModel? _vosk;

	private string _grammar = "";

	private string[] _wakeWords = Array.Empty<string>();

	private bool _wakeByVosk;

	private OnlineStream? _stream;

	private VoskGrammar? _command;

	private readonly System.Text.StringBuilder _commandHeard = new System.Text.StringBuilder();

	private VoskGrammar? _wake;

	private readonly List<float> _utterance = new List<float>();

	private readonly Queue<float[]> _preroll = new Queue<float[]>();

	private int _prerollSamples;

	private readonly List<float> _vadCarry = new List<float>();

	private bool _speech;

	private bool _heardSpeech;

	private double _silenceSince;

	private double _commandSince;

	private bool _wakeSegment;

	// Set when a phrase went on for a while without the name: nothing more is decoded until it ends.
	private bool _wakeSkipping;

	private double _wakeSegmentSince;

	private string _lastPartial = "";

	private double _lastDecode;

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	public event Action<string>? Partial;

	public event Action<Utterance>? Finished;

	public event Action? WakeHeard;

	public event Action<string>? Failed;

	public bool Loaded { get; private set; }

	public bool Listening => _mode == Mode.Command;

	public float Level => _input.Level;

	public string WakeSpotter
	{
		get
		{
			if (!_wakeByVosk)
			{
				return "zipformer";
			}
			return "vosk";
		}
	}

	/// <summary>(Re)configures the ear: which microphone, whether the wake word is listened for.</summary>
	public void Configure(AssistantSettings settings)
	{
		lock (_gate)
		{
			bool restart = _device != settings.Microphone || _language != settings.Language;
			_device = settings.Microphone;
			if (_language != settings.Language)
			{
				_language = settings.Language;
				_reload = true;
			}
			_alwaysOn = settings.ListensForWord;
			_preload = settings.Enabled;
			if (_wanted != Mode.Command)
			{
				_wanted = (_alwaysOn ? Mode.Wake : Mode.Off);
			}
			if (restart)
			{
				_input.Stop();
			}
			EnsureThread();
		}
	}

	public void Stop()
	{
		lock (_gate)
		{
			_alwaysOn = false;
			_preload = false;
			_wanted = Mode.Off;
		}
	}

	/// <summary>Starts hearing a phrase now (hotkey, follow-up). Gives up after <paramref name="noSpeechSeconds"/> of silence.</summary>
	public void Listen(float noSpeechSeconds = 6f)
	{
		lock (_gate)
		{
			_noSpeechTimeout = noSpeechSeconds;
			_startedWithWake = false;
			_wanted = Mode.Command;
			EnsureThread();
		}
	}

	public void Cancel()
	{
		lock (_gate)
		{
			_wanted = (_alwaysOn ? Mode.Wake : Mode.Off);
		}
	}

	/// <summary>While Moku speaks, the microphone hears Moku; those blocks are dropped.</summary>
	public void SetMuted(bool muted)
	{
		_muted = muted;
	}

	private void EnsureThread()
	{
		if (_thread == null)
		{
			_thread = new Thread(Run)
			{
				IsBackground = true,
				Name = "Moku speech",
				Priority = ThreadPriority.BelowNormal
			};
			_thread.Start();
		}
	}

	private double Now => _clock.Elapsed.TotalSeconds;

	private void Run()
	{
		while (!_disposed)
		{
			try
			{
				if (_reload)
				{
					_reload = false;
					Switch(Mode.Off);
					Unload();
					_preloadTried = -100.0;
				}
				Mode wanted;
				lock (_gate)
				{
					wanted = _wanted;
				}
				if (wanted != _mode)
				{
					Switch(wanted);
				}
				if (_mode == Mode.Off)
				{
					// Models load as soon as Moku is on, so the first hotkey press answers at once;
					// turning Moku off gives the memory back.
					if (_preload && !Loaded && Now - _preloadTried > 30.0 && ModelStore.AllReady(_language))
					{
						_preloadTried = Now;
						Load();
					}
					else if (!_preload && Loaded)
					{
						Unload();
					}
					Thread.Sleep(100);
					continue;
				}
				if (!_input.Blocks.TryTake(out float[] block, 120))
				{
					Tick();
					continue;
				}
				if (_muted)
				{
					continue;
				}
				Hear(block);
				Tick();
			}
			catch (Exception ex)
			{
				Log.Write("Assistant: speech loop error: " + ex);
				Failed?.Invoke(ex.Message);
				lock (_gate)
				{
					_wanted = Mode.Off;
				}
				Switch(Mode.Off);
				Thread.Sleep(500);
			}
		}
		Switch(Mode.Off);
		Unload();
	}

	private void Switch(Mode mode)
	{
		if (mode != Mode.Off && !Load())
		{
			lock (_gate)
			{
				_wanted = Mode.Off;
			}
			mode = Mode.Off;
		}
		Mode mode2 = _mode;
		_mode = mode;
		if (mode == Mode.Off)
		{
			_input.Stop();
			DropBlocks();
			EndWakeSegment();
			ResetCommand();
			_preroll.Clear();
			_prerollSamples = 0;
			return;
		}
		if (!_input.Running && !_input.Start(_device))
		{
			Failed?.Invoke("microphone");
			lock (_gate)
			{
				_wanted = Mode.Off;
			}
			_mode = Mode.Off;
			return;
		}
		if (mode == Mode.Command && mode2 != Mode.Command)
		{
			BeginCommand(fromWake: false);
		}
		else if (mode == Mode.Wake)
		{
			ResetCommand();
		}
	}

	private void DropBlocks()
	{
		float[] item;
		while (_input.Blocks.TryTake(out item))
		{
		}
	}

	private bool Load()
	{
		if (Loaded)
		{
			return true;
		}
		if (!ModelStore.AllReady(_language))
		{
			Failed?.Invoke("models");
			return false;
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		try
		{
			VadModelConfig config = new VadModelConfig();
			config.SileroVad.Model = ModelStore.Find(ModelStore.Vad, "silero_vad*.onnx") ?? "";
			config.SileroVad.Threshold = 0.5f;
			config.SileroVad.MinSilenceDuration = 0.3f;
			config.SileroVad.MinSpeechDuration = 0.15f;
			config.SileroVad.MaxSpeechDuration = 20f;
			config.SileroVad.WindowSize = Window;
			config.SampleRate = AudioInput.Rate;
			config.NumThreads = 1;
			config.Debug = 0;
			_vad = new VoiceActivityDetector(config, 30f);

			SpeechModel model = ((_language == "en") ? ModelStore.VoskSmallEn : ModelStore.VoskSmallRu);
			_vosk = new VoskModel(ModelStore.PathOf(model));
			IReadOnlyList<string> source = ((_language == "en") ? EnglishVocabulary() : IntentParser.Vocabulary().Concat(SpokenNumbers.GrammarWords).ToList());
			List<string> list = source.Distinct().ToList();
			string[] candidates = ((_language == "en") ? new string[2] { "moku", "mocha" } : new string[4] { "моку", "мокко", "мока", "мокка" });
			// The small model has no word list to ask (its FindWord answers -1 for most words), so every
			// grammar word goes in and Vosk drops what it does not know. The wake word stays with the
			// open zipformer, which writes «моку» close enough for HasWake.
			_wakeWords = candidates.Append("маку").ToArray();
			list.AddRange(_wakeWords);
			_wakeByVosk = false;
			list.Add("[unk]");
			// Plain UTF-8 JSON; VoskGrammar hands it over as UTF-8 bytes (the NuGet wrapper's ANSI marshalling loses Cyrillic).
			_grammar = "[" + string.Join(",", from w in list.Distinct()
				where w.Length > 0 && (w.All(char.IsLetter) || w == "[unk]")
				select "\"" + w + "\"") + "]";
			if (_language != "en" && ModelStore.IsReady(ModelStore.StreamingRu))
			{
				OnlineRecognizerConfig config2 = new OnlineRecognizerConfig();
				config2.FeatConfig.SampleRate = AudioInput.Rate;
				config2.FeatConfig.FeatureDim = 80;
				config2.ModelConfig.Transducer.Encoder = ModelStore.Find(ModelStore.StreamingRu, "encoder*.onnx") ?? "";
				config2.ModelConfig.Transducer.Decoder = ModelStore.Find(ModelStore.StreamingRu, "decoder*.onnx") ?? "";
				config2.ModelConfig.Transducer.Joiner = ModelStore.Find(ModelStore.StreamingRu, "joiner*.onnx") ?? "";
				config2.ModelConfig.Tokens = ModelStore.Find(ModelStore.StreamingRu, "tokens.txt") ?? "";
				config2.ModelConfig.NumThreads = 1;
				config2.ModelConfig.Provider = "cpu";
				config2.ModelConfig.Debug = 0;
				config2.DecodingMethod = "greedy_search";
				config2.EnableEndpoint = 0;
				_online = new OnlineRecognizer(config2);
			}
			Loaded = true;
			Log.Write($"Assistant: speech models loaded in {stopwatch.ElapsedMilliseconds} ms; grammar {list.Count} words; wake word by {WakeSpotter} ({string.Join("/", _wakeWords)})");
			return true;
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: speech models failed to load: " + ex);
			Failed?.Invoke("load");
			Unload();
			return false;
		}
	}

	private static IReadOnlyList<string> EnglishVocabulary()
	{
		return "stop cancel never mind pause play resume continue the music song track next skip previous last go back what's what is playing this mute unmute sound volume set to percent louder quieter softer up down turn it brightness brighter darker dimmer dim screen increase decrease focus start a timer for of minutes minute hours hour half an break take reset remind me in at tomorrow alarm wake night light on off do not disturb enable disable wifi bluetooth screenshot time date day today weather like how cold warm hot outside dollar euro rate price much search look google find open launch one two three four five six seven eight nine ten eleven twelve fifteen twenty thirty forty fifty sixty seventy eighty ninety hundred".Split(' ');
	}

	private void Unload()
	{
		EndWakeSegment();
		ResetCommand();
		lock (_offlineGate)
		{
			_offline?.Dispose();
			_offline = null;
		}
		_online?.Dispose();
		_online = null;
		_vad?.Dispose();
		_vad = null;
		_vosk?.Dispose();
		_vosk = null;
		Loaded = false;
	}

	private void Hear(float[] block)
	{
		_preroll.Enqueue(block);
		_prerollSamples += block.Length;
		while (_prerollSamples > 19200 && _preroll.Count > 1)
		{
			_prerollSamples -= _preroll.Dequeue().Length;
		}
		bool speech = _speech;
		_vadCarry.AddRange(block);
		while (_vadCarry.Count >= Window)
		{
			float[] samples = _vadCarry.GetRange(0, Window).ToArray();
			_vadCarry.RemoveRange(0, Window);
			_vad.AcceptWaveform(samples);
			speech = _vad.IsSpeechDetected();
			while (!_vad.IsEmpty())
			{
				_vad.Pop();
			}
		}
		if (speech && !_speech)
		{
			_silenceSince = 0.0;
		}
		else if (!speech && _speech)
		{
			_silenceSince = Now;
		}
		_speech = speech;
		if (_mode == Mode.Wake)
		{
			HearWake(block);
		}
		else if (_mode == Mode.Command)
		{
			HearCommand(block);
		}
	}

	private void HearWake(float[] block)
	{
		if (!_speech && _wakeSkipping && Now - _silenceSince > 0.4)
		{
			_wakeSkipping = false;
		}
		if (_speech && !_wakeSegment && !_wakeSkipping)
		{
			_wakeSegment = true;
			_wakeSegmentSince = Now;
			if (_wakeByVosk)
			{
				_wake = new VoskGrammar(_vosk, AudioInput.Rate, _grammar);
			}
			else if (_online != null)
			{
				_stream = _online.CreateStream();
			}
			foreach (float[] item in _preroll)
			{
				WakeFeed(item);
			}
			return;
		}
		if (!_wakeSegment)
		{
			return;
		}
		WakeFeed(block);
		string text = WakeText();
		if (HasWake(text))
		{
			Log.Write("Assistant: wake word heard (\"" + text + "\")");
			EndWakeSegment();
			lock (_gate)
			{
				_wanted = Mode.Command;
				_noSpeechTimeout = 5f;
				_startedWithWake = true;
			}
			_mode = Mode.Command;
			BeginCommand(fromWake: true);
			WakeHeard?.Invoke();
		}
		else if ((!_speech && Now - _silenceSince > 0.5) || Now - _wakeSegmentSince > 2.2)
		{
			_wakeSkipping = _speech;
			EndWakeSegment();
		}
	}

	private void WakeFeed(float[] block)
	{
		if (_wake != null)
		{
			short[] array = ToShorts(block);
			_wake.AcceptWaveform(array, array.Length);
		}
		else if (_stream != null)
		{
			_stream.AcceptWaveform(AudioInput.Rate, block);
		}
	}

	private string WakeText()
	{
		if (_wake != null)
		{
			return JsonText(_wake.PartialResult(), "partial");
		}
		if (_stream != null && _online != null)
		{
			while (_online.IsReady(_stream))
			{
				_online.Decode(_stream);
			}
			return _online.GetResult(_stream).Text.ToLowerInvariant();
		}
		return "";
	}

	internal static bool HasWake(string text)
	{
		foreach (string item in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
		{
			string text2 = item.Trim().ToLowerInvariant().Replace('ё', 'е');
			if (text2.Length >= 3 && text2.Length <= 5 && text2[0] == 'м' && Distance(text2, "моку") <= 1)
			{
				return true;
			}
			if (text2 == "мокку" || text2 == "мокко" || text2 == "moku" || text2 == "mocha")
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>One short word that is the name as a recogniser mishears it: «ноку», «ноко», «мог», «муку», «мака».</summary>
	private static readonly System.Text.RegularExpressions.Regex LooseWake = new System.Text.RegularExpressions.Regex("^[мнвб][оауые]?[кгх]{1,2}[оауеи]?$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

	private static readonly string[] WakePrefixes = new string[5] { "моку", "мокко", "мока", "муку", "ноку" };

	/// <summary>
	/// Drops the wake word from the front of a phrase. When «Моку» really started the phrase
	/// (<paramref name="startedWithWake"/>), its first word is the name as heard, so near misses go too
	/// («ноку», «мог», «муку») and a name glued to the next word is cut off («мокуты…» → «ты…»).
	/// </summary>
	internal static string StripWake(string text, bool startedWithWake = false)
	{
		List<string> list = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
		int i = 0;
		while (i < list.Count && i < 2 && HasWake(list[i]))
		{
			i++;
		}
		if (startedWithWake && i == 0 && list.Count > 0)
		{
			string text2 = list[0].ToLowerInvariant().Replace('ё', 'е');
			if (LooseWake.IsMatch(text2))
			{
				i = 1;
			}
			else if (list.Count > 1 && text2.Length <= 2 && LooseWake.IsMatch(text2 + list[1].ToLowerInvariant()))
			{
				i = 2;
			}
			else
			{
				string[] wakePrefixes = WakePrefixes;
				foreach (string text3 in wakePrefixes)
				{
					if (text2.StartsWith(text3, StringComparison.Ordinal) && text2.Length - text3.Length >= 3)
					{
						list[0] = text2.Substring(text3.Length);
						break;
					}
				}
			}
		}
		return string.Join(" ", list.Skip(i));
	}

	private static int Distance(string a, string b)
	{
		int[,] array = new int[a.Length + 1, b.Length + 1];
		for (int i = 0; i <= a.Length; i++)
		{
			array[i, 0] = i;
		}
		for (int j = 0; j <= b.Length; j++)
		{
			array[0, j] = j;
		}
		for (int k = 1; k <= a.Length; k++)
		{
			for (int l = 1; l <= b.Length; l++)
			{
				array[k, l] = Math.Min(Math.Min(array[k - 1, l] + 1, array[k, l - 1] + 1), array[k - 1, l - 1] + ((a[k - 1] != b[l - 1]) ? 1 : 0));
			}
		}
		return array[a.Length, b.Length];
	}

	private void EndWakeSegment()
	{
		_wakeSegment = false;
		_wake?.Dispose();
		_wake = null;
		if (_mode != Mode.Command)
		{
			_stream?.Dispose();
			_stream = null;
		}
	}

	private void BeginCommand(bool fromWake)
	{
		ResetCommand();
		_command = new VoskGrammar(_vosk, AudioInput.Rate, _grammar);
		_commandHeard.Clear();
		if (_online != null)
		{
			_stream = _online.CreateStream();
		}
		_commandSince = Now;
		_heardSpeech = fromWake;
		_lastPartial = "";
		_lastDecode = 0.0;
		if (fromWake)
		{
			foreach (float[] item in _preroll)
			{
				FeedCommand(item);
			}
		}
		_preroll.Clear();
		_prerollSamples = 0;
	}

	private void ResetCommand()
	{
		_command?.Dispose();
		_command = null;
		_stream?.Dispose();
		_stream = null;
		_utterance.Clear();
	}

	private void FeedCommand(float[] block)
	{
		_utterance.AddRange(block);
		if (_command != null)
		{
			short[] array = ToShorts(block);
			if (_command.AcceptWaveform(array, array.Length))
			{
				_commandHeard.Append(" ").Append(JsonText(_command.Result(), "text"));
			}
		}
		_stream?.AcceptWaveform(AudioInput.Rate, block);
	}

	private void HearCommand(float[] block)
	{
		FeedCommand(block);
		if (_speech)
		{
			_heardSpeech = true;
		}
		if (_stream != null && _online != null && Now - _lastDecode > 0.12)
		{
			_lastDecode = Now;
			while (_online.IsReady(_stream))
			{
				_online.Decode(_stream);
			}
			string text = _online.GetResult(_stream).Text.Trim().ToLowerInvariant();
			if (text != _lastPartial)
			{
				_lastPartial = text;
				Partial?.Invoke(text);
			}
		}
		else if (_stream == null && _command != null)
		{
			string text2 = JsonText(_command.PartialResult(), "partial");
			if (text2 != _lastPartial)
			{
				_lastPartial = text2;
				Partial?.Invoke(text2);
			}
		}
	}

	private void Tick()
	{
		if (_mode != Mode.Command)
		{
			return;
		}
		double num = Now - _commandSince;
		bool flag = _heardSpeech && !_speech && _silenceSince > 0.0 && Now - _silenceSince > (double)EndSilenceSeconds;
		bool flag2 = !_heardSpeech && num > (double)_noSpeechTimeout;
		if (flag || flag2 || num > 15.0)
		{
			Finish();
		}
	}

	private void Finish()
	{
		string grammarText = (_commandHeard.ToString() + " " + ((_command != null) ? JsonText(_command.FinalResult(), "text") : "")).Trim();
		_commandHeard.Clear();
		string text = _lastPartial;
		if (_stream != null && _online != null)
		{
			float[] samples = new float[AudioInput.Rate / 2];
			_stream.AcceptWaveform(AudioInput.Rate, samples);
			_stream.InputFinished();
			while (_online.IsReady(_stream))
			{
				_online.Decode(_stream);
			}
			text = _online.GetResult(_stream).Text.Trim().ToLowerInvariant();
		}
		Utterance obj = new Utterance(grammarText.Replace("[unk]", "").Trim(), text, _utterance.ToArray(), _heardSpeech, _startedWithWake);
		ResetCommand();
		lock (_gate)
		{
			_wanted = (_alwaysOn ? Mode.Wake : Mode.Off);
		}
		Switch(_wanted);
		Log.Write($"Assistant: phrase done ({(double)obj.Audio.Length / AudioInput.Rate:0.0} s, peak {Peak(obj.Audio):0.00}): grammar \"{obj.GrammarText}\", stream \"{obj.StreamText}\"");
		Finished?.Invoke(obj);
	}

	private readonly object _offlineGate = new object();

	private SpeechModel? _offlineModel;

	/// <summary>GigaAM v3 is a NeMo transducer, v2 a NeMo CTC model; both take 64 mel bins.</summary>
	internal static OfflineRecognizerConfig OfflineConfig(SpeechModel model)
	{
		OfflineRecognizerConfig config = new OfflineRecognizerConfig();
		config.FeatConfig.SampleRate = AudioInput.Rate;
		config.FeatConfig.FeatureDim = 64;
		if (model == ModelStore.GigaAmV3)
		{
			config.ModelConfig.Transducer.Encoder = ModelStore.Find(model, "encoder*.onnx") ?? "";
			config.ModelConfig.Transducer.Decoder = ModelStore.Find(model, "decoder*.onnx") ?? "";
			config.ModelConfig.Transducer.Joiner = ModelStore.Find(model, "joiner*.onnx") ?? "";
			config.ModelConfig.ModelType = "nemo_transducer";
		}
		else
		{
			config.ModelConfig.NeMoCtc.Model = ModelStore.Find(model, "model*.onnx") ?? "";
		}
		config.ModelConfig.Tokens = ModelStore.Find(model, "tokens.txt") ?? "";
		config.ModelConfig.NumThreads = 2;
		config.ModelConfig.Provider = "cpu";
		config.ModelConfig.Debug = 0;
		config.DecodingMethod = "greedy_search";
		return config;
	}

	/// <summary>
	/// A quiet microphone (laptop, far away) gets lifted to a normal level before the whole-phrase model:
	/// peak to 0.7, at most ×8 so a phrase of pure noise is not blown up.
	/// </summary>
	internal static float[] Louder(float[] audio)
	{
		float num = Peak(audio);
		if (num < 1E-04f || num >= 0.35f)
		{
			return audio;
		}
		float num2 = Math.Min(8f, 0.7f / num);
		float[] array = new float[audio.Length];
		for (int i = 0; i < audio.Length; i++)
		{
			array[i] = audio[i] * num2;
		}
		return array;
	}

	/// <summary>GigaAM v2 over a whole phrase, for questions. Call off the UI threads; ~0.2–0.6 s for a 5 s phrase.</summary>
	public string Transcribe(float[] audio)
	{
		if (audio.Length < 1600 || _language == "en")
		{
			return "";
		}
		lock (_offlineGate)
		{
			SpeechModel? model = ModelStore.Offline;
			if (_offline != null && model != _offlineModel)
			{
				_offline.Dispose();
				_offline = null;
			}
			if (_offline == null)
			{
				if (model == null)
				{
					return "";
				}
				_offline = new OfflineRecognizer(OfflineConfig(model));
				_offlineModel = model;
			}
			Stopwatch stopwatch = Stopwatch.StartNew();
			using OfflineStream offlineStream = _offline.CreateStream();
			offlineStream.AcceptWaveform(AudioInput.Rate, Louder(audio));
			_offline.Decode(offlineStream);
			string text = offlineStream.Result.Text.Trim();
			Log.Write($"Assistant: {model?.Title} {(double)audio.Length / AudioInput.Rate:0.0} s in {stopwatch.ElapsedMilliseconds} ms: \"{text}\"");
			return text;
		}
	}

	/// <summary>Loads the whole-phrase model in the background while the user is still speaking (first load ~1–2 s).</summary>
	public void PrepareTranscriber()
	{
		if (_language == "en" || _offline != null)
		{
			return;
		}
		Task.Run(delegate
		{
			try
			{
				lock (_offlineGate)
				{
					SpeechModel? offline = ModelStore.Offline;
					if (_offline == null && offline != null)
					{
						Stopwatch stopwatch = Stopwatch.StartNew();
						_offline = new OfflineRecognizer(OfflineConfig(offline));
						_offlineModel = offline;
						Log.Write($"Assistant: {offline.Title} loaded in {stopwatch.ElapsedMilliseconds} ms");
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Assistant: whole-phrase model failed to load: " + ex.Message);
			}
		});
	}

	/// <summary>Drops GigaAM from memory (about 250 MB) when it has not been needed for a while.</summary>
	public void ReleaseTranscriber()
	{
		Task.Run(delegate
		{
			lock (_offlineGate)
			{
				_offline?.Dispose();
				_offline = null;
			}
		});
	}

	private static float Peak(float[] audio)
	{
		float num = 0f;
		for (int i = 0; i < audio.Length; i++)
		{
			num = Math.Max(num, Math.Abs(audio[i]));
		}
		return num;
	}

	private static short[] ToShorts(float[] block)
	{
		short[] array = new short[block.Length];
		for (int i = 0; i < block.Length; i++)
		{
			array[i] = (short)Math.Clamp(block[i] * 32767f, -32768f, 32767f);
		}
		return array;
	}

	private static string JsonText(string json, string field)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			if (jsonDocument.RootElement.TryGetProperty(field, out var value))
			{
				return (value.GetString() ?? "").Trim();
			}
		}
		catch (JsonException)
		{
		}
		return "";
	}

	public void Dispose()
	{
		_disposed = true;
		Thread thread = _thread;
		if (thread != null && thread.IsAlive)
		{
			thread.Join(1500);
		}
		_input.Dispose();
	}
}
