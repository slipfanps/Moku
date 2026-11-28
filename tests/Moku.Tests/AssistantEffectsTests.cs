using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Moku.Services.Assistant;
using SherpaOnnx;
using Xunit;
using Xunit.Abstractions;

namespace Moku.Tests;

public class AssistantEffectsTests
{
	private readonly ITestOutputHelper _out;

	public AssistantEffectsTests(ITestOutputHelper output)
	{
		_out = output;
	}

	private static VoiceClip Sine(double hz, double seconds, int rate = 24000)
	{
		float[] array = new float[(int)(seconds * (double)rate)];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = (float)(0.5 * Math.Sin(Math.PI * 2.0 * hz * (double)i / (double)rate));
		}
		return new VoiceClip(array, rate);
	}

	private static double Frequency(float[] x, int rate, int from, int count)
	{
		int num = 0;
		for (int i = from + 1; i < from + count && i < x.Length; i++)
		{
			if (x[i - 1] < 0f && x[i] >= 0f)
			{
				num++;
			}
		}
		return (double)num * (double)rate / (double)count;
	}

	[Theory]
	[InlineData("chipmunk", 9.0, 1.22)]
	[InlineData("goblin", 5.0, 1.08)]
	[InlineData("giant", -6.0, 0.86)]
	public void PitchAndTempoMoveAsThePresetSays(string key, double semitones, double tempo)
	{
		VoiceClip clip = Sine(200.0, 2.0);
		VoiceEffect effect = VoiceEffects.Find(key)! with { Drive = 0.0, Reverb = 0.0, Growl = 0.0 };
		VoiceClip voiceClip = VoiceEffects.Apply(clip, effect, 1.0);
		double num = Frequency(voiceClip.Samples, voiceClip.SampleRate, voiceClip.SampleRate / 4, voiceClip.SampleRate / 2);
		double num2 = 200.0 * Math.Pow(2.0, semitones / 12.0);
		Assert.InRange(num, num2 * 0.95, num2 * 1.05);
		Assert.InRange(voiceClip.Seconds, 2.0 / tempo * 0.95, 2.0 / tempo * 1.05);
	}

	[Fact]
	public void EveryPresetGivesCleanAudio()
	{
		VoiceClip clip = Sine(180.0, 1.5);
		foreach (VoiceEffect item in VoiceEffects.All)
		{
			VoiceClip voiceClip = VoiceEffects.Apply(clip, item, 1.0);
			Assert.True(voiceClip.Samples.Length > 1000, item.Key);
			Assert.DoesNotContain(voiceClip.Samples, s => float.IsNaN(s) || float.IsInfinity(s));
			Assert.True(voiceClip.Samples.Max(Math.Abs) <= 0.9f, item.Key + " clips");
			double num = 1.5 / item.Tempo + VoiceEffects.MaxTailSeconds + 0.35 + 0.05;
			Assert.True(voiceClip.Seconds <= num, $"{item.Key} runs {voiceClip.Seconds:0.00} s, more than {num:0.00} s");
		}
		Assert.Equal(8, VoiceEffects.All.Count);
		Assert.Equal(new[] { "Гоблин", "Великан", "Эльф", "Дракон", "Призрак", "Робот", "Бурундук", "Древний маг" }, VoiceEffects.All.Select(e => e.NameRu));
	}

	[Fact]
	public void ZeroStrengthLeavesTheVoiceAlone()
	{
		VoiceClip clip = Sine(200.0, 0.5);
		Assert.Same(clip.Samples, VoiceEffects.Apply(clip, VoiceEffects.Find("dragon")!, 0.0).Samples);
		Assert.Equal("none", new AssistantSettings { VoiceEffect = "bogus" }.Normalized().VoiceEffect);
	}

	[Fact]
	public void EffectsKeepSpeechIntelligible()
	{
		VoiceOption voice = VoiceCatalog.Resolve("supertonic", "F1", "ru");
		if (Environment.GetEnvironmentVariable("MOKU_TTS_SMOKE") != "1" || !VoiceStore.IsReady(voice) || !ModelStore.IsReady(ModelStore.GigaAmV2))
		{
			return;
		}
		using SherpaVoice sherpaVoice = new SherpaVoice();
		VoiceClip clip = sherpaVoice.Synthesize("Привет, я Моку. Поставлю фокус на двадцать пять минут.", voice, new SpeakOptions(100, 100, "ru", "", "", ""), CancellationToken.None);
		int num = 0;
		foreach (VoiceEffect item in VoiceEffects.All)
		{
			Stopwatch stopwatch = Stopwatch.StartNew();
			VoiceClip clip2 = VoiceEffects.Apply(clip, item, 0.7);
			long elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
			string text = Transcribe(clip2);
			bool flag = text.Contains("фокус") || text.Contains("минут") || text.Contains("привет");
			num += (flag ? 1 : 0);
			_out.WriteLine($"{item.NameRu}: {clip.Seconds:0.0} s → {clip2.Seconds:0.0} s in {elapsedMilliseconds} ms; heard \"{text}\"");
		}
		Assert.True(num >= 6, $"only {num} of 8 effects stayed intelligible");
	}

	internal static string Transcribe(VoiceClip clip)
	{
		string path = ModelStore.PathOf(ModelStore.GigaAmV2);
		OfflineRecognizerConfig config = new OfflineRecognizerConfig();
		config.FeatConfig.SampleRate = 16000;
		config.FeatConfig.FeatureDim = 64;
		config.ModelConfig.NeMoCtc.Model = Path.Combine(path, "model.int8.onnx");
		config.ModelConfig.Tokens = Path.Combine(path, "tokens.txt");
		config.ModelConfig.NumThreads = 2;
		config.DecodingMethod = "greedy_search";
		using OfflineRecognizer offlineRecognizer = new OfflineRecognizer(config);
		using OfflineStream offlineStream = offlineRecognizer.CreateStream();
		offlineStream.AcceptWaveform(clip.SampleRate, clip.Samples);
		offlineRecognizer.Decode(offlineStream);
		return offlineStream.Result.Text.ToLowerInvariant();
	}
}
