using System;
using System.Linq;
using Moku.Services.Assistant;
using Xunit;

namespace Moku.Tests;

public class AssistantTalkAndVoiceTests
{
	private static readonly DateTimeOffset Noon = new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.FromHours(3));

	private static AssistantIntent P(string text)
	{
		return IntentParser.Parse(text, "ru", Noon);
	}

	[Theory]
	[InlineData("чуть тише", IntentKind.VolumeDown, 5)]
	[InlineData("немного потише", IntentKind.VolumeDown, 5)]
	[InlineData("сделай чуть погромче", IntentKind.VolumeUp, 5)]
	[InlineData("намного громче", IntentKind.VolumeUp, 25)]
	[InlineData("гораздо тише", IntentKind.VolumeDown, 25)]
	[InlineData("ещё громче", IntentKind.VolumeUp, null)]
	[InlineData("слишком громко", IntentKind.VolumeDown, null)]
	[InlineData("ничего не слышно", IntentKind.VolumeUp, null)]
	[InlineData("музыку погромче", IntentKind.VolumeUp, null)]
	[InlineData("приглуши звук", IntentKind.VolumeDown, null)]
	[InlineData("чуть ярче", IntentKind.BrightnessUp, 5)]
	[InlineData("слишком ярко", IntentKind.BrightnessDown, null)]
	[InlineData("немного темнее", IntentKind.BrightnessDown, 5)]
	public void ShadesOfLouderAndBrighter(string text, IntentKind kind, int? step)
	{
		AssistantIntent intent = P(text);
		Assert.Equal(kind, intent.Kind);
		Assert.Equal(step, intent.Number);
	}

	[Theory]
	[InlineData("убавь громкость до двадцати", IntentKind.VolumeSet, 20)]
	[InlineData("громкость до тридцати процентов", IntentKind.VolumeSet, 30)]
	[InlineData("потише до десяти", IntentKind.VolumeSet, 10)]
	[InlineData("громкость наполовину", IntentKind.VolumeSet, 50)]
	[InlineData("громкость на минимум", IntentKind.VolumeSet, 5)]
	[InlineData("громкость восемьдесят пять", IntentKind.VolumeSet, 85)]
	[InlineData("яркость до семидесяти", IntentKind.BrightnessSet, 70)]
	[InlineData("яркость наполовину", IntentKind.BrightnessSet, 50)]
	public void ToAValue(string text, IntentKind kind, int value)
	{
		AssistantIntent intent = P(text);
		Assert.Equal(kind, intent.Kind);
		Assert.Equal(value, intent.Number);
	}

	[Theory]
	[InlineData("сколько осталось", IntentKind.TimerStatus)]
	[InlineData("сколько ещё осталось до перерыва", IntentKind.TimerStatus)]
	[InlineData("засеки десять минут", IntentKind.FocusStart)]
	[InlineData("продолжи таймер", IntentKind.TimerPause)]
	[InlineData("заблокируй компьютер", IntentKind.Lock)]
	[InlineData("выключи экран", IntentKind.ScreenOff)]
	[InlineData("погаси монитор", IntentKind.ScreenOff)]
	[InlineData("повтори", IntentKind.Repeat)]
	[InlineData("что ты сказал", IntentKind.Repeat)]
	[InlineData("как на улице", IntentKind.Weather)]
	[InlineData("открой загрузки", IntentKind.OpenApp)]
	public void MoreCommands(string text, IntentKind kind)
	{
		Assert.Equal(kind, P(text).Kind);
	}

	[Theory]
	[InlineData("привет", "greet")]
	[InlineData("добрый вечер", "greet")]
	[InlineData("ты кто", "who")]
	[InlineData("как тебя зовут", "who")]
	[InlineData("как дела", "howareyou")]
	[InlineData("спасибо", "thanks")]
	[InlineData("пока", "bye")]
	[InlineData("что ты умеешь", "help")]
	[InlineData("какие есть команды", "help")]
	[InlineData("расскажи анекдот", "joke")]
	[InlineData("как сделать тише", "howto:volume")]
	[InlineData("как поставить таймер", "howto:timer")]
	[InlineData("как подключить нейросеть", "howto:ai")]
	[InlineData("как поменять голос", "howto:voice")]
	[InlineData("как тебя выключить", "howto:off")]
	[InlineData("как сделать скриншот", "howto:screenshot")]
	public void SmallTalkTopics(string text, string topic)
	{
		AssistantIntent intent = P(text);
		Assert.Equal(IntentKind.Chat, intent.Kind);
		Assert.Equal(topic, intent.Text);
		Assert.False(string.IsNullOrWhiteSpace(SmallTalk.Answer(topic, russian: true, DateTime.Now)));
	}

	[Fact]
	public void HelpAndHowToStayLocal()
	{
		Assert.True(SmallTalk.AlwaysLocal("help"));
		Assert.True(SmallTalk.AlwaysLocal("howto:timer"));
		Assert.False(SmallTalk.AlwaysLocal("greet"));
		Assert.StartsWith("Доброе утро", SmallTalk.Answer("greet", russian: true, new DateTime(2026, 11, 22, 8, 0, 0)));
	}

	[Fact]
	public void CompoundPhrasesSplitIntoCommands()
	{
		AssistantIntent intent = P("сделай потише и поставь фокус на час");
		Assert.Equal(IntentKind.Multi, intent.Kind);
		Assert.Equal(new[] { IntentKind.VolumeDown, IntentKind.FocusStart }, intent.Parts.Select(p => p.Kind));
		Assert.Equal(TimeSpan.FromHours(1), intent.Parts[1].Duration);
		AssistantIntent intent2 = P("громкость тридцать, а потом включи ночной свет");
		Assert.Equal(IntentKind.Multi, intent2.Kind);
		Assert.Equal(new[] { IntentKind.VolumeSet, IntentKind.NightLightOn }, intent2.Parts.Select(p => p.Kind));
		AssistantIntent intent3 = P("ярче и громче");
		Assert.Equal(new[] { IntentKind.BrightnessUp, IntentKind.VolumeUp }, intent3.Parts.Select(p => p.Kind));
	}

	[Fact]
	public void CompoundsNeedEveryPartToBeACommand()
	{
		Assert.Equal(IntentKind.None, P("сделай потише и расскажи про космос").Kind);
		AssistantIntent intent = P("напомни через час купить хлеб и молоко");
		Assert.Equal(IntentKind.Reminder, intent.Kind);
		Assert.Equal("Купить хлеб и молоко", intent.Text);
	}

	[Theory]
	[InlineData("Громкость 30%", "Громкость тридцать процентов")]
	[InlineData("Сейчас 05:14", "Сейчас пять часов четырнадцать минут")]
	[InlineData("Сейчас 21:00", "Сейчас двадцать один час")]
	[InlineData("На улице -3°", "На улице минус три градуса")]
	[InlineData("Доллар — 81,25 ₽", "Доллар — восемьдесят один рубль двадцать пять копеек")]
	[InlineData("Осталось 5 минут", "Осталось пять минут")]
	[InlineData("Это 2026", "Это две тысячи двадцать шесть")]
	public void NumbersAreSpelledForNeuralVoices(string text, string expected)
	{
		Assert.Equal(expected, TtsText.ForVoice(text, "ru"));
	}

	[Fact]
	public void SpelledNumbers()
	{
		Assert.Equal("двадцать один", TtsText.Number(21));
		Assert.Equal("одна тысяча сто", TtsText.Number(1100));
		Assert.Equal("две тысячи пять", TtsText.Number(2005));
		Assert.Equal("один миллион", TtsText.Number(1_000_000));
		Assert.Equal("одна", TtsText.Number(1, feminine: true));
		Assert.Equal("Hello 5", TtsText.ForVoice("Hello 5", "en"));
	}

	[Fact]
	public void SileroSsmlCarriesTheSpeed()
	{
		Assert.Equal("<speak>а &amp; б</speak>", TtsText.SileroSsml("а & б", 100));
		Assert.Contains("rate=\"fast\"", TtsText.SileroSsml("текст", 130));
		Assert.Contains("rate=\"x-slow\"", TtsText.SileroSsml("текст", 60));
	}

	[Fact]
	public void VoiceCatalogIsComplete()
	{
		Assert.Equal(4, VoiceCatalog.Local.Count(v => v.Engine == VoiceCatalog.Piper));
		Assert.Equal(10, VoiceCatalog.Local.Count(v => v.Engine == VoiceCatalog.Supertonic));
		Assert.Equal(new[] { "xenia", "kseniya", "baya", "aidar", "eugene" }, VoiceCatalog.Local.Where(v => v.Engine == VoiceCatalog.Silero && !v.Id.StartsWith("ru_")).Select(v => v.Id));
		Assert.Equal(29, VoiceCatalog.Local.Count(v => v.Engine == VoiceCatalog.Silero && v.Id.StartsWith("ru_")));
		Assert.All(VoiceCatalog.Local.Concat(VoiceCatalog.Cloud), v => Assert.False(string.IsNullOrWhiteSpace(v.LicenseRu)));
		Assert.Contains("CC BY-NC", VoiceCatalog.Local.First(v => v.Engine == VoiceCatalog.Silero).License);
		Assert.Contains("GPL", VoiceCatalog.Local.First(v => v.Engine == VoiceCatalog.Piper).License);
		Assert.Equal(Enumerable.Range(0, 10), VoiceCatalog.Local.Where(v => v.Engine == VoiceCatalog.Supertonic).Select(v => v.Sid));
		Assert.Equal(VoiceGroup.Local, VoiceCatalog.GroupOf("silero"));
		Assert.Equal(VoiceGroup.Cloud, VoiceCatalog.GroupOf("elevenlabs"));
		Assert.Equal(VoiceCatalog.OneCore, VoiceCatalog.Resolve("nope", "x", "ru").Engine);
		Assert.Equal("dmitri", VoiceCatalog.Resolve("piper", "dmitri", "ru").Id);
	}

	[Fact]
	public void VoiceSettingsNormalise()
	{
		AssistantSettings s = new AssistantSettings { VoiceEngine = "bogus", VoiceDefaultRule = AssistantSettings.VoiceRule }.Normalized();
		Assert.Equal("onecore", s.VoiceEngine);
		Assert.Equal("supertonic", new AssistantSettings { VoiceEngine = "supertonic", VoiceDefaultRule = AssistantSettings.VoiceRule }.Normalized().VoiceEngine);
		// Russian Moku moves to TeraTTS «Наташа» once; a voice picked after that stays.
		AssistantSettings old = new AssistantSettings { VoiceEngine = "silero", Voice = "baya" }.Normalized();
		Assert.Equal(("teratts", "natasha"), (old.VoiceEngine, old.Voice));
		Assert.Equal(("silero", "baya"), ((old with { VoiceEngine = "silero", Voice = "baya" }).Normalized().VoiceEngine, (old with { VoiceEngine = "silero", Voice = "baya" }).Normalized().Voice));
		Assert.Equal("onecore", new AssistantSettings { Language = "en" }.Normalized().VoiceEngine);
		Assert.Equal(("teratts", "natasha"), (AssistantSettings.For("ru").VoiceEngine, AssistantSettings.For("ru").Voice));
		Assert.Equal("onecore", AssistantSettings.For("en").VoiceEngine);
		Assert.Equal("k", new AssistantSettings().WithStoredKey("elevenlabs", "k").StoredKey("elevenlabs"));
	}
}
