using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using Moku.Services.Assistant;
using SherpaOnnx;
using Xunit;
using Xunit.Abstractions;

namespace Moku.Tests;

/// <summary>
/// Speech recognition bench: 40 phrases (commands, questions, slang) spoken by the local voices, clean and as
/// a laptop microphone hears them (room echo, noise, low level), through every recognizer. Reports word error
/// rate, the share of phrases whose command comes out right, and time per phrase. Runs only with
/// MOKU_ASR_EVAL=1; candidate models live in MOKU_ASR_MODELS (default %TEMP%\claude\asr-eval\models).
/// The report goes to %TEMP%\claude\asr-eval\report.txt.
/// </summary>
public class AssistantAsrEvalTests
{
	private readonly ITestOutputHelper _out;

	public AssistantAsrEvalTests(ITestOutputHelper output)
	{
		_out = output;
	}

	internal static readonly string[] Phrases = new string[40]
	{
		"моку сделай погромче", "громкость на двадцать восемь", "поставь таймер на пять минут", "яркость на пятьдесят процентов", "включи музыку", "следующий трек", "открой телеграм", "сколько сейчас времени", "какая погода завтра", "напомни через десять минут выключить чайник",
		"сделай скриншот", "заблокируй компьютер", "моку выключи звук", "поставь будильник на семь утра", "сделай потише", "включи ночной свет", "какое сегодня число", "найди в интернете рецепт блинов", "сколько осталось на таймере", "моку повтори",
		"привет как дела", "ты кто такая", "расскажи анекдот", "как сварить борщ", "почему небо голубое", "что ты умеешь", "сколько будет семь умножить на восемь", "кофе или чай", "посоветуй фильм на вечер", "моку как у тебя дела сегодня",
		"иди нахуй", "ты тупая что ли", "чё как бро", "это база", "моку пошла нахуй", "слышь ты чё такая медленная", "хуй пососи", "ну ты и кринж", "сходи нахуй не хочешь", "заебала уже"
	};

	private static string Root => Path.Combine(Path.GetTempPath(), "claude", "asr-eval");

	private static string Models => Environment.GetEnvironmentVariable("MOKU_ASR_MODELS") ?? Path.Combine(Root, "models");

	private sealed record Clip(string Voice, int Index, string Condition, float[] Samples, int Rate);

	private sealed record Recognizer(string Name, Func<float[], int, string> Run, bool Grammar = false);

	[Fact]
	public void CompareRecognizers()
	{
		if (Environment.GetEnvironmentVariable("MOKU_ASR_EVAL") != "1")
		{
			return;
		}
		List<Clip> clips = Corpus();
		string only = Environment.GetEnvironmentVariable("MOKU_ASR_ONLY") ?? "";
		List<Recognizer> recognizers = Recognizers().Where(r => only.Length == 0 || only.Split(',').Any(o => r.Name.Contains(o, StringComparison.OrdinalIgnoreCase))).ToList();
		StringBuilder report = new StringBuilder();
		StringBuilder misses = new StringBuilder();
		report.AppendLine($"{clips.Count} clips: {clips.Select(c => c.Voice).Distinct().Count()} voices × {Phrases.Length} phrases × clean/laptop");
		report.AppendLine($"{"recognizer",-28} {"cond",-7} {"WER",6} {"intent",7} {"ms/phrase",9}");
		foreach (Recognizer recognizer in recognizers)
		{
			foreach (string condition in new[] { "clean", "laptop" })
			{
				int errors = 0;
				int words = 0;
				int intents = 0;
				int total = 0;
				long ms = 0L;
				foreach (Clip clip in clips.Where(c => c.Condition == condition))
				{
					string reference = Phrases[clip.Index];
					Stopwatch stopwatch = Stopwatch.StartNew();
					string hypothesis;
					try
					{
						hypothesis = Normalize(recognizer.Run(clip.Samples, clip.Rate));
					}
					catch (Exception ex)
					{
						hypothesis = "";
						misses.AppendLine($"{recognizer.Name}: {ex.Message}");
					}
					ms += stopwatch.ElapsedMilliseconds;
					string[] r = Words(reference);
					string[] h = Words(hypothesis);
					int num = Distance(r, h);
					errors += num;
					words += r.Length;
					bool flag = SameIntent(reference, hypothesis);
					intents += (flag ? 1 : 0);
					total++;
					if (num > 0 || !flag)
					{
						misses.AppendLine($"{recognizer.Name,-24} {condition,-6} {clip.Voice,-10} \"{reference}\" → \"{hypothesis}\"{(flag ? "" : "  [intent]")}");
					}
				}
				report.AppendLine($"{recognizer.Name,-28} {condition,-7} {100.0 * errors / Math.Max(1, words),5:0.0}% {100.0 * intents / Math.Max(1, total),6:0}% {ms / Math.Max(1, total),9}");
			}
		}
		Directory.CreateDirectory(Root);
		File.WriteAllText(Path.Combine(Root, "report.txt"), report.ToString() + Environment.NewLine + misses.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		_out.WriteLine(report.ToString());
	}

	private static bool SameIntent(string reference, string hypothesis)
	{
		bool startedWithWake = reference.StartsWith("моку ", StringComparison.Ordinal);
		AssistantIntent assistantIntent = IntentParser.Parse(SpeechEngine.StripWake(reference, startedWithWake), "ru");
		AssistantIntent assistantIntent2 = IntentParser.Parse(SpeechEngine.StripWake(hypothesis, startedWithWake), "ru");
		if (assistantIntent.Kind != assistantIntent2.Kind)
		{
			return false;
		}
		if (assistantIntent.Kind == IntentKind.None)
		{
			return true;
		}
		return assistantIntent.Number == assistantIntent2.Number && assistantIntent.Duration == assistantIntent2.Duration;
	}

	internal static string Normalize(string text)
	{
		string input = text.ToLowerInvariant().Replace('ё', 'е');
		input = Regex.Replace(input, @"[^\p{L}\p{N}\s]", " ");
		return Regex.Replace(input, @"\s+", " ").Trim();
	}

	private static string[] Words(string text)
	{
		return Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
	}

	private static int Distance(string[] a, string[] b)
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

	/// <summary>The phrases spoken by four voices (cached as WAV), each also degraded the way a laptop microphone hears it.</summary>
	private static List<Clip> Corpus()
	{
		string text = Path.Combine(Root, "corpus");
		Directory.CreateDirectory(text);
		(string, VoiceOption)[] array = new(string, VoiceOption)[4]
		{
			("supertF1", VoiceCatalog.Resolve("supertonic", "F1", "ru")),
			("supertM1", VoiceCatalog.Resolve("supertonic", "M1", "ru")),
			("piperDm", VoiceCatalog.Resolve("piper", "dmitri", "ru")),
			("windows", VoiceCatalog.Resolve("onecore", "", "ru"))
		};
		List<Clip> list = new List<Clip>();
		using SherpaVoice sherpaVoice = new SherpaVoice();
		using OneCoreVoice oneCoreVoice = new OneCoreVoice();
		SpeakOptions options = new SpeakOptions(100, 100, "ru", "", "", "");
		Random random = new Random(7);
		foreach (var (text2, voiceOption) in array)
		{
			if (voiceOption.Engine != "onecore" && !VoiceStore.IsReady(voiceOption))
			{
				continue;
			}
			for (int i = 0; i < Phrases.Length; i++)
			{
				string path = Path.Combine(text, $"{text2}_{i:00}.wav");
				VoiceClip voiceClip;
				if (File.Exists(path))
				{
					voiceClip = VoiceClip.FromWav(File.ReadAllBytes(path));
				}
				else
				{
					string text3 = Phrases[i].Replace("моку ", "Моку, ");
					voiceClip = ((voiceOption.Engine == "onecore") ? oneCoreVoice.Synthesize(text3, voiceOption, options, CancellationToken.None) : sherpaVoice.Synthesize(text3, voiceOption, options, CancellationToken.None));
					File.WriteAllBytes(path, Wav(voiceClip));
				}
				list.Add(new Clip(text2, i, "clean", voiceClip.Samples, voiceClip.SampleRate));
				list.Add(new Clip(text2, i, "laptop", Laptop(voiceClip, random), voiceClip.SampleRate));
			}
		}
		return list;
	}

	/// <summary>Room echo, fan-like noise 15 dB below the speech, a little mains hum and a quiet microphone (peak 0.1).</summary>
	private static float[] Laptop(VoiceClip clip, Random random)
	{
		VoiceEffect effect = new VoiceEffect("room", "Room", "Комната", Reverb: 0.3, Room: 0.55, Damp: 0.5);
		float[] samples = VoiceEffects.Apply(clip, effect, 1.0).Samples;
		double num = Math.Sqrt(samples.Select(s => (double)s * (double)s).Average());
		double num2 = num / Math.Pow(10.0, 0.75);
		float[] array = new float[samples.Length + clip.SampleRate / 4];
		double num3 = 0.0;
		double num4 = 0.0;
		for (int i = 0; i < array.Length; i++)
		{
			double num5 = random.NextDouble() * 2.0 - 1.0;
			num3 = 0.97 * num3 + 0.03 * num5;
			num4 = 0.6 * num4 + 0.4 * num5;
			double num6 = (num3 * 6.0 + num4 * 0.6) * num2 + 0.002 * Math.Sin(Math.PI * 2.0 * 50.0 * i / clip.SampleRate);
			int num7 = i - clip.SampleRate / 8;
			array[i] = (float)(((num7 >= 0 && num7 < samples.Length) ? samples[num7] : 0f) + num6);
		}
		float num8 = array.Max(Math.Abs);
		for (int j = 0; j < array.Length; j++)
		{
			array[j] *= 0.1f / num8;
		}
		return array;
	}

	private static byte[] Wav(VoiceClip clip)
	{
		using MemoryStream memoryStream = new MemoryStream();
		using BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
		binaryWriter.Write("RIFF"u8.ToArray());
		binaryWriter.Write(36 + clip.Samples.Length * 2);
		binaryWriter.Write("WAVEfmt "u8.ToArray());
		binaryWriter.Write(16);
		binaryWriter.Write((short)1);
		binaryWriter.Write((short)1);
		binaryWriter.Write(clip.SampleRate);
		binaryWriter.Write(clip.SampleRate * 2);
		binaryWriter.Write((short)2);
		binaryWriter.Write((short)16);
		binaryWriter.Write("data"u8.ToArray());
		binaryWriter.Write(clip.Samples.Length * 2);
		float[] samples = clip.Samples;
		foreach (float num in samples)
		{
			binaryWriter.Write((short)Math.Clamp(num * 32767f, -32768f, 32767f));
		}
		binaryWriter.Flush();
		return memoryStream.ToArray();
	}

	private List<Recognizer> Recognizers()
	{
		List<Recognizer> list = new List<Recognizer>();
		string text = ModelStore.PathOf(ModelStore.StreamingRu);
		if (ModelStore.IsReady(ModelStore.StreamingRu))
		{
			OnlineRecognizerConfig config = new OnlineRecognizerConfig();
			config.FeatConfig.SampleRate = 16000;
			config.FeatConfig.FeatureDim = 80;
			config.ModelConfig.Transducer.Encoder = Directory.GetFiles(text, "encoder*.onnx")[0];
			config.ModelConfig.Transducer.Decoder = Directory.GetFiles(text, "decoder*.onnx")[0];
			config.ModelConfig.Transducer.Joiner = Directory.GetFiles(text, "joiner*.onnx")[0];
			config.ModelConfig.Tokens = Path.Combine(text, "tokens.txt");
			config.ModelConfig.NumThreads = 1;
			config.DecodingMethod = "greedy_search";
			OnlineRecognizer online = new OnlineRecognizer(config);
			list.Add(new Recognizer("zipformer stream (now)", (float[] x, int rate) => Stream(online, x, rate)));
		}
		string text2 = Path.Combine(Models, "sherpa-onnx-streaming-t-one-russian-2025-09-08");
		if (Directory.Exists(text2))
		{
			OnlineRecognizerConfig config2 = new OnlineRecognizerConfig();
			config2.FeatConfig.SampleRate = 8000;
			config2.FeatConfig.FeatureDim = 80;
			config2.ModelConfig.ToneCtc.Model = Directory.GetFiles(text2, "*.onnx")[0];
			config2.ModelConfig.Tokens = Path.Combine(text2, "tokens.txt");
			config2.ModelConfig.NumThreads = 1;
			config2.DecodingMethod = "greedy_search";
			OnlineRecognizer tone = new OnlineRecognizer(config2);
			list.Add(new Recognizer("T-one stream", (float[] x, int rate) => Stream(tone, x, rate)));
		}
		if (ModelStore.IsReady(ModelStore.GigaAmV2))
		{
			list.Add(Offline("GigaAM v2 CTC (now)", ModelStore.PathOf(ModelStore.GigaAmV2), transducer: false));
		}
		string text3 = Path.Combine(Models, "sherpa-onnx-nemo-ctc-giga-am-v3-russian-2025-12-16");
		if (Directory.Exists(text3))
		{
			list.Add(Offline("GigaAM v3 CTC", text3, transducer: false));
		}
		string text4 = Path.Combine(Models, "sherpa-onnx-nemo-transducer-giga-am-v3-russian-2025-12-16");
		if (Directory.Exists(text4))
		{
			list.Add(Offline("GigaAM v3 RNNT", text4, transducer: true));
		}
		if (ModelStore.IsReady(ModelStore.VoskSmallRu))
		{
			VoskModel vosk = new VoskModel(ModelStore.PathOf(ModelStore.VoskSmallRu));
			List<string> list2 = IntentParser.Vocabulary().Concat(SpokenNumbers.GrammarWords).Concat(new[] { "моку", "мокко", "мока", "мокка", "маку" }).Distinct()
				.Where(w => w.Length > 0 && w.All(char.IsLetter))
				.ToList();
			string grammar = "[" + string.Join(",", list2.Select(w => "\"" + w + "\"")) + ",\"[unk]\"]";
			list.Add(new Recognizer("Vosk grammar (now)", delegate(float[] x, int rate)
			{
				using VoskGrammar voskGrammar = new VoskGrammar(vosk, 16000f, grammar);
				short[] array = To16k(x, rate).Select(s => (short)Math.Clamp(s * 32767f, -32768f, 32767f)).ToArray();
				voskGrammar.AcceptWaveform(array, array.Length);
				using JsonDocument jsonDocument = JsonDocument.Parse(voskGrammar.FinalResult());
				return (jsonDocument.RootElement.GetProperty("text").GetString() ?? "").Replace("[unk]", "");
			}, Grammar: true));
		}
		// The whole chain as the controller runs it. Old: grammar command first, then the stream's, then
		// GigaAM v2. New: act at once only when grammar and stream agree, otherwise GigaAM v3.
		Recognizer? g = list.FirstOrDefault(r => r.Name.StartsWith("Vosk"));
		Recognizer? s = list.FirstOrDefault(r => r.Name.StartsWith("zipformer"));
		Recognizer? v2 = list.FirstOrDefault(r => r.Name.StartsWith("GigaAM v2"));
		Recognizer? v3 = list.FirstOrDefault(r => r.Name.StartsWith("GigaAM v3 RNNT"));
		if (g != null && s != null && v2 != null && v3 != null)
		{
			list.Add(new Recognizer("Moku chain (old)", delegate(float[] x, int rate)
			{
				string text5 = SpeechEngine.StripWake(Normalize(g.Run(x, rate)));
				if (text5.Length > 0 && IntentParser.Parse(text5, "ru").Kind != IntentKind.None)
				{
					return text5;
				}
				string text6 = SpeechEngine.StripWake(Normalize(s.Run(x, rate)));
				return (text6.Length > 0 && IntentParser.Parse(text6, "ru").Kind != IntentKind.None) ? text6 : v2.Run(x, rate);
			}));
			list.Add(new Recognizer("Moku chain (new)", delegate(float[] x, int rate)
			{
				string text5 = SpeechEngine.StripWake(Normalize(g.Run(x, rate)));
				string text6 = SpeechEngine.StripWake(Normalize(s.Run(x, rate)));
				AssistantIntent grammar = ((text5.Length > 0) ? IntentParser.Parse(text5, "ru") : AssistantIntent.None);
				AssistantIntent stream = ((text6.Length > 0) ? IntentParser.Parse(text6, "ru") : AssistantIntent.None);
				return AssistantController.Agree(grammar, stream) ? text6 : v3.Run(x, rate);
			}));
		}
		return list;
	}

	private static Recognizer Offline(string name, string folder, bool transducer)
	{
		OfflineRecognizerConfig config = new OfflineRecognizerConfig();
		config.FeatConfig.SampleRate = 16000;
		config.FeatConfig.FeatureDim = 64;
		if (transducer)
		{
			config.ModelConfig.Transducer.Encoder = Directory.GetFiles(folder, "encoder*.onnx")[0];
			config.ModelConfig.Transducer.Decoder = Directory.GetFiles(folder, "decoder*.onnx")[0];
			config.ModelConfig.Transducer.Joiner = Directory.GetFiles(folder, "joiner*.onnx")[0];
			config.ModelConfig.ModelType = "nemo_transducer";
		}
		else
		{
			config.ModelConfig.NeMoCtc.Model = Directory.GetFiles(folder, "model*.onnx").OrderBy(f => f.Contains("int8") ? 0 : 1).First();
		}
		config.ModelConfig.Tokens = Path.Combine(folder, "tokens.txt");
		config.ModelConfig.NumThreads = 2;
		config.DecodingMethod = "greedy_search";
		OfflineRecognizer recognizer = new OfflineRecognizer(config);
		return new Recognizer(name, delegate(float[] x, int rate)
		{
			using OfflineStream offlineStream = recognizer.CreateStream();
			offlineStream.AcceptWaveform(rate, x);
			recognizer.Decode(offlineStream);
			return offlineStream.Result.Text;
		});
	}

	private static string Stream(OnlineRecognizer recognizer, float[] x, int rate)
	{
		using OnlineStream onlineStream = recognizer.CreateStream();
		int num = rate / 10;
		for (int i = 0; i < x.Length; i += num)
		{
			onlineStream.AcceptWaveform(rate, x.AsSpan(i, Math.Min(num, x.Length - i)).ToArray());
			while (recognizer.IsReady(onlineStream))
			{
				recognizer.Decode(onlineStream);
			}
		}
		onlineStream.AcceptWaveform(rate, new float[rate / 2]);
		onlineStream.InputFinished();
		while (recognizer.IsReady(onlineStream))
		{
			recognizer.Decode(onlineStream);
		}
		return recognizer.GetResult(onlineStream).Text;
	}

	/// <summary>Windowed-sinc resampling to 16 kHz (Vosk takes 16-bit samples at the rate it was opened with).</summary>
	private static float[] To16k(float[] x, int rate)
	{
		if (rate == 16000)
		{
			return x;
		}
		double num = (double)rate / 16000.0;
		double num2 = Math.Min(1.0, 1.0 / num) * 0.95;
		int num3 = 16;
		float[] array = new float[(int)((double)x.Length / num)];
		for (int i = 0; i < array.Length; i++)
		{
			double num4 = (double)i * num;
			int num5 = (int)num4;
			double num6 = 0.0;
			for (int j = num5 - (int)(num3 * num); j <= num5 + (int)(num3 * num); j++)
			{
				if (j >= 0 && j < x.Length)
				{
					double num7 = (num4 - (double)j) * num2;
					double num8 = ((Math.Abs(num7) < 1E-09) ? 1.0 : (Math.Sin(Math.PI * num7) / (Math.PI * num7)));
					double num9 = 0.5 + 0.5 * Math.Cos(Math.PI * (num4 - (double)j) / ((double)num3 * num + 1.0));
					num6 += (double)x[j] * num8 * num9 * num2;
				}
			}
			array[i] = (float)num6;
		}
		return array;
	}
}
