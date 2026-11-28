using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using NAudio.Wave;
using Moku.Configuration;
using SherpaOnnx;
using Windows.Media.SpeechSynthesis;

namespace Moku.Services.Assistant;

/// <summary>Mono audio ready to play: samples in -1…1 at <see cref="SampleRate"/>.</summary>
internal readonly record struct VoiceClip(float[] Samples, int SampleRate)
{
	public double Seconds => (SampleRate > 0) ? ((double)Samples.Length / (double)SampleRate) : 0.0;

	public static VoiceClip FromWav(byte[] wav)
	{
		using MemoryStream inputStream = new MemoryStream(wav);
		using WaveFileReader waveFileReader = new WaveFileReader(inputStream);
		ISampleProvider sampleProvider = waveFileReader.ToSampleProvider();
		int channels = sampleProvider.WaveFormat.Channels;
		List<float> list = new List<float>((int)(waveFileReader.SampleCount + 16));
		float[] array = new float[8192 * channels];
		int num;
		while ((num = sampleProvider.Read(array, 0, array.Length)) > 0)
		{
			for (int i = 0; i + channels <= num; i += channels)
			{
				float num2 = 0f;
				for (int j = 0; j < channels; j++)
				{
					num2 += array[i + j];
				}
				list.Add(num2 / (float)channels);
			}
		}
		return new VoiceClip(list.ToArray(), sampleProvider.WaveFormat.SampleRate);
	}

	public static VoiceClip FromPcm16(byte[] pcm, int sampleRate)
	{
		float[] array = new float[pcm.Length / 2];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = (float)BitConverter.ToInt16(pcm, i * 2) / 32768f;
		}
		return new VoiceClip(array, sampleRate);
	}

	/// <summary>A mono 16-bit PCM WAV file of the clip.</summary>
	public byte[] ToWav()
	{
		using MemoryStream memoryStream = new MemoryStream(44 + Samples.Length * 2);
		using (BinaryWriter binaryWriter = new BinaryWriter(memoryStream, Encoding.ASCII, leaveOpen: true))
		{
			binaryWriter.Write("RIFF"u8);
			binaryWriter.Write(36 + Samples.Length * 2);
			binaryWriter.Write("WAVEfmt "u8);
			binaryWriter.Write(16);
			binaryWriter.Write((short)1);
			binaryWriter.Write((short)1);
			binaryWriter.Write(SampleRate);
			binaryWriter.Write(SampleRate * 2);
			binaryWriter.Write((short)2);
			binaryWriter.Write((short)16);
			binaryWriter.Write("data"u8);
			binaryWriter.Write(Samples.Length * 2);
			float[] samples = Samples;
			foreach (float value in samples)
			{
				binaryWriter.Write((short)Math.Clamp(value * 32767f, -32768f, 32767f));
			}
		}
		return memoryStream.ToArray();
	}
}

/// <summary>What a voice needs to know besides the text.</summary>
internal sealed record SpeakOptions(int Rate, int Pitch, string Language, string Style, string Key, string Extra);

internal interface IVoiceEngine : IDisposable
{
	/// <summary>Called on the voice thread only; throws when the voice cannot speak (the caller falls back to Windows).</summary>
	VoiceClip Synthesize(string text, VoiceOption voice, SpeakOptions options, CancellationToken cancel);
}

/// <summary>
/// A step between synthesis and playback. Empty today; it is where a voice-conversion stage (RVC/Applio
/// "character" voices, researched separately) will plug in without touching the engines.
/// </summary>
internal interface IVoiceStage
{
	VoiceClip Process(VoiceClip clip, CancellationToken cancel);
}

/// <summary>Windows OneCore voices (Irina, Pavel…). Always available; the fallback for every other engine.</summary>
internal sealed class OneCoreVoice : IVoiceEngine
{
	private SpeechSynthesizer? _synthesizer;

	public VoiceClip Synthesize(string text, VoiceOption voice, SpeakOptions options, CancellationToken cancel)
	{
		if (_synthesizer == null)
		{
			_synthesizer = new SpeechSynthesizer();
		}
		IReadOnlyList<VoiceInformation> allVoices = SpeechSynthesizer.AllVoices;
		string prefix = ((options.Language == "en") ? "en" : "ru");
		VoiceInformation voiceInformation = allVoices.FirstOrDefault((VoiceInformation v) => voice.Engine == VoiceCatalog.OneCore && voice.Id.Length > 0 && v.DisplayName == voice.Id) ?? allVoices.FirstOrDefault((VoiceInformation v) => v.Language.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
		if (voiceInformation != null && _synthesizer.Voice.Id != voiceInformation.Id)
		{
			_synthesizer.Voice = voiceInformation;
		}
		_synthesizer.Options.SpeakingRate = Math.Clamp((double)options.Rate / 100.0, 0.5, 3.0);
		_synthesizer.Options.AudioPitch = Math.Clamp((double)options.Pitch / 100.0, 0.0, 2.0);
		using SpeechSynthesisStream speechSynthesisStream = _synthesizer.SynthesizeTextToStreamAsync(text).AsTask(cancel).GetAwaiter()
			.GetResult();
		using MemoryStream memoryStream = new MemoryStream();
		using (Stream stream = speechSynthesisStream.AsStreamForRead())
		{
			stream.CopyTo(memoryStream);
		}
		return VoiceClip.FromWav(memoryStream.ToArray());
	}

	public void Dispose()
	{
		_synthesizer?.Dispose();
		_synthesizer = null;
	}
}

/// <summary>
/// Piper and Supertonic 3 voices, in-process through sherpa-onnx. One model is kept loaded (the last voice
/// used). Piper's phonemes come from espeak-ng via piper-phonemize (GPL-3.0; private build only), because
/// sherpa-onnx 2.x no longer bundles espeak.
/// </summary>
internal sealed class SherpaVoice : IVoiceEngine
{
	private OfflineTts? _tts;

	private string _loaded = "";

	private static string _phonemizerData = "";

	public VoiceClip Synthesize(string text, VoiceOption voice, SpeakOptions options, CancellationToken cancel)
	{
		if (!VoiceStore.IsReady(voice))
		{
			throw new FileNotFoundException(voice.Name + " is not downloaded");
		}
		string text2 = ((voice.Engine == VoiceCatalog.Supertonic) ? "supertonic" : ("piper-" + voice.Id));
		if (_tts == null || _loaded != text2)
		{
			_tts?.Dispose();
			_tts = null;
			Stopwatch stopwatch = Stopwatch.StartNew();
			_tts = new OfflineTts(Config(voice));
			_loaded = text2;
			Log.Write($"Assistant: {voice.Name} loaded in {stopwatch.ElapsedMilliseconds} ms");
		}
		OfflineTtsGenerationConfig config = new OfflineTtsGenerationConfig();
		config.Speed = Math.Clamp((float)options.Rate / 100f, 0.5f, 2f);
		config.SilenceScale = 0.2f;
		config.Sid = voice.Sid;
		if (voice.Engine == VoiceCatalog.Supertonic)
		{
			config.NumSteps = 5;
			config.Extra = new Hashtable { ["lang"] = (options.Language == "en") ? "en" : "ru" };
		}
		else
		{
			config.PhonemeCodepoints = Phonemes(text, voice);
		}
		OfflineTtsGeneratedAudio offlineTtsGeneratedAudio = _tts.GenerateWithConfig(text, config, null);
		try
		{
			if (offlineTtsGeneratedAudio.NumSamples <= 0)
			{
				throw new IOException(voice.Name + " produced no audio");
			}
			return new VoiceClip(offlineTtsGeneratedAudio.Samples, offlineTtsGeneratedAudio.SampleRate);
		}
		finally
		{
			offlineTtsGeneratedAudio.Dispose();
		}
	}

	private static int[][] Phonemes(string text, VoiceOption voice)
	{
		string text2 = Path.Combine(VoiceStore.PiperFolder(voice.Id), "espeak-ng-data");
		if (_phonemizerData != text2)
		{
			PiperPhonemize.PiperPhonemizeApi.Initialize(text2);
			_phonemizerData = text2;
		}
		using PiperPhonemize.PhonemizeResult phonemizeResult = PiperPhonemize.PiperPhonemizeApi.Text(text, "ru");
		int[][] array = new int[phonemizeResult.NumSentences][];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = (from r in phonemizeResult.GetPhonemesAsString(i).EnumerateRunes()
				select r.Value).ToArray();
		}
		return array;
	}

	private static OfflineTtsConfig Config(VoiceOption voice)
	{
		OfflineTtsConfig result = new OfflineTtsConfig();
		result.Model.NumThreads = 2;
		result.Model.Provider = "cpu";
		result.Model.Debug = 0;
		result.MaxNumSentences = 1;
		if (voice.Engine == VoiceCatalog.Supertonic)
		{
			string supertonicPath = VoiceStore.SupertonicPath;
			OfflineTtsSupertonicModelConfig supertonic = result.Model.Supertonic;
			supertonic.DurationPredictor = Path.Combine(supertonicPath, "duration_predictor.int8.onnx");
			supertonic.TextEncoder = Path.Combine(supertonicPath, "text_encoder.int8.onnx");
			supertonic.VectorEstimator = Path.Combine(supertonicPath, "vector_estimator.int8.onnx");
			supertonic.Vocoder = Path.Combine(supertonicPath, "vocoder.int8.onnx");
			supertonic.TtsJson = Path.Combine(supertonicPath, "tts.json");
			supertonic.UnicodeIndexer = Path.Combine(supertonicPath, "unicode_indexer.bin");
			supertonic.VoiceStyle = Path.Combine(supertonicPath, "voice.bin");
			result.Model.Supertonic = supertonic;
		}
		else
		{
			string path = VoiceStore.PiperFolder(voice.Id);
			result.Model.Vits.Model = Path.Combine(path, "ru_RU-" + voice.Id + "-medium.onnx");
			result.Model.Vits.Tokens = Path.Combine(path, "tokens.txt");
			result.Model.Vits.NoiseScale = 0.667f;
			result.Model.Vits.NoiseScaleW = 0.8f;
			result.Model.Vits.LengthScale = 1f;
		}
		return result;
	}

	public void Dispose()
	{
		_tts?.Dispose();
		_tts = null;
		_loaded = "";
	}
}

/// <summary>Silero v5 through <see cref="SileroHelper"/>.</summary>
internal sealed class SileroVoice : IVoiceEngine
{
	private readonly SileroHelper _helper = new SileroHelper();

	public VoiceClip Synthesize(string text, VoiceOption voice, SpeakOptions options, CancellationToken cancel)
	{
		if (!VoiceStore.IsReady(voice))
		{
			throw new FileNotFoundException("Silero is not installed");
		}
		return _helper.Synthesize(text, voice.Id, VoiceCatalog.SileroModelOf(voice), VoiceCatalog.NeedsStress(voice), options.Rate, cancel);
	}

	public void Stop()
	{
		_helper.Stop();
	}

	public void Dispose()
	{
		_helper.Dispose();
	}
}

/// <summary>
/// Cloud voices with the user's own key: Yandex SpeechKit (v1 REST, raw LPCM), OpenAI TTS (gpt-4o-mini-tts with
/// style instructions, raw PCM) and ElevenLabs (multilingual v2, raw PCM). The answer text leaves the PC.
/// </summary>
internal sealed class CloudVoice : IVoiceEngine
{
	private readonly HttpClient _http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(30.0)
	};

	public CloudVoice()
	{
		_http.DefaultRequestHeaders.UserAgent.ParseAdd("Moku-Assistant/1.0");
	}

	public VoiceClip Synthesize(string text, VoiceOption voice, SpeakOptions options, CancellationToken cancel)
	{
		if (options.Key.Length == 0)
		{
			throw new InvalidOperationException(voice.Name + ": no key");
		}
		using HttpRequestMessage request = Request(text, voice, options);
		using HttpResponseMessage httpResponseMessage = _http.Send(request, cancel);
		byte[] array = httpResponseMessage.Content.ReadAsByteArrayAsync(cancel).GetAwaiter().GetResult();
		if (!httpResponseMessage.IsSuccessStatusCode)
		{
			string text2 = Encoding.UTF8.GetString(array);
			throw new IOException($"{voice.Name}: {(int)httpResponseMessage.StatusCode} {((text2.Length > 200) ? text2.Substring(0, 200) : text2)}");
		}
		return VoiceClip.FromPcm16(array, (voice.Engine == VoiceCatalog.Yandex) ? 48000 : 24000);
	}

	private static HttpRequestMessage Request(string text, VoiceOption voice, SpeakOptions o)
	{
		float num = Math.Clamp((float)o.Rate / 100f, 0.5f, 2f);
		switch (voice.Engine)
		{
		case VoiceCatalog.Yandex:
		{
			List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>
			{
				new KeyValuePair<string, string>("text", text),
				new KeyValuePair<string, string>("lang", (o.Language == "en") ? "en-US" : "ru-RU"),
				new KeyValuePair<string, string>("voice", voice.Id),
				new KeyValuePair<string, string>("speed", num.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture)),
				new KeyValuePair<string, string>("format", "lpcm"),
				new KeyValuePair<string, string>("sampleRateHertz", "48000")
			};
			if (o.Style.Trim().Length > 0)
			{
				list.Add(new KeyValuePair<string, string>("emotion", o.Style.Trim()));
			}
			if (o.Extra.Trim().Length > 0)
			{
				list.Add(new KeyValuePair<string, string>("folderId", o.Extra.Trim()));
			}
			HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, "https://tts.api.cloud.yandex.net/speech/v1/tts:synthesize")
			{
				Content = new FormUrlEncodedContent(list)
			};
			httpRequestMessage.Headers.Authorization = (o.Key.StartsWith("t1.", StringComparison.Ordinal) ? new AuthenticationHeaderValue("Bearer", o.Key) : new AuthenticationHeaderValue("Api-Key", o.Key));
			return httpRequestMessage;
		}
		case VoiceCatalog.OpenAi:
		{
			JsonObject jsonObject = new JsonObject
			{
				["model"] = "gpt-4o-mini-tts",
				["input"] = text,
				["voice"] = voice.Id,
				["response_format"] = "pcm",
				["speed"] = num
			};
			if (o.Style.Trim().Length > 0)
			{
				jsonObject["instructions"] = o.Style.Trim();
			}
			HttpRequestMessage httpRequestMessage2 = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/audio/speech")
			{
				Content = new StringContent(jsonObject.ToJsonString(), Encoding.UTF8, "application/json")
			};
			httpRequestMessage2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.Key);
			return httpRequestMessage2;
		}
		default:
		{
			JsonObject jsonObject2 = new JsonObject
			{
				["text"] = text,
				["model_id"] = "eleven_multilingual_v2",
				["voice_settings"] = new JsonObject
				{
					["stability"] = 0.5,
					["similarity_boost"] = 0.75,
					["speed"] = Math.Clamp(num, 0.7f, 1.2f)
				}
			};
			HttpRequestMessage httpRequestMessage3 = new HttpRequestMessage(HttpMethod.Post, "https://api.elevenlabs.io/v1/text-to-speech/" + Uri.EscapeDataString(voice.Id) + "?output_format=pcm_24000")
			{
				Content = new StringContent(jsonObject2.ToJsonString(), Encoding.UTF8, "application/json")
			};
			httpRequestMessage3.Headers.TryAddWithoutValidation("xi-api-key", o.Key);
			return httpRequestMessage3;
		}
		}
	}

	public void Dispose()
	{
		_http.Dispose();
	}
}
