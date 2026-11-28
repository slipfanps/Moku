using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Moku.Services.Assistant;
using SherpaOnnx;
using Xunit;
using Xunit.Abstractions;

namespace Moku.Tests;

/// <summary>TeraTTS voices: the ported G2P, the memory-mapped dictionary, the id layout, and (gated) a real voice.</summary>
public class AssistantTeraTests
{
	private readonly ITestOutputHelper _out;

	public AssistantTeraTests(ITestOutputHelper output)
	{
		_out = output;
	}

	[Theory]
	[InlineData("м+оку", "m o1 k u0")]
	[InlineData("кот", "k o1 t")]
	[InlineData("день", "dj e1 nj")]
	[InlineData("ёлка", "j o1 l k a0")]
	[InlineData("привет", "p rj i0 vj e0 t")]
	[InlineData("щи", "sch i1")]
	[InlineData("подъезд", "p o0 d j e0 z d")]
	public void RulesReadUnknownWords(string word, string expected)
	{
		Assert.Equal(expected, TeraG2P.Convert(word));
	}

	[Fact]
	public void DictionaryIsSearchedInPlaceAndTheLastHomographWins()
	{
		string path = Path.Combine(Path.GetTempPath(), "moku-tera-dict-" + Guid.NewGuid().ToString("N") + ".txt");
		File.WriteAllText(path, string.Join("\n", "а a0", "а a1", "абажур a0 b a0 zh u1 r", "замок z a0 m o1 k", "замок z a1 m o0 k", "моку m o1 k u0", "привет p rj i0 vj e1 t", "ёж j o1 sh") + "\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		try
		{
			using TeraDictionary teraDictionary = new TeraDictionary(path);
			Assert.Equal("a1", teraDictionary.Lookup("а"));
			Assert.Equal("z a1 m o0 k", teraDictionary.Lookup("замок"));
			Assert.Equal("p rj i0 vj e1 t", teraDictionary.Lookup("привет"));
			Assert.Equal("j o1 sh", teraDictionary.Lookup("ёж"));
			Assert.Null(teraDictionary.Lookup("зам"));
			Assert.Null(teraDictionary.Lookup("яблоко"));
			Assert.Null(teraDictionary.Lookup(""));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Fact]
	public void IdsFollowTheOriginalLayout()
	{
		Dictionary<string, long> map = new Dictionary<string, long>
		{
			["_"] = 0, ["^"] = 1, ["$"] = 2, [" "] = 3, [","] = 8, ["p"] = 40, ["a1"] = 15
		};
		long[] ids = TeraG2P.Ids(new[] { "p", "a1", "?" }, map);
		Assert.Equal(new long[15] { 0, 1, 0, 0, 0, 40, 0, 0, 0, 15, 0, 0, 0, 2, 0 }, ids);
		List<string> phonemes = TeraG2P.Phonemes("Привет, Моку!", w => (w == "привет") ? "p rj i0 vj e1 t" : null);
		Assert.Equal(new[] { "p", "rj", "i0", "vj", "e1", "t", ",", " ", "m", "o0", "k", "u0", "!" }, phonemes);
	}

	[Fact]
	public void TeraVoicesAreListedAndPinned()
	{
		string[] ids = VoiceCatalog.Local.Where(v => v.Engine == VoiceCatalog.Tera).Select(v => v.Id).ToArray();
		Assert.Equal(new[] { "glados2", "glados", "natasha", "girl_nice" }, ids);
		Assert.All(VoiceCatalog.Local.Where(v => v.Engine == VoiceCatalog.Tera), v => Assert.Contains("личного", v.LicenseRu));
		Assert.Equal(VoiceGroup.Local, VoiceCatalog.GroupOf(VoiceCatalog.Tera));
		Assert.True(VoiceCatalog.NeedsFiles(VoiceCatalog.Local.First(v => v.Engine == VoiceCatalog.Tera)));
	}

	/// <summary>
	/// Real install and synthesis (MOKU_TERA_SMOKE=1; downloads Наташа and the dictionary, 217 MB, into the voices
	/// folder through the app's own pinned-hash installer), checked by transcribing with GigaAM.
	/// </summary>
	[Fact]
	public void NatashaSpeaksIntelligibly()
	{
		if (Environment.GetEnvironmentVariable("MOKU_TERA_SMOKE") != "1")
		{
			return;
		}
		string id = Environment.GetEnvironmentVariable("MOKU_TERA_VOICE") ?? "natasha";
		VoiceOption voice = VoiceCatalog.Resolve(VoiceCatalog.Tera, id, "ru");
		Assert.Equal(VoiceCatalog.Tera, voice.Engine);
		if (!VoiceStore.IsReady(voice))
		{
			Stopwatch stopwatch = Stopwatch.StartNew();
			VoiceStore.Download(voice, delegate
			{
			}, CancellationToken.None).GetAwaiter().GetResult();
			_out.WriteLine($"installed in {stopwatch.Elapsed.TotalSeconds:0} s");
		}
		Assert.True(VoiceStore.IsReady(voice));
		using TeraVoice teraVoice = new TeraVoice();
		SpeakOptions options = new SpeakOptions(100, 100, "ru", "", "", "");
		Stopwatch stopwatch2 = Stopwatch.StartNew();
		VoiceClip voiceClip = teraVoice.Synthesize("Привет!", voice, options, CancellationToken.None);
		long elapsedMilliseconds = stopwatch2.ElapsedMilliseconds;
		string text = TtsText.ForVoice("Привет, я Моку. Небо голубое, потому что воздух сильнее рассеивает синий свет. Поставлю фокус на 25 минут.", "ru");
		stopwatch2.Restart();
		VoiceClip voiceClip2 = teraVoice.Synthesize(text, voice, options, CancellationToken.None);
		long elapsedMilliseconds2 = stopwatch2.ElapsedMilliseconds;
		string text2 = Transcribe(voiceClip2);
		_out.WriteLine($"{voice.Name}: first word (cold, incl. load) {elapsedMilliseconds} ms; {voiceClip2.Seconds:0.0} s of audio in {elapsedMilliseconds2} ms; heard \"{text2}\"");
		File.WriteAllText(Path.Combine(Path.GetTempPath(), "claude", "tera-smoke.txt"), $"cold {elapsedMilliseconds} ms; {voiceClip2.Seconds:0.0} s in {elapsedMilliseconds2} ms; heard \"{text2}\"");
		Assert.True(voiceClip.Samples.Length > 1000);
		Assert.Contains("небо голубое", text2);
		Assert.Contains("минут", text2);
	}

	private static string Transcribe(VoiceClip clip)
	{
		SpeechModel model = ModelStore.Offline ?? ModelStore.GigaAmV2;
		using OfflineRecognizer offlineRecognizer = new OfflineRecognizer(SpeechEngine.OfflineConfig(model));
		using OfflineStream offlineStream = offlineRecognizer.CreateStream();
		offlineStream.AcceptWaveform(clip.SampleRate, clip.Samples);
		offlineRecognizer.Decode(offlineStream);
		return offlineStream.Result.Text.ToLowerInvariant();
	}
}
