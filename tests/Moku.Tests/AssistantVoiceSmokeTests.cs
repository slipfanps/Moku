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

/// <summary>
/// Real synthesis with the downloaded voices, checked by transcribing the result back with GigaAM.
/// Runs only with MOKU_TTS_SMOKE=1 and the voices in %LOCALAPPDATA%\Moku\Assistant\Voices; otherwise
/// each test returns at once (it is a measurement, not a unit test).
/// </summary>
public class AssistantVoiceSmokeTests
{
	private readonly ITestOutputHelper _out;

	private const string Sentence = "Привет! Я Моку. Небо голубое, потому что воздух сильнее рассеивает синий свет.";

	public AssistantVoiceSmokeTests(ITestOutputHelper output)
	{
		_out = output;
	}

	private static bool Enabled => Environment.GetEnvironmentVariable("MOKU_TTS_SMOKE") == "1";

	[Theory]
	[InlineData("piper", "dmitri")]
	[InlineData("supertonic", "F1")]
	[InlineData("supertonic", "M2")]
	public void LocalVoiceSpeaksIntelligibly(string engine, string id)
	{
		VoiceOption voice = VoiceCatalog.Resolve(engine, id, "ru");
		if (!Enabled || !VoiceStore.IsReady(voice) || !ModelStore.IsReady(ModelStore.GigaAmV2))
		{
			return;
		}
		using SherpaVoice sherpaVoice = new SherpaVoice();
		SpeakOptions options = new SpeakOptions(100, 100, "ru", "", "", "");
		Stopwatch stopwatch = Stopwatch.StartNew();
		string text = ((engine == "supertonic") ? TtsText.ForVoice(Sentence, "ru") : Sentence);
		VoiceClip voiceClip = sherpaVoice.Synthesize("Привет!", voice, options, CancellationToken.None);
		long elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
		stopwatch.Restart();
		VoiceClip voiceClip2 = sherpaVoice.Synthesize(text, voice, options, CancellationToken.None);
		long elapsedMilliseconds2 = stopwatch.ElapsedMilliseconds;
		string text2 = Transcribe(voiceClip2);
		_out.WriteLine($"{voice.Name}: first word (cold, incl. model load) {elapsedMilliseconds} ms; sentence {voiceClip2.Seconds:0.0} s audio in {elapsedMilliseconds2} ms; heard \"{text2}\"");
		Assert.True(voiceClip.Samples.Length > 1000);
		Assert.Contains("небо голубое", text2);
		Assert.Contains("синий свет", text2);
	}

	[Fact]
	public void SpeakerFallsBackToWindowsForAMissingVoice()
	{
		if (!Enabled)
		{
			return;
		}
		using OneCoreVoice oneCoreVoice = new OneCoreVoice();
		Stopwatch stopwatch = Stopwatch.StartNew();
		VoiceClip voiceClip = oneCoreVoice.Synthesize("Сейчас пять часов.", VoiceCatalog.Resolve("onecore", "", "ru"), new SpeakOptions(100, 100, "ru", "", "", ""), CancellationToken.None);
		_out.WriteLine($"Windows voice: {voiceClip.Seconds:0.0} s audio in {stopwatch.ElapsedMilliseconds} ms");
		Assert.True(voiceClip.Samples.Length > 1000);
	}

	private static string Transcribe(VoiceClip clip)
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
