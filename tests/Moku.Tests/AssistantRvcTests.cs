using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using Moku.Services.Assistant;
using Xunit;
using Xunit.Abstractions;

namespace Moku.Tests;

public class AssistantRvcTests
{
	private readonly ITestOutputHelper _out;

	public AssistantRvcTests(ITestOutputHelper output)
	{
		_out = output;
	}

	private static string TempDir()
	{
		string text = Path.Combine(Path.GetTempPath(), "moku-rvc-tests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(text);
		return text;
	}

	[Fact]
	public void ScanFindsModelsIndexesAndZips()
	{
		string text = TempDir();
		try
		{
			Directory.CreateDirectory(Path.Combine(text, "Alice"));
			File.WriteAllText(Path.Combine(text, "Alice", "alice.pth"), "x");
			File.WriteAllText(Path.Combine(text, "Alice", "trained_IVF1_alice_v2.index"), "x");
			File.WriteAllText(Path.Combine(text, "Alice", "added_IVF1_alice_v2.index"), "x");
			File.WriteAllText(Path.Combine(text, "loose.pth"), "x");
			using (ZipArchive zipArchive = ZipFile.Open(Path.Combine(text, "Bob voice.zip"), ZipArchiveMode.Create))
			{
				foreach (string item in new[] { "model/bob.pth", "../../escape.index", "run_me.py" })
				{
					using Stream stream = zipArchive.CreateEntry(item).Open();
					stream.Write(new byte[3] { 1, 2, 3 });
				}
			}
			RvcModel[] array = RvcVoices.Scan(text).ToArray();
			Assert.Equal(new[] { "alice", "bob", "loose" }, array.Select(m => m.Name));
			Assert.EndsWith("added_IVF1_alice_v2.index", array[0].IndexPath);
			Assert.Equal("Alice/alice.pth", array[0].Id);
			Assert.Equal("Bob voice/bob.pth", array[1].Id);
			Assert.EndsWith("escape.index", array[1].IndexPath);
			Assert.Equal("", array[2].IndexPath);
			Assert.False(File.Exists(Path.Combine(text, "Bob voice", "run_me.py")));
			Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(text)!, "escape.index")));
			Assert.Equal(3, RvcVoices.Scan(text).Count);
		}
		finally
		{
			Directory.Delete(text, recursive: true);
		}
	}

	[Fact]
	public void SettingsKeepOnlyRealHashes()
	{
		string text = new string('a', 64);
		AssistantSettings assistantSettings = new AssistantSettings
		{
			RvcUnsafe = text.ToUpperInvariant() + ";nope;" + text + "; " + new string('b', 64),
			RvcPitch = 40,
			RvcDevice = "tpu",
			RvcVoice = " a/b.pth "
		}.Normalized();
		Assert.Equal(text + ";" + new string('b', 64), assistantSettings.RvcUnsafe);
		Assert.Equal(12, assistantSettings.RvcPitch);
		Assert.Equal("auto", assistantSettings.RvcDevice);
		Assert.Equal("a/b.pth", assistantSettings.RvcVoice);
		Assert.Equal("", AssistantSettings.Default.RvcVoice);
	}

	[Fact]
	public void ApplioIsFoundWithItsPython()
	{
		string text = TempDir();
		try
		{
			string text2 = Path.Combine(text, "Applio");
			Directory.CreateDirectory(Path.Combine(text2, "rvc", "infer"));
			Assert.Null(RvcVoices.FindApplio(""));
			Assert.Null(RvcVoices.FindApplio(text2));
			File.WriteAllText(Path.Combine(text2, "rvc", "infer", "infer.py"), "");
			Assert.Null(RvcVoices.FindApplio(text2));
			Directory.CreateDirectory(Path.Combine(text, "venv", "Scripts"));
			File.WriteAllText(Path.Combine(text, "venv", "Scripts", "python.exe"), "");
			(string Folder, string Python)? tuple = RvcVoices.FindApplio(text2);
			Assert.NotNull(tuple);
			Assert.Equal(Path.Combine(text, "venv", "Scripts", "python.exe"), tuple.Value.Python);
		}
		finally
		{
			Directory.Delete(text, recursive: true);
		}
	}

	[Fact]
	public void HelperLoadsSafelyByDefault()
	{
		Assert.Contains("weights_only=True", RvcHelper.Script);
		Assert.Contains("sha256(path) == approved", RvcHelper.Script);
		Assert.Contains("sys.stdout = sys.stderr", RvcHelper.Script);
		Assert.Contains("file=_proto", RvcHelper.Script);
		VoiceClip clip = new VoiceClip(new float[3] { 0f, 0.5f, -1f }, 16000);
		VoiceClip voiceClip = VoiceClip.FromWav(clip.ToWav());
		Assert.Equal(16000, voiceClip.SampleRate);
		Assert.Equal(3, voiceClip.Samples.Length);
		Assert.InRange(voiceClip.Samples[1], 0.49f, 0.51f);
	}

	/// <summary>
	/// The real thing, in the user's Applio: <c>MOKU_RVC_TEST_DIR</c> holds a model built from Applio's pretrained
	/// base generator (no community model) and one re-saved with a non-tensor object so the safe load refuses it.
	/// </summary>
	[Fact]
	public void ConvertsThroughApplio()
	{
		string? dir = Environment.GetEnvironmentVariable("MOKU_RVC_TEST_DIR");
		string? applio = RvcVoices.SuggestApplio();
		if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir) || applio == null)
		{
			return;
		}
		RvcModel model = RvcVoices.Scan(dir).First(m => m.Name == "base48k");
		RvcModel model2 = RvcVoices.Scan(dir).First(m => m.Name == "unsafe");
		VoiceOption voice = VoiceCatalog.Resolve("supertonic", "M1", "ru");
		Assert.True(VoiceStore.IsReady(voice));
		VoiceClip clip;
		using (SherpaVoice sherpaVoice = new SherpaVoice())
		{
			clip = sherpaVoice.Synthesize("Привет, я Моку. Поставлю фокус на двадцать пять минут.", voice, new SpeakOptions(100, 100, "ru", "", "", ""), CancellationToken.None);
		}
		foreach (string item in new[] { "auto", "cpu" })
		{
			AssistantSettings settings = new AssistantSettings { RvcDevice = item, RvcApplio = applio }.Normalized();
			RvcCheck rvcCheck = RvcHelper.Shared.Check(model, settings, CancellationToken.None);
			Assert.True(rvcCheck.Safe && rvcCheck.Usable, rvcCheck.Detail);
			Assert.False(RvcHelper.Shared.Check(model2, settings, CancellationToken.None).Safe);
			Assert.Throws<InvalidOperationException>(() => RvcHelper.Shared.Convert(clip, model2, settings, CancellationToken.None));
			for (int i = 0; i < ((item == "cpu") ? 1 : 3); i++)
			{
				Stopwatch stopwatch = Stopwatch.StartNew();
				VoiceClip clip2 = RvcHelper.Shared.Convert(clip, model, settings, CancellationToken.None);
				string text = AssistantEffectsTests.Transcribe(clip2);
				_out.WriteLine($"{RvcHelper.Shared.Device} #{i + 1}: {clip.Seconds:0.0} s → {stopwatch.ElapsedMilliseconds} ms, heard \"{text}\"");
				Assert.Contains("фокус", text);
			}
			AssistantSettings settings2 = settings with { RvcUnsafe = RvcVoices.Sha256(model2.PthPath) };
			Assert.True(RvcHelper.Shared.Convert(clip, model2, settings2, CancellationToken.None).Seconds > 1.0);
			RvcHelper.Shared.Stop();
		}
	}
}
