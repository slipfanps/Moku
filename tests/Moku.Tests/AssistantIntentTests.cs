using System;
using System.Linq;
using System.Text.Json.Nodes;
using Moku.Services.Assistant;
using Xunit;

namespace Moku.Tests;

public class AssistantIntentTests
{
	private static readonly DateTimeOffset Noon = new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.FromHours(3));

	private static AssistantIntent P(string text, string language = "ru")
	{
		return IntentParser.Parse(text, language, Noon);
	}

	[Theory]
	[InlineData("двадцать пять", 25)]
	[InlineData("сто", 100)]
	[InlineData("сорок процентов", 40)]
	[InlineData("тридцати", 30)]
	[InlineData("девяносто девять", 99)]
	[InlineData("пятнадцать", 15)]
	[InlineData("ноль", 0)]
	[InlineData("75", 75)]
	[InlineData("twenty five", 25)]
	[InlineData("сто двадцать пять", 125)]
	public void SpokenNumbersParse(string text, int expected)
	{
		Assert.Equal(expected, SpokenNumbers.Parse(text));
	}

	[Theory]
	[InlineData("громко")]
	[InlineData("")]
	[InlineData("двадцать громко")]
	public void NonNumbersAreRejected(string text)
	{
		Assert.Null(SpokenNumbers.Parse(text));
	}

	[Fact]
	public void SequenceSplitsClockTimes()
	{
		Assert.Equal(new[] { 18, 30 }, SpokenNumbers.Sequence("восемнадцать тридцать".Split(' ')));
		Assert.Equal(new[] { 21, 30 }, SpokenNumbers.Sequence("двадцать один тридцать".Split(' ')));
		Assert.Equal(new[] { 18, 0, 0 }, SpokenNumbers.Sequence("восемнадцать ноль ноль".Split(' ')));
	}

	[Theory]
	[InlineData("двадцать пять минут", 25 * 60)]
	[InlineData("полчаса", 30 * 60)]
	[InlineData("полтора часа", 90 * 60)]
	[InlineData("час", 60 * 60)]
	[InlineData("час двадцать", 80 * 60)]
	[InlineData("два часа", 120 * 60)]
	[InlineData("одну минуту", 60)]
	[InlineData("минуту", 60)]
	[InlineData("пару минут", 120)]
	[InlineData("десять секунд", 10)]
	[InlineData("1 час 15 минут", 75 * 60)]
	[InlineData("час и десять минут", 70 * 60)]
	[InlineData("четверть часа", 15 * 60)]
	[InlineData("half an hour", 30 * 60)]
	[InlineData("five minutes", 5 * 60)]
	public void Durations(string text, int seconds)
	{
		Assert.Equal(TimeSpan.FromSeconds(seconds), SpokenNumbers.ParseDuration(text));
	}

	[Theory]
	[InlineData("восемнадцать ноль ноль", 18, 0)]
	[InlineData("шесть тридцать вечера", 18, 30)]
	[InlineData("семь утра", 7, 0)]
	[InlineData("18:45", 18, 45)]
	[InlineData("девять часов пятнадцать минут", 9, 15)]
	[InlineData("полдень", 12, 0)]
	[InlineData("двенадцать ночи", 0, 0)]
	public void ClockTimes(string text, int hour, int minute)
	{
		string[] words = text.Split(' ');
		int used = SpokenNumbers.TakeClock(words, 0, out int h, out int m);
		Assert.Equal(words.Length, used);
		Assert.Equal(hour, h);
		Assert.Equal(minute, m);
	}

	[Theory]
	[InlineData("сделай громче", IntentKind.VolumeUp)]
	[InlineData("громче", IntentKind.VolumeUp)]
	[InlineData("Моку, потише пожалуйста", IntentKind.VolumeDown)]
	[InlineData("убавь звук", IntentKind.VolumeDown)]
	[InlineData("без звука", IntentKind.Mute)]
	[InlineData("выключи звук", IntentKind.Mute)]
	[InlineData("верни звук", IntentKind.Unmute)]
	[InlineData("ярче", IntentKind.BrightnessUp)]
	[InlineData("сделай экран потемнее", IntentKind.BrightnessDown)]
	[InlineData("поставь на паузу", IntentKind.Pause)]
	[InlineData("пауза", IntentKind.Pause)]
	[InlineData("останови музыку", IntentKind.Pause)]
	[InlineData("продолжи воспроизведение", IntentKind.Play)]
	[InlineData("включи музыку", IntentKind.Play)]
	[InlineData("дальше", IntentKind.Next)]
	[InlineData("следующий трек", IntentKind.Next)]
	[InlineData("переключи на следующую песню", IntentKind.Next)]
	[InlineData("предыдущая песня", IntentKind.Previous)]
	[InlineData("назад", IntentKind.Previous)]
	[InlineData("что сейчас играет", IntentKind.NowPlaying)]
	[InlineData("перерыв", IntentKind.BreakStart)]
	[InlineData("стоп таймер", IntentKind.TimerStop)]
	[InlineData("останови таймер", IntentKind.TimerStop)]
	[InlineData("стоп", IntentKind.Stop)]
	[InlineData("отмена", IntentKind.Cancel)]
	[InlineData("включи ночной свет", IntentKind.NightLightOn)]
	[InlineData("выключи ночной свет", IntentKind.NightLightOff)]
	[InlineData("не беспокоить", IntentKind.FocusAssistOn)]
	[InlineData("выключи режим не беспокоить", IntentKind.FocusAssistOff)]
	[InlineData("Wi-Fi выкл", IntentKind.WifiOff)]
	[InlineData("включи вай фай", IntentKind.WifiOn)]
	[InlineData("выключи блютус", IntentKind.BluetoothOff)]
	[InlineData("сделай скриншот", IntentKind.Screenshot)]
	[InlineData("сколько времени", IntentKind.Time)]
	[InlineData("который час", IntentKind.Time)]
	[InlineData("какое сегодня число", IntentKind.Date)]
	[InlineData("какая погода", IntentKind.Weather)]
	[InlineData("погода", IntentKind.Weather)]
	[InlineData("сколько градусов на улице", IntentKind.Weather)]
	[InlineData("pause the music", IntentKind.Pause)]
	[InlineData("what time is it", IntentKind.Time)]
	public void Commands(string text, IntentKind kind)
	{
		Assert.Equal(kind, P(text).Kind);
	}

	[Theory]
	[InlineData("почему небо голубое")]
	[InlineData("расскажи про чёрные дыры")]
	[InlineData("кто написал войну и мир")]
	[InlineData("сколько стоит айфон")]
	public void QuestionsAreNotCommands(string text)
	{
		Assert.Equal(IntentKind.None, P(text).Kind);
	}

	[Theory]
	[InlineData("громкость тридцать", 30)]
	[InlineData("сделай громкость тридцать процентов", 30)]
	[InlineData("поставь звук на пятьдесят", 50)]
	[InlineData("громкость 70", 70)]
	[InlineData("максимальная громкость", 100)]
	public void VolumeToPercent(string text, int percent)
	{
		AssistantIntent intent = P(text);
		Assert.Equal(IntentKind.VolumeSet, intent.Kind);
		Assert.Equal(percent, intent.Number);
	}

	[Fact]
	public void BrightnessToPercent()
	{
		AssistantIntent intent = P("яркость сорок");
		Assert.Equal(IntentKind.BrightnessSet, intent.Kind);
		Assert.Equal(40, intent.Number);
		Assert.Equal(20, P("сделай громче на двадцать").Number);
		Assert.Equal(IntentKind.VolumeUp, P("сделай громче на двадцать").Kind);
	}

	[Fact]
	public void OutOfRangePercentFallsThrough()
	{
		Assert.NotEqual(IntentKind.VolumeSet, P("громкость двести").Kind);
	}

	[Theory]
	[InlineData("фокус на двадцать пять минут", 25)]
	[InlineData("поставь фокус на час", 60)]
	[InlineData("запусти таймер на полчаса", 30)]
	[InlineData("таймер на 45 минут", 45)]
	[InlineData("focus for twenty minutes", 20)]
	public void FocusTimer(string text, int minutes)
	{
		AssistantIntent intent = P(text);
		Assert.Equal(IntentKind.FocusStart, intent.Kind);
		Assert.Equal(TimeSpan.FromMinutes(minutes), intent.Duration);
	}

	[Fact]
	public void PlainFocusUsesTheSettingsLength()
	{
		AssistantIntent intent = P("помодоро");
		Assert.Equal(IntentKind.FocusStart, intent.Kind);
		Assert.Null(intent.Duration);
		Assert.Equal(TimeSpan.FromMinutes(10), P("перерыв на десять минут").Duration);
	}

	[Fact]
	public void RelativeReminder()
	{
		AssistantIntent intent = P("напомни через двадцать минут позвонить маме");
		Assert.Equal(IntentKind.Reminder, intent.Kind);
		Assert.Equal(Noon.AddMinutes(20), intent.When);
		Assert.Equal("Позвонить маме", intent.Text);
	}

	[Fact]
	public void ReminderWithTimeAfterText()
	{
		AssistantIntent intent = P("напомни мне купить хлеб в шесть вечера");
		Assert.Equal(IntentKind.Reminder, intent.Kind);
		Assert.Equal(new DateTimeOffset(2026, 11, 22, 18, 0, 0, Noon.Offset), intent.When);
		Assert.Equal("Купить хлеб", intent.Text);
	}

	[Fact]
	public void ReminderTomorrowAndConnectors()
	{
		AssistantIntent intent = P("напомни завтра в девять о том что встреча с командой");
		Assert.Equal(new DateTimeOffset(2026, 11, 23, 9, 0, 0, Noon.Offset), intent.When);
		Assert.Equal("Встреча с командой", intent.Text);
		Assert.True(intent.Tomorrow);
	}

	[Fact]
	public void BareHourAfterNoonMeansEvening()
	{
		AssistantIntent intent = P("напомни в шесть проверить почту");
		Assert.Equal(new DateTimeOffset(2026, 11, 22, 18, 0, 0, Noon.Offset), intent.When);
	}

	[Fact]
	public void ReminderWithoutTimeIsNotAReminder()
	{
		Assert.NotEqual(IntentKind.Reminder, P("напомни купить молоко").Kind);
	}

	[Fact]
	public void Alarm()
	{
		AssistantIntent intent = P("поставь будильник на семь утра");
		Assert.Equal(IntentKind.Alarm, intent.Kind);
		Assert.Equal(new DateTimeOffset(2026, 11, 23, 7, 0, 0, Noon.Offset), intent.When);
	}

	[Theory]
	[InlineData("режим производительности", "performance")]
	[InlineData("включи режим энергосбережения", "efficiency")]
	[InlineData("сбалансированный режим", "balanced")]
	public void PowerModes(string text, string mode)
	{
		AssistantIntent intent = P(text);
		Assert.Equal(IntentKind.PowerMode, intent.Kind);
		Assert.Equal(mode, intent.Text);
	}

	[Theory]
	[InlineData("курс доллара", "USD")]
	[InlineData("какой курс евро", "EUR")]
	[InlineData("сколько стоит биткоин", "BTC")]
	[InlineData("почём юань", "CNY")]
	public void Rates(string text, string code)
	{
		AssistantIntent intent = P(text);
		Assert.Equal(IntentKind.Rates, intent.Kind);
		Assert.Equal(code, intent.Text);
	}

	[Fact]
	public void OpenAppAndSearchKeepTheirText()
	{
		AssistantIntent intent = P("открой телеграм");
		Assert.Equal(IntentKind.OpenApp, intent.Kind);
		Assert.Equal("телеграм", intent.Text);
		AssistantIntent intent2 = P("найди в интернете рецепт борща");
		Assert.Equal(IntentKind.Search, intent2.Kind);
		Assert.Equal("рецепт борща", intent2.Text);
	}

	[Fact]
	public void WakeWordAndPolitenessAreStripped()
	{
		Assert.Equal("сделай громче", IntentParser.StripFillers(IntentParser.Normalize("Моку, сделай громче, пожалуйста!")));
		Assert.Equal(IntentKind.Time, P("ну моку скажи сколько времени").Kind);
	}

	[Theory]
	[InlineData("моку", true)]
	[InlineData("маку", true)]
	[InlineData("мокко сделай", true)]
	[InlineData("молоко", false)]
	[InlineData("сделай громче", false)]
	[InlineData("мука", false)]
	public void WakeWordSpotting(string text, bool wake)
	{
		Assert.Equal(wake, SpeechEngine.HasWake(text));
	}

	[Fact]
	public void TemplatesExpandToEveryForm()
	{
		var sentences = IntentParser.Expand("постав(ить|ь) [музыку|песню] на паузу");
		Assert.Contains("поставь на паузу", sentences.Select(s => System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim()));
		Assert.Contains("поставить песню на паузу", sentences.Select(s => System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim()));
		Assert.Equal(6, sentences.Count);
	}

	[Fact]
	public void VocabularyCoversTheCommands()
	{
		var words = IntentParser.Vocabulary();
		Assert.Contains("громкость", words);
		Assert.Contains("поставь", words);
		Assert.Contains("приостанови", words);
		Assert.Contains("останови", words);
		Assert.Contains("следующую", words);
		Assert.True(words.Count > 150, $"only {words.Count} words");
		Assert.Contains("тридцать", SpokenNumbers.GrammarWords);
	}

	[Fact]
	public void ToolCallsBecomeTheSameIntents()
	{
		AssistantIntent? intent = AssistantTools.ToIntent("set_volume", new JsonObject { ["percent"] = 35 }, Noon);
		Assert.Equal(IntentKind.VolumeSet, intent!.Kind);
		Assert.Equal(35, intent.Number);
		AssistantIntent? intent2 = AssistantTools.ToIntent("add_reminder", new JsonObject { ["text"] = "чай", ["at"] = "09:30", ["tomorrow"] = true }, Noon);
		Assert.Equal(new DateTimeOffset(2026, 11, 23, 9, 30, 0, Noon.Offset), intent2!.When);
		AssistantIntent? intent3 = AssistantTools.ToIntent("start_focus_timer", new JsonObject { ["minutes"] = "50" }, Noon);
		Assert.Equal(TimeSpan.FromMinutes(50), intent3!.Duration);
		Assert.Null(AssistantTools.ToIntent("format_disk", new JsonObject(), Noon));
		Assert.True(AssistantTools.Functions(withSearch: false).Count >= 20);
	}

	[Fact]
	public void SpeakerSplitsStreamedSentences()
	{
		var list = new System.Collections.Generic.List<string>();
		string rest = Speaker.TakeSentences("Небо голубое из-за рассеяния. Короткие волны рассеиваются сильнее. И ещё", list);
		Assert.Equal(2, list.Count);
		Assert.Equal(" И ещё", rest);
	}

	[Fact]
	public void PersonaPromptsKeepTheHouseRules()
	{
		string prompt = Personas.SystemPrompt(new AssistantSettings { Persona = "custom", PersonaPrompt = "Ты пират." });
		Assert.StartsWith("Ты пират.", prompt);
		Assert.Contains("вызывай инструменты", prompt);
		Assert.Contains("Моку", Personas.SystemPrompt(new AssistantSettings()));
	}

	[Fact]
	public void SettingsNormalise()
	{
		AssistantSettings s = new AssistantSettings { Activation = "bogus", Look = "fire", Provider = "nope", VoiceRate = 999 }.Normalized();
		Assert.Equal("hotkey", s.Activation);
		Assert.Equal("satellite", s.Look);
		Assert.Equal("none", s.Provider);
		Assert.Equal(200, s.VoiceRate);
		Assert.False(new AssistantSettings().Enabled);
	}

	[Fact]
	public void PartialSettingsKeepTheirDefaults()
	{
		// A settings file that names only some assistant fields must not zero the rest
		// (init-only properties did: speech rate 0 → 50 %, follow-up and speaking off).
		Settings? s = System.Text.Json.JsonSerializer.Deserialize("{\"Assistant\":{\"Enabled\":true,\"Look\":\"edge\"}}", SettingsJsonContext.Default.Settings);
		AssistantSettings a = s!.Assistant!;
		Assert.True(a.Enabled);
		Assert.Equal("edge", a.Look);
		Assert.True(a.FollowUp);
		Assert.True(a.SpeakAnswers);
		Assert.Equal(100, a.VoiceRate);
		Assert.Equal("hotkey", a.Activation);
		Assert.Equal("ru", a.Language);
		Settings? old = System.Text.Json.JsonSerializer.Deserialize("{}", SettingsJsonContext.Default.Settings);
		Assert.False(old!.Assistant!.Enabled);
	}

	[Fact]
	public void AppNamesTransliterate()
	{
		Assert.Equal("telegram", AppFinder.Translit("телеграм"));
		var found = AppFinder.Find("телеграм", new[] { ("C:\\apps\\Telegram.lnk", "Telegram") });
		Assert.NotNull(found);
		Assert.Equal("C:\\apps\\Telegram.lnk", found!.Value.Target);
		Assert.Equal("https://www.youtube.com", AppFinder.Find("ютуб", Array.Empty<(string, string)>())!.Value.Target);
	}
}
