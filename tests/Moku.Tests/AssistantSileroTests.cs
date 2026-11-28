using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moku.Services.Assistant;
using Xunit;
using Xunit.Abstractions;

namespace Moku.Tests;

public class AssistantSileroTests
{
	private readonly ITestOutputHelper _out;

	public AssistantSileroTests(ITestOutputHelper output)
	{
		_out = output;
	}

	/// <summary>The 29 "ru_" speakers v5_cis_base listed when it was opened on 22.11.2026 (bel_anatoliy and bel_larisa have no ru_ twin).</summary>
	private static readonly string[] CisSpeakers = new string[29]
	{
		"ru_aigul", "ru_albina", "ru_alexandr", "ru_alfia", "ru_alfia2", "ru_bogdan", "ru_dmitriy", "ru_ekaterina", "ru_vika", "ru_gamat",
		"ru_igor", "ru_karina", "ru_kejilgan", "ru_kermen", "ru_marat", "ru_miyau", "ru_nurgul", "ru_oksana", "ru_onaoy", "ru_ramilia",
		"ru_roman", "ru_safarhuja", "ru_saida", "ru_sibday", "ru_zara", "ru_zhadyra", "ru_zhazira", "ru_zinaida", "ru_eduard"
	};

	[Fact]
	public void CisVoicesMatchTheModel()
	{
		VoiceOption[] array = VoiceCatalog.Local.Where(v => v.Engine == VoiceCatalog.Silero && v.Id.StartsWith("ru_")).ToArray();
		Assert.Equal(CisSpeakers.OrderBy(s => s, StringComparer.Ordinal), array.Select(v => v.Id).OrderBy(s => s, StringComparer.Ordinal));
		Assert.All(array, v =>
		{
			Assert.Equal(VoiceCatalog.SileroCis, VoiceCatalog.SileroModelOf(v));
			Assert.True(VoiceCatalog.NeedsStress(v));
			Assert.Contains("MIT", v.License);
			Assert.Contains("silero-stress", v.LicenseRu);
			Assert.Contains("на слух не проверено", v.LicenseRu);
			Assert.Matches(@"^\p{IsCyrillic}[\p{IsCyrillic} 2]* \(Silero СНГ, \p{IsCyrillic}+ акцент\)$", v.NameRu);
		});
		Assert.Equal("Айгуль (Silero СНГ, башкирский акцент)", array.First(v => v.Id == "ru_aigul").NameRu);
		VoiceOption voiceOption = VoiceCatalog.Local.First(v => v.Id == "xenia");
		Assert.Equal(VoiceCatalog.SileroRu, VoiceCatalog.SileroModelOf(voiceOption));
		Assert.False(VoiceCatalog.NeedsStress(voiceOption));
		Assert.Contains("v5_ru, CC BY-NC", voiceOption.License);
	}

	[Fact]
	public void DiscoveredSpeakersShapeTheList()
	{
		Assert.Same(VoiceCatalog.Local, VoiceCatalog.MergeSilero(VoiceCatalog.Local, _ => null));
		IReadOnlyList<VoiceOption> readOnlyList = VoiceCatalog.MergeSilero(VoiceCatalog.Local, m => (m == VoiceCatalog.SileroCis) ? new[] { "bak_aigul", "ru_aigul", "ru_newcomer" } : new[] { "xenia", "baya", "random" });
		string[] source = readOnlyList.Where(v => v.Engine == VoiceCatalog.Silero).Select(v => v.Id).ToArray();
		Assert.Equal(new[] { "xenia", "baya", "ru_aigul", "random", "ru_newcomer" }, source);
		Assert.Equal("Случайный (Silero)", readOnlyList.First(v => v.Id == "random").NameRu);
		Assert.Equal(VoiceCatalog.SileroRu, VoiceCatalog.SileroModelOf(readOnlyList.First(v => v.Id == "random")));
		Assert.Equal("Newcomer (Silero СНГ)", readOnlyList.First(v => v.Id == "ru_newcomer").NameRu);
		Assert.Equal(14, readOnlyList.Count(v => v.Engine != VoiceCatalog.Silero && v.Engine != VoiceCatalog.Tera && v.Engine != VoiceCatalog.Tera2));
		Assert.Equal(4, readOnlyList.Count(v => v.Engine == VoiceCatalog.Tera));
		Assert.Equal(new[] { "ru_aigul", "ru_alfia" }, VoiceStore.ParseSpeakers("{\"ok\": true, \"speakers\": [\"ru_aigul\", \"ru_alfia\"]}"));
		Assert.Null(VoiceStore.ParseSpeakers("{\"ok\": false, \"error\": \"x\"}"));
		Assert.Null(VoiceStore.ParseSpeakers("READY"));
	}

	[Fact]
	public void HelperScriptIsTheTestedOne()
	{
		Assert.Contains("def speakers(models_dir, name):", SileroHelper.Script);
		Assert.Contains("\"v5_cis_base\"", SileroHelper.Script);
		Assert.Contains("from silero_stress import load_accentor", SileroHelper.Script);
		Assert.StartsWith("import gc, json", SileroHelper.Script);
	}

	/// <summary>Prints what GigaAM hears in every WAV of <c>MOKU_TRANSCRIBE_DIR</c> (a listening aid for voices we cannot hear).</summary>
	[Fact]
	public void TranscribeFolder()
	{
		string? dir = Environment.GetEnvironmentVariable("MOKU_TRANSCRIBE_DIR");
		if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir) || !ModelStore.IsReady(ModelStore.GigaAmV2))
		{
			return;
		}
		foreach (string item in Directory.GetFiles(dir, "*.wav").OrderBy(f => f, StringComparer.Ordinal))
		{
			VoiceClip clip = VoiceClip.FromWav(File.ReadAllBytes(item));
			_out.WriteLine($"{Path.GetFileName(item)} ({clip.Seconds:0.0} s): \"{AssistantEffectsTests.Transcribe(clip)}\"");
		}
	}
}
