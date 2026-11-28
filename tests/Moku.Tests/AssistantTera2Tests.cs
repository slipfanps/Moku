using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using Moku.Services.Assistant;
using SherpaOnnx;
using Xunit;
using Xunit.Abstractions;

namespace Moku.Tests;

/// <summary>TeraTTSv2: the .npy styles, the dictionary-mode stress, the text the encoder gets, and (gated) the real voices.</summary>
public class AssistantTera2Tests
{
	private readonly ITestOutputHelper _out;

	public AssistantTera2Tests(ITestOutputHelper output)
	{
		_out = output;
	}

	[Fact]
	public void NpyStylesAreRead()
	{
		string path = Path.Combine(Path.GetTempPath(), "moku-npy-" + Guid.NewGuid().ToString("N") + ".npy");
		string text = "{'descr': '<f4', 'fortran_order': False, 'shape': (1, 2, 3), }";
		text = text.PadRight(117) + "\n";
		using (BinaryWriter binaryWriter = new BinaryWriter(File.Create(path)))
		{
			binaryWriter.Write(new byte[8] { 147, 78, 85, 77, 80, 89, 1, 0 });
			binaryWriter.Write((ushort)text.Length);
			binaryWriter.Write(Encoding.ASCII.GetBytes(text));
			for (int i = 0; i < 6; i++)
			{
				binaryWriter.Write((float)i * 0.5f);
			}
		}
		try
		{
			float[] array = Npy.ReadFloat32(path, out int[] shape);
			Assert.Equal(new[] { 1, 2, 3 }, shape);
			Assert.Equal(new[] { 0f, 0.5f, 1f, 1.5f, 2f, 2.5f }, array);
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Fact]
	public void StressComesFromTheDictionaryOntoTheOriginalCasing()
	{
		string dir = Path.Combine(Path.GetTempPath(), "moku-stress-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try
		{
			WriteGzJson(Path.Combine(dir, "accents.json.gz"), "{\"привет\": \"прив+ет\", \"моку\": \"м+оку\", \"ёлка\": \"+ёлка\", \"небо\": \"н+ебо\"}");
			WriteGzJson(Path.Combine(dir, "yo_words.json.gz"), "{\"елка\": \"ёлка\"}");
			TeraStress.BuildSorted(Path.Combine(dir, "accents.json.gz"), Path.Combine(dir, "accents.txt"));
			using TeraStress teraStress = new TeraStress(Path.Combine(dir, "accents.txt"), Path.Combine(dir, "yo_words.json.gz"));
			Assert.Equal("Прив+ет, М+оку! +Ёлка и н+ебо, +о кто-то", teraStress.Process("Привет, Моку! Елка и небо, о… кто-то"));
			Assert.Equal("+о", teraStress.Process("о"));
			Assert.Equal("незнакомое", teraStress.Process("незнакомое"));
		}
		finally
		{
			Directory.Delete(dir, recursive: true);
		}
	}

	[Fact]
	public void TheEncoderGetsTaggedNfkdText()
	{
		int[] array = new int[65536];
		Array.Fill(array, -1);
		string text = "<>/ru +,.!?абвгдеёжзийклмнопрстуфхцчшщъыьэюяАБВГДЕЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ̆̈";
		for (int i = 0; i < text.Length; i++)
		{
			array[text[i]] = i + 1;
		}
		string text2 = Tera2Voice.PrepareText("Привет,Моку!Й ё ☺", array, s => s.Replace("Привет", "Прив+ет"));
		Assert.StartsWith("<ru>Прив+ет, Моку! ", text2);
		Assert.EndsWith("</ru>", text2);
		Assert.DoesNotContain("☺", text2);
		Assert.Contains("Й", text2);
		Assert.Contains("ё", text2);
		Assert.Equal(text2.Length, Tera2Voice.Ids(text2, array).Length);
		float[] array2 = Tera2Voice.Noise(10000, 1234);
		Assert.InRange(array2.Average(), -0.05, 0.05);
		Assert.InRange(array2.Select(x => (double)x * x).Average(), 0.9, 1.1);
		Assert.Equal(array2, Tera2Voice.Noise(10000, 1234));
	}

	[Fact]
	public void Tera2VoicesAreListed()
	{
		Assert.Equal(new[] { "ru_f1", "ru_m5", "ru_f2", "ru_m1" }, VoiceCatalog.Local.Where(v => v.Engine == VoiceCatalog.Tera2).Select(v => v.Id));
		Assert.Equal(VoiceGroup.Local, VoiceCatalog.GroupOf(VoiceCatalog.Tera2));
		Assert.True(VoiceCatalog.NeedsFiles(VoiceCatalog.Local.First(v => v.Engine == VoiceCatalog.Tera2)));
	}

	/// <summary>Real install (MOKU_TERA2_SMOKE=1; about 410 MB through the app's pinned-hash installer) and both recommended voices, checked by GigaAM.</summary>
	[Fact]
	public void TeraTts2SpeaksIntelligibly()
	{
		if (Environment.GetEnvironmentVariable("MOKU_TERA2_SMOKE") != "1")
		{
			return;
		}
		VoiceOption voiceOption = VoiceCatalog.Resolve(VoiceCatalog.Tera2, "ru_f1", "ru");
		if (!VoiceStore.IsReady(voiceOption))
		{
			Stopwatch stopwatch = Stopwatch.StartNew();
			VoiceStore.Download(voiceOption, delegate
			{
			}, CancellationToken.None).GetAwaiter().GetResult();
			_out.WriteLine($"installed in {stopwatch.Elapsed.TotalSeconds:0} s");
		}
		using Tera2Voice tera2Voice = new Tera2Voice();
		SpeakOptions options = new SpeakOptions(100, 100, "ru", "", "", "");
		StringBuilder stringBuilder = new StringBuilder();
		string text = TtsText.ForVoice("Привет, я Моку. Небо голубое, потому что воздух сильнее рассеивает синий свет. Поставлю фокус на 25 минут.", "ru");
		foreach (string item in new[] { "ru_f1", "ru_m5", "ru_f2", "ru_m1" })
		{
			VoiceOption voice = VoiceCatalog.Resolve(VoiceCatalog.Tera2, item, "ru");
			Stopwatch stopwatch2 = Stopwatch.StartNew();
			VoiceClip voiceClip = tera2Voice.Synthesize("Привет!", voice, options, CancellationToken.None);
			long elapsedMilliseconds = stopwatch2.ElapsedMilliseconds;
			stopwatch2.Restart();
			VoiceClip voiceClip2 = tera2Voice.Synthesize(text, voice, options, CancellationToken.None);
			long elapsedMilliseconds2 = stopwatch2.ElapsedMilliseconds;
			string text2 = Transcribe(voiceClip2);
			string text3 = $"{voice.Name}: first word {elapsedMilliseconds} ms ({voiceClip.Seconds:0.0} s); {voiceClip2.Seconds:0.0} s of audio in {elapsedMilliseconds2} ms; heard \"{text2}\"";
			_out.WriteLine(text3);
			stringBuilder.AppendLine(text3);
			Assert.Contains("небо голубое", text2);
		}
		File.WriteAllText(Path.Combine(Path.GetTempPath(), "claude", "tera2-smoke.txt"), stringBuilder.ToString());
	}

	private static void WriteGzJson(string path, string json)
	{
		using FileStream stream = File.Create(path);
		using GZipStream gZipStream = new GZipStream(stream, CompressionLevel.Fastest);
		byte[] bytes = Encoding.UTF8.GetBytes(json);
		gZipStream.Write(bytes, 0, bytes.Length);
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
