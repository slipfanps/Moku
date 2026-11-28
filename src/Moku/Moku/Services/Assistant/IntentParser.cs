using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Moku.Services.Assistant;

public enum IntentKind
{
	None,
	Cancel,
	BrightnessUp,
	BrightnessDown,
	BrightnessSet,
	VolumeUp,
	VolumeDown,
	VolumeSet,
	Mute,
	Unmute,
	Pause,
	Play,
	Next,
	Previous,
	NowPlaying,
	FocusStart,
	BreakStart,
	TimerStop,
	TimerPause,
	Reminder,
	Alarm,
	NightLightOn,
	NightLightOff,
	FocusAssistOn,
	FocusAssistOff,
	WifiOn,
	WifiOff,
	BluetoothOn,
	BluetoothOff,
	PowerMode,
	Screenshot,
	OpenApp,
	Time,
	Date,
	Weather,
	Rates,
	Search,
	TimerStatus,
	Lock,
	ScreenOff,
	Repeat,
	Chat,
	Multi,
	/// <summary>«стоп»: pauses everything that plays. <see cref="AssistantIntent.Number"/> −1 (a tool or a chain) never closes Moku.</summary>
	Stop,
	/// <summary>Text: the app; Number 1 = forced («убей», «принудительно»).</summary>
	CloseApp,
	/// <summary>Text: the app to bring to the front (started when it isn't running).</summary>
	FocusApp,
	/// <summary>Text: the player or site; Query: a track or search to find there.</summary>
	PlayInApp,
	/// <summary>Text: one combination from <see cref="DesktopControl.KeyNames"/> («ctrl+c»).</summary>
	Hotkey,
	/// <summary>Text: minimize, maximize, restore or close; Query: an app (else the window in front).</summary>
	Window,
	/// <summary>Number: milliseconds, inside a chain («открой телегу, подожди и вставь»).</summary>
	Wait,
	ListApps,
	/// <summary>Only on an explicit «перезапусти проводник».</summary>
	RestartShell,
	/// <summary>«выключай шарманку»: asks every user app to close (no killing).</summary>
	CloseAll,
	/// <summary>«закругляемся, спать пора»: asks «Выключаем компьютер?» (see <see cref="PendingConfirm"/>).</summary>
	WindDown,
	/// <summary>Shuts the PC down in 15 s. Never parsed from speech: only a confirmed <see cref="WindDown"/> runs it.</summary>
	Shutdown,
	/// <summary>«не выключай», «отмена выключения»: <c>shutdown /a</c>.</summary>
	ShutdownAbort,
	/// <summary>«хочу что-нибудь посмотреть»: asks «Открыть YouTube в Chrome?». Text: video or movie.</summary>
	WantWatch,
	/// <summary>«хочу музыку»: asks «Открою Яндекс Музыку?» naming the player found on this PC.</summary>
	WantMusic
}

/// <summary>
/// One parsed command. <see cref="Number"/> carries percentages (for relative changes, the step); <see cref="Duration"/>
/// timers; <see cref="When"/> reminders and alarms; <see cref="Text"/> reminder text, app name, currency, power mode
/// ("efficiency"/"balanced"/"performance"), a search query or, for <see cref="IntentKind.Chat"/>, the small-talk
/// topic. <see cref="Parts"/> holds the commands of a compound phrase («тише и фокус на час»); <see cref="Query"/>
/// a second text: the track for <see cref="IntentKind.PlayInApp"/>, the app a screenshot goes to.
/// </summary>
public sealed record AssistantIntent(IntentKind Kind, int? Number = null, TimeSpan? Duration = null, DateTimeOffset? When = null, string Text = "", bool Tomorrow = false)
{
	public static readonly AssistantIntent None = new AssistantIntent(IntentKind.None);

	public IReadOnlyList<AssistantIntent> Parts { get; init; } = Array.Empty<AssistantIntent>();

	public string Query { get; init; } = "";
}

/// <summary>
/// Offline command parsing for Russian (and a smaller English set). Sentence templates use the hassil
/// syntax of OHF-Voice/intents (<c>sentences/ru</c>, CC BY 4.0): <c>(а|б)</c> alternatives, <c>[а|б]</c>
/// optional parts and <c>{slot}</c> captures. The media, mute and volume templates are ported from there;
/// the rest follow the same style for the island's own features.
/// </summary>
public static class IntentParser
{
	private sealed record Template(IntentKind Kind, Regex Pattern, Func<Match, AssistantIntent?>? Build, string Source);

	private static readonly List<Template> Ru = new List<Template>();

	private static readonly List<Template> En = new List<Template>();

	private static readonly string[] Fillers = new string[]
	{
		"моку", "мока", "мокко", "мокку", "маку", "скажи", "пожалуйста", "пожалуй", "плиз", "будь добр", "будь добра", "слушай", "скажи мне", "ну", "а", "эй", "давай", "можешь", "можно", "мне", "please", "hey", "moku", "could you", "бро", "братан", "брат", "чел", "слышь", "короче", "блин", "бля", "блять", "блядь", "сука", "нахуй", "нахер", "ёпта", "епта", "плз", "пж", "пжлст", "го"
	};

	static IntentParser()
	{
		// Cancel (HassNevermind): Moku's own turn. A bare «стоп» is not here any more: it stops the music.
		R(IntentKind.Cancel, "(отмена|отмени|хватит|замолчи|забудь|ничего|не надо|неважно|молчать|помолчи|тихо стоп|проехали|отбой|забей)");
		// Stop: whatever plays (music, a video, a browser tab) goes on pause; with nothing playing Moku just closes.
		R(IntentKind.Stop, "(стоп|стой|стопэ|стопе|стопни|тормозни|остановись|останови|остановить|stop)", "стоп стоп [стоп]", "(стоп|останови|остановить|стопни|тормозни) (все|это|воспроизведение|плеер|проигрыватель|звук)", "(выключи|выруби|вырубай|отключи) (это|воспроизведение|плеер|проигрыватель)", "хватит (играть|музыки|музыку|орать|шуметь|петь)", "(останови|выключи|выруби|вырубай|стоп) (видео|видос|ролик|фильм|сериал|кино|ютуб)");
		// Media (HassMediaPause / Unpause / Next / Previous).
		R(IntentKind.Pause, "постав(ить|ь) [музыку|песню|трек|воспроизведение] на паузу", "[при]останов(ить|и) (музыку|песню|трек|воспроизведение)", "(пауза|паузу|на паузу)", "стоп (музыка|музыку|трек|песня|песню)", "выключи музыку", "(поставь|поставить) (видео|видос|ролик|фильм|ютуб|сериал) на паузу", "(выруби|вырубай|отключи|убери) (музыку|музон|музло|музычку|песню|трек)", "выключи (музон|музло|музычку|песню|трек)", "пауз(а|у) (музыка|музыку|видео)");
		R(IntentKind.Play, "возобнови [воспроизведение]", "продолж(и|ай) [воспроизведение|играть|музыку|видео|видос]", "(сними|снять) [музыку|песню|трек|видео|видос] с паузы", "(играй|играть|плей|воспроизведи|воспроизведение)", "(включи|вруби|поставь) музыку", "(врубай|вруби|включи|включай|поставь|запусти|давай) (музон|музло|музычку|музыку|песню|песенку|трек|плейлист)", "(врубай|включай) музыку");
		R(IntentKind.Next, "(включи|поставь) следующ(ий|ую|ее) [трек|песню|видео]", "переключи [на] [следующ(ий|ую)] (трек|песню)", "переключи на следующ(ий|ую)", "следующ(ий|ая|ее) (трек|песня|видео|ролик)", "(дальше|следующая|следующий|некст|скип|пропусти [трек|песню|это])", "(другой|другую) (трек|песню)", "(скипни|скипай|скипнуть|мотай дальше)");
		R(IntentKind.Previous, "(включи|верни) (прошл(ый|ую|ое)|предыдущ(ий|ую|ее)) [трек|песню|видео]", "переключи на (прошл(ый|ую)|предыдущ(ий|ую)) [трек|песню]", "(предыдущ(ий|ая|ее)|прошл(ый|ая|ое)) (трек|песня|видео|ролик)", "(назад|предыдущая|предыдущий|верни трек|верни песню)", "(трек|песню) назад");
		R(IntentKind.NowPlaying, "что [сейчас|это] (играет|звучит|за песня|за трек|за музыка)", "(какая|какой) [сейчас|это] (песня|трек) [играет]", "кто (поет|исполняет|это поет)");
		// Mute (HassMediaPlayerMute / Unmute).
		R(IntentKind.Mute, "(выключи|отключи|убери|заглуши) звук", "без звука", "(выключи|отключи) громкость", "мьют", "(выруби|вырубай) звук", "звук (выключи|выруби|на ноль)");
		R(IntentKind.Unmute, "(включи|верни) звук", "(включи|верни) громкость", "(вруби|врубай) звук", "звук (включи|верни|вруби)");
		// Volume (HassSetVolume / HassSetVolumeRelative).
		R(IntentKind.VolumeSet, (Match m) => Percent(IntentKind.VolumeSet, m), "[сделай|поставь|установи|выстави|громкость] (громкость|звук) [на] {n}", "громкость {n}", "(сделай|поставь) [на] {n} (процентов|процента|процент) [громкости|звука]");
		R(IntentKind.VolumeUp, (Match m) => Relative(IntentKind.VolumeUp, m), "(сделай|прибавь|увеличь|подними|добавь) (громкость|звук) [на {n}]", "(сделай|прибавь|добавь) [звук] (погромче|громче) [на {n}]", "(громче|погромче) [на {n}]", "(громкость|звук) (громче|выше|больше)", "прибавь [звук]");
		R(IntentKind.VolumeDown, (Match m) => Relative(IntentKind.VolumeDown, m), "(сделай|убавь|уменьши|понизь|снизь|убери) (громкость|звук) [на {n}]", "(сделай|убавь) [звук] (потише|тише) [на {n}]", "(тише|потише) [на {n}]", "(громкость|звук) (тише|ниже|меньше)", "убавь [звук]");
		R(IntentKind.VolumeSet, (Match _) => new AssistantIntent(IntentKind.VolumeSet, 100), "(максимальная|максимальную|полная|полную) громкость", "громкость на максимум", "на полную");
		// Brightness.
		R(IntentKind.BrightnessSet, (Match m) => Percent(IntentKind.BrightnessSet, m), "[сделай|поставь|установи|выстави] яркость [экрана] [на] {n}", "(сделай|поставь) [на] {n} (процентов|процента|процент) яркости");
		R(IntentKind.BrightnessSet, (Match _) => new AssistantIntent(IntentKind.BrightnessSet, 100), "(максимальная|максимальную|полная|полную) яркость", "яркость на максимум");
		R(IntentKind.BrightnessSet, (Match _) => new AssistantIntent(IntentKind.BrightnessSet, 0), "(минимальная|минимальную) яркость", "яркость на минимум");
		R(IntentKind.BrightnessUp, (Match m) => Relative(IntentKind.BrightnessUp, m), "(сделай|прибавь|увеличь|подними|добавь) яркость [экрана] [на {n}]", "(сделай|сделать) [экран] (поярче|ярче) [на {n}]", "(ярче|поярче) [на {n}]", "яркость (выше|больше)", "экран ярче");
		R(IntentKind.BrightnessDown, (Match m) => Relative(IntentKind.BrightnessDown, m), "(сделай|убавь|уменьши|понизь|снизь|убери) яркость [экрана] [на {n}]", "(сделай|сделать) [экран] (потемнее|темнее|потусклее) [на {n}]", "(темнее|потемнее) [на {n}]", "яркость (ниже|меньше)", "экран темнее");
		// Focus timer (HassStartTimer style).
		R(IntentKind.FocusStart, (Match m) => Timer(IntentKind.FocusStart, m), "[поставь|запусти|включи|начни|заведи|старт] [таймер] (фокус|фокуса|фокусировки|помодоро|работы|работу) на {d}", "[поставь|запусти|заведи|включи] таймер на {d}", "(фокус|сосредоточимся|поработаем) {d}", "(фокус|сосредоточимся|поработаем) на {d}");
		R(IntentKind.FocusStart, (Match _) => new AssistantIntent(IntentKind.FocusStart), "[поставь|запусти|включи|начни] (фокус|таймер фокуса|помодоро|таймер)", "(начнем работу|давай поработаем|время работать)");
		R(IntentKind.BreakStart, (Match m) => Timer(IntentKind.BreakStart, m), "[сделай|сделаем|начни|поставь|включи] перерыв на {d}", "(отдых|перерыв|передышка) {d}");
		R(IntentKind.BreakStart, (Match _) => new AssistantIntent(IntentKind.BreakStart), "(начни|поставь|включи|запусти) (перерыв|передышку|таймер перерыва|таймер отдыха)");
		// A rest («перерыв», «отдохнём», «кофе-брейк», «залипнем»): the break timer, a fun word and YouTube.
		R(IntentKind.BreakStart, (Match _) => new AssistantIntent(IntentKind.BreakStart, null, null, null, "watch"), "[сделай|сделаем|хочу|давай] (перерыв|передышку|перерывчик|отдых|паузу в работе)", "(перерыв|перерывчик|отдохнем|отдохнуть|передохнем|передохнуть|отдыхаем|отдыхать|отдохнем немного|чилл|чил|чиллим|почиллим|чилим|залипнем|позалипаем|кофе брейк|кофебрейк|кофе пауза|перекур|перекурим)", "пора (отдохнуть|отдыхать|передохнуть|сделать перерыв|на перерыв)", "(хочу|надо|нужно|можно) (отдохнуть|передохнуть|перерыв|отдых)", "(устал|устала|я устал|я устала) [давай] [отдохнем|перерыв]", "(сделаем|устроим) (паузу|перерыв|передышку)");
		R(IntentKind.TimerPause, "(постав(ь|ить)|поставь) таймер на паузу", "(пауза|приостанови) таймер[а]");
		R(IntentKind.TimerStop, "(стоп|останови|отмени|сбрось|выключи|убери|закончи|заверши) (таймер|фокус|помодоро|перерыв)", "таймер (стоп|выключи|отмени)", "хватит работать");
		// Reminders and alarms; the time and text are found by FromRest.
		R(IntentKind.Reminder, (Match m) => Reminder(m.Groups["rest"].Value), "напомни [мне|нам] {rest}", "(поставь|создай|сделай|добавь) напоминание {rest}", "напоминание {rest}");
		R(IntentKind.Alarm, (Match m) => Alarm(m.Groups["rest"].Value), "(поставь|заведи|установи|включи|поставить) будильник {rest}", "будильник {rest}", "разбуди [меня] {rest}");
		// Night light, do not disturb, radios.
		R(IntentKind.NightLightOn, "(включи|вруби|активируй) (ночной свет|ночной режим|ночник|теплый свет|режим ночного света)", "(ночной свет|ночной режим|ночник) (включи|вкл|включить|on)");
		R(IntentKind.NightLightOff, "(выключи|отключи|убери|деактивируй) (ночной свет|ночной режим|ночник|теплый свет)", "(ночной свет|ночной режим|ночник) (выключи|выкл|выключить|off)");
		R(IntentKind.NightLightOn, "(ночной свет|ночной режим|ночник)");
		R(IntentKind.FocusAssistOn, "(включи|вруби|активируй|поставь) [режим] (не беспокоить|фокусировку внимания|тихие часы|концентрацию)", "не беспокоить", "(не беспокой меня|не отвлекай меня)");
		R(IntentKind.FocusAssistOff, "(выключи|отключи|убери|сними) [режим] (не беспокоить|фокусировку внимания|тихие часы|концентрацию)", "(можно беспокоить|можешь беспокоить)");
		R(IntentKind.WifiOn, "(включи|вруби|подключи|активируй) вайфай", "вайфай (включи|вкл|on|включить)");
		R(IntentKind.WifiOff, "(выключи|отключи|отруби|деактивируй) вайфай", "вайфай (выключи|выкл|off|выключить)");
		R(IntentKind.BluetoothOn, "(включи|вруби|активируй) блютуз", "блютуз (включи|вкл|on|включить)");
		R(IntentKind.BluetoothOff, "(выключи|отключи|отруби|деактивируй) блютуз", "блютуз (выключи|выкл|off|выключить)");
		// Power mode.
		R(IntentKind.PowerMode, (Match _) => new AssistantIntent(IntentKind.PowerMode, null, null, null, "performance"), "[включи|поставь|сделай|переключи на] [режим] [максимальн(ой|ую|ая|ый)] (производительност(и|ь)|производительный [режим]|игровой режим|турбо [режим])", "режим (максимальной )?производительности");
		R(IntentKind.PowerMode, (Match _) => new AssistantIntent(IntentKind.PowerMode, null, null, null, "efficiency"), "[включи|поставь|сделай|переключи на] [режим] (энергосбережени(я|е)|экономи(и|ю) [энергии|батареи|заряда]|экономный [режим]|экономичный [режим]|экономии энергии)", "береги (батарею|заряд)");
		R(IntentKind.PowerMode, (Match _) => new AssistantIntent(IntentKind.PowerMode, null, null, null, "balanced"), "[включи|поставь|сделай|переключи на] (сбалансированный [режим]|режим баланса|баланс|обычный режим|сбалансированное питание)");
		// Screenshot.
		R(IntentKind.Screenshot, "[сделай|сними] (скриншот|скрин|снимок экрана|фото экрана)", "(заскринь|сфоткай экран|сфотографируй экран)", "(заскриншоть|скринь|скринни|скриншотни|принтскрин|принт скрин|print screen|скриншот экрана)", "[сделай|сними|запили|давай] (скриншотик|скринчик|скриншот экрана|снимок|скрин экрана)");
		R(IntentKind.Screenshot, Shot("copy"), "[сделай|сними|запили] " + Shots + " [и] (скопируй|копируй|скопировать) [его|в буфер [обмена]]", "(заскринь|заскриншоть|скринь|скринни) [экран] [и] (скопируй|копируй) [его|в буфер [обмена]]", "[сделай|сними] " + Shots + " в буфер [обмена]");
		R(IntentKind.Screenshot, Shot("copy-last"), "(скопируй|копируй|скопировать) [мне] [этот|последний|тот|новый] " + Shots);
		R(IntentKind.Screenshot, Shot("copy-it"), "(скопируй|копируй) (его|ее)");
		R(IntentKind.Screenshot, Shot("area"), "[сделай|сними] (скриншот|скрин|снимок) (области|части экрана|куска экрана|кусочка экрана|выделенной области|выделения)", "(вырежи|выдели|выделить) (кусок|часть|область) экрана");
		// The keyboard: a fixed list of combinations, never typed text.
		R(IntentKind.Hotkey, Key("ctrl+c"), "(скопируй|скопировать|копируй|копировать|копирни|копирнуть|скопирни) [это|текст|выделенное|выделение|все это|в буфер [обмена]]", "(контрол|контрл|ctrl) (с|си|c)");
		R(IntentKind.Hotkey, Key("ctrl+v"), "(вставь|вставить|вставляй|вставка) [это|сюда|туда|текст|скопированное|из буфера [обмена]|скрин|скриншот|картинку]", "(контрол|контрл|ctrl) (в|ви|v)");
		R(IntentKind.Hotkey, Key("ctrl+x"), "(вырежи|вырежь|вырезать|вырезай) [это|текст|выделенное]", "(контрол|контрл|ctrl) (икс|x)");
		R(IntentKind.Hotkey, Key("ctrl+a"), "(выдели|выделить|выделяй|выбери|выбрать) (все|весь текст|все это)");
		R(IntentKind.Hotkey, Key("ctrl+s"), "(сохрани|сохранить|сохраняй|сохранись) [это|файл|документ|изменения|все]");
		R(IntentKind.Hotkey, Key("ctrl+z"), "(отмени|отменить|откати|откатить|отменяй) (действие|последнее действие|последнее|изменение|изменения|последнее изменение|ввод)", "(верни|вернуть) как было", "(шаг|действие) назад", "(контрол|контрл|ctrl) (зет|z)");
		R(IntentKind.Hotkey, Key("ctrl+y"), "(повтори|верни|вернуть) (действие|отмененное|отмену|отмененное действие)", "шаг вперед", "(контрол|контрл|ctrl) (игрек|y)");
		R(IntentKind.Hotkey, Key("enter"), "(нажми|жми|тыкни|нажать) (энтер|ентер|интер|ввод|enter|клавишу ввод)", "(энтер|ентер|enter)");
		R(IntentKind.Hotkey, Key("esc"), "(нажми|жми|нажать) (эскейп|искейп|эскейл|escape|esc|эск)", "(эскейп|искейп|escape)");
		R(IntentKind.Hotkey, Key("tab"), "(нажми|жми) (таб|tab|табуляцию)");
		R(IntentKind.Hotkey, Key("space"), "(нажми|жми) (пробел|space|спейс)");
		R(IntentKind.Hotkey, Key("alt+tab"), "(переключи|смени|поменяй) окно", "(следующее|другое|предыдущее|прошлое) окно", "(альт|alt) (таб|tab)", "(переключись|перейди) (на|в) (другое|следующее|предыдущее|прошлое) окно");
		R(IntentKind.Hotkey, Key("win+d"), "(покажи|показать) рабочий стол", "на рабочий стол");
		R(IntentKind.Hotkey, Key("win+m"), "(сверни|свернуть|убери) все [окна]");
		R(IntentKind.Hotkey, Key("win+shift+m"), "(разверни|развернуть|верни|восстанови) все [окна] [обратно]");
		R(IntentKind.Hotkey, Key("win+tab"), "(покажи|показать) все окна", "представление задач");
		R(IntentKind.Hotkey, Key("win+v"), "(открой|покажи) (буфер обмена|историю буфера [обмена]|журнал буфера [обмена])", "буфер обмена");
		R(IntentKind.Hotkey, Key("win+space"), "(переключи|смени|поменяй) (язык|раскладку|язык ввода)", "(другая|другой) (раскладка|язык)");
		R(IntentKind.Hotkey, Key("ctrl+t"), "(открой|создай|сделай) новую вкладку", "(новая|новую) вкладк(а|у)");
		R(IntentKind.Hotkey, Key("ctrl+w"), "(закрой|закрыть|закрывай|убери) [эту|текущую] вкладку");
		R(IntentKind.Hotkey, Key("ctrl+shift+t"), "(верни|восстанови|открой) [обратно] (закрытую|последнюю|прошлую) вкладку", "верни вкладку");
		R(IntentKind.Hotkey, Key("ctrl+tab"), "(следующая|следующую) вкладк(а|у)", "переключи вкладку", "(вкладка|вкладку) (вперед|дальше)");
		R(IntentKind.Hotkey, Key("ctrl+shift+tab"), "(предыдущая|предыдущую|прошлая|прошлую) вкладк(а|у)", "(вкладка|вкладку) назад");
		R(IntentKind.Hotkey, Key("ctrl+n"), "(открой|создай) новое окно", "новое окно");
		R(IntentKind.Hotkey, Key("f5"), "(обнови|перезагрузи|обновить) [страницу|вкладку|сайт]");
		R(IntentKind.Hotkey, Key("alt+left"), "(вернись|вернуться|назад) на (предыдущую|прошлую) страницу", "страница назад", "предыдущая страница", "назад в браузере");
		R(IntentKind.Hotkey, Key("alt+right"), "страница вперед", "вперед в браузере");
		R(IntentKind.Hotkey, Key("ctrl+f"), "(найди|поиск|ищи|поищи) (на странице|по странице|в документе|в тексте)");
		R(IntentKind.Hotkey, Key("ctrl+plus"), "(увеличь|увеличить|приблизь|прибавь) (масштаб|страницу|текст|шрифт)", "(крупнее|покрупнее)");
		R(IntentKind.Hotkey, Key("ctrl+minus"), "(уменьши|уменьшить|отдали|убавь) (масштаб|страницу|текст|шрифт)", "(мельче|помельче)");
		R(IntentKind.Hotkey, Key("ctrl+0"), "(сбрось|верни|обычный|стандартный) масштаб", "масштаб (по умолчанию|сто процентов)");
		R(IntentKind.Hotkey, Key("pagedown"), "(пролистай|прокрути|листай|полистай|мотай|скролль|скрольни|промотай) [страницу] (вниз|ниже)", "(вниз|ниже) по странице");
		R(IntentKind.Hotkey, Key("pageup"), "(пролистай|прокрути|листай|полистай|мотай|скролль|скрольни|промотай) [страницу] (вверх|выше)", "(вверх|выше) по странице");
		R(IntentKind.Hotkey, Key("ctrl+home"), "(пролистай|прокрути|промотай|вернись) (в начало|наверх|в самый верх|к началу)");
		R(IntentKind.Hotkey, Key("ctrl+end"), "(пролистай|прокрути|промотай) (в конец|до конца|в самый низ|к концу)");
		R(IntentKind.Hotkey, Key("f11"), "(полноэкранный режим|полный экран|фулскрин|фуллскрин)", "(выйди из|выйти из) (полноэкранного режима|полного экрана)");
		// The window in front.
		R(IntentKind.Window, Window("minimize"), "(сверни|свернуть|сворачивай|скрой|спрячь|убери) [это|текущее|активное] окно", "(сверни|свернуть) [это|его]");
		R(IntentKind.Window, Window("maximize"), "(разверни|развернуть|разворачивай|растяни|увеличь) [это|текущее|активное] окно [на весь экран|во весь экран|на полный экран]", "(разверни|сделай) [это|его] (на весь экран|во весь экран|на полный экран)", "(разверни|развернуть) [это|его]");
		R(IntentKind.Window, Window("restore"), "(восстанови|верни) [это|текущее] окно", "(сделай|верни) окно (меньше|обычным|как было|обратно)");
		R(IntentKind.Window, Window("close"), "(закрой|закрыть|закрывай) [это|текущее|активное] окно", "(закрой|закрыть) (это|эту программу|это приложение|программу|приложение|текущую программу|текущее приложение|его)");
		R(IntentKind.ListApps, "(какие|что) (окна|программы|приложения) (открыты|запущены|открыто|работают)", "что (открыто|запущено)", "(список|покажи) (открытых|запущенных) (окон|программ|приложений)");
		R(IntentKind.RestartShell, "(перезапусти|перезагрузи|рестартни|перезапустить) (проводник|explorer|эксплорер|панель задач)");
		// «выключай шарманку»: every user app is asked to close (it may ask to save); nothing is killed.
		R(IntentKind.CloseAll, "(выключай|выключи|вырубай|выруби|закрывай|закрой|туши|гаси|глуши) шарманку", "(закрой|закрывай|закрыть|позакрывай) (все|всё) [программы|окна|приложения]", "(закрой|закрывай|позакрывай) все (программы|окна|приложения)");
		// «закругляемся, спать пора»: Moku asks «Выключаем компьютер?» first; «не выключай» stops a shutdown.
		R(IntentKind.WindDown, "[все|ну все|ладно|так] закругляемся [все] [спать пора|пора спать|спать|на сегодня|идем спать|пойдем спать]", "(пора|давай|будем) закругляться [спать пора|пора спать|спать|на сегодня]", "закругляемся [и] (спать|в кровать|баиньки)");
		R(IntentKind.ShutdownAbort, "(отмена|отмени|отменить|останови|стоп|отбой) (выключени(е|я)|выключение компьютера|выключения компьютера|шатдаун|шатдауна)", "не (выключай|выключайся|выключать) [компьютер|комп]", "не надо (выключать|выключаться) [компьютер|комп]");
		R(IntentKind.Wait, (Match _) => new AssistantIntent(IntentKind.Wait, 1500), "(подожди|подождите|погоди|обожди|жди) [секунду|секундочку|немного|чуть чуть|чуть|чуток]");
		R(IntentKind.Wait, (Match _) => new AssistantIntent(IntentKind.Wait, 3000), "(подожди|подождите|погоди|обожди|жди) (пару|две|три|несколько) (секунд|секунды)");
		// «хочу что-нибудь посмотреть» / «хочу музыку»: Moku names the app she would open and waits for a yes.
		R(IntentKind.WantWatch, (Match _) => Want(IntentKind.WantWatch, "movie"), "[хочу|давай|го|может] (посмотрим|посмотреть|глянем|глянуть|позырим|зырим|позалипаем) (фильм|фильмец|фильмы|киношку|кино|кинцо|кинчик|что нибудь из кино)", "(хочу|давай|включи|поставь|найди) (фильм|фильмец|киношку|кинцо|кинчик|кино)", "(киношку|кино|фильм|фильмец|кинцо) бы [посмотреть|глянуть]", "(какой|что за) фильм (посмотреть|глянуть)", "что (посмотреть|бы посмотреть|глянуть) из (фильмов|кино)", "(что|че|чо|чего) (посмотреть|бы посмотреть|глянуть) [вечером|сегодня]", "(киношку|кинцо|фильмец|киношка|фильмец бы)");
		R(IntentKind.WantWatch, (Match _) => Want(IntentKind.WantWatch, "video"), "[хочу|хотелось бы|давай|го] (что нибудь|чего нибудь|что то|чтото|че нибудь|чо нибудь|чонить|че нить|чо нить|что нить|чет|чего) (посмотреть|глянуть|позырить|позалипать)", "(хочу|давай|го) (посмотреть|глянуть|позырить|позалипать) [что нибудь|чего нибудь|что то|видео|видосы|видосики|ролики]", "(че|чо|чего) (позырить|позалипать)", "(включи|вруби|врубай|поставь|давай|запусти) (видос|видосик|видосы|видео|ролик|ролики|видосики|что нибудь посмотреть)", "(хочу|давай|го) (видосы|видосики|видео|ролики|ютубчик|ютуб)", "[мне] скучно (давай|включи|вруби|поставь) [что нибудь|чего нибудь|че нибудь|что то] [посмотреть|интересное]", "[мне] скучно (что нибудь|чего нибудь|че нибудь|что то) (посмотреть|включи|поставь)", "(видос|видосик|видео|видосы) бы [посмотреть|глянуть]", "(есть|найди|покажи) (что нибудь|чего нибудь) (посмотреть|интересное)", "(видосик|видосы|видосики)");
		R(IntentKind.WantMusic, (Match _) => Want(IntentKind.WantMusic, ""), "(хочу|хотелось бы|давай|го) (музыку|музыки|музон|музончик|музычку|музло|песни|песенки|послушать|что нибудь послушать|чего нибудь послушать)", "(музыку|музыки|музон|музычку|песню|песенку) бы [послушать]", "(включи|вруби|врубай|поставь|давай|запусти|найди) (что нибудь|чего нибудь|че нибудь|чо нибудь|чонить|че нить|чо нить|что нить|что то) (послушать|музыкальное|для настроения|из музыки|веселое|спокойное)", "(что нибудь|чего нибудь|че нибудь|чо нибудь|чонить|че нить|чо нить|что нить|чего нить|чет|что то) (послушать|для настроения|для фона|на фон)", "(что|че|чо|чего) (послушать|бы послушать)", "(скучно|мне скучно|грустно|мне грустно|тихо как то|слишком тихо) [давай|включи|вруби|поставь] (музыку|музыки|музон|музычку|песню|что нибудь послушать)", "(музыку|музон|музычку|музыка|музло)", "(хочу|давай) (под музыку|с музыкой|что нибудь под настроение|музыкальный фон)", "(музыку|музон) для настроения", "(включи|поставь|вруби) (фоновую музыку|музыку на фон|музыку для фона|что нибудь на фон)");
		// Clock, weather, money.
		R(IntentKind.Time, "(сколько|скажи) [сейчас] времени", "(который|какой) [сейчас] час", "(скажи|подскажи) [сколько] время", "время");
		R(IntentKind.Date, "(какое|какой) [сегодня|сейчас] (число|день|день недели|сегодня день)", "(какая|скажи) [сегодня] дата", "какое сегодня число");
		R(IntentKind.Weather, (Match m) => new AssistantIntent(IntentKind.Weather, null, null, null, "", m.Groups["t"].Success), "[какая|что с|что там с|скажи|расскажи] погод(а|ой|у) [на улице] [сегодня|сейчас]", "[какая|что с] погод(а|ой|у) [на] (?<t>завтра)", "(сколько|какая) (градусов|температура) [на улице|за окном] [сегодня|сейчас]", "(нужен ли|брать ли|взять ли) зонт[ик]", "(холодно|тепло|жарко) [ли] [на улице|сегодня]");
		R(IntentKind.Rates, CurrencyIntent, "[какой|скажи|подскажи] курс {c}", "(сколько стоит|почем|почём) {c}", "{c} (курс|почем|почём)");
		// Shades of louder/quieter («чуть тише», «намного громче»), "to N" («убавь до двадцати»), halves and minimums.
		const string I = "(?<i>чуть|чуть чуть|чуточку|немного|немножко|слегка|капельку|намного|гораздо|сильно|значительно|очень|еще|ещё)";
		R(IntentKind.VolumeSet, (Match m) => Percent(IntentKind.VolumeSet, m), "(убавь|прибавь|сделай|поставь|уменьши|увеличь|понизь|подними|выставь|установи|опусти) [громкость|звук|музыку] до {n} [процентов|процента|процент]", "(громкость|звук|музыку) до {n} [процентов|процента|процент]", "(тише|громче|потише|погромче) до {n} [процентов|процента|процент]");
		R(IntentKind.VolumeSet, (Match _) => new AssistantIntent(IntentKind.VolumeSet, 50), "[сделай|поставь] (громкость|звук) (на половину|наполовину|вполовину|на середину|посередине)", "(громкость|звук) на пятьдесят");
		R(IntentKind.VolumeSet, (Match _) => new AssistantIntent(IntentKind.VolumeSet, 5), "[сделай|поставь] (громкость|звук) на минимум", "(минимальная|минимальную|самая тихая|самую тихую) громкость", "(потише|тише) до минимума", "совсем тихо");
		R(IntentKind.VolumeUp, (Match m) => Relative(IntentKind.VolumeUp, m), "[сделай|сделать|сделайте] [звук|музыку|громкость] " + I + " (погромче|громче)", I + " (погромче|громче)", "(прибавь|добавь|подними|увеличь) " + I + " [громкость|звук]", "(звук|громкость|музыку) (погромче|повыше|побольше)", "(ничего|плохо|совсем) не слышно", "не слышно", "(сделай|сделать) (громче|погромче) (звук|музыку)");
		R(IntentKind.VolumeDown, (Match m) => Relative(IntentKind.VolumeDown, m), "[сделай|сделать|сделайте] [звук|музыку|громкость] " + I + " (потише|тише)", I + " (потише|тише)", "(убавь|уменьши|понизь|снизь|приглуши) " + I + " [громкость|звук]", "(звук|громкость|музыку) (потише|пониже|поменьше)", "(слишком|очень) громко", "громко", "приглуши [звук|музыку]", "(сделай|сделать) (тише|потише) (звук|музыку)");
		R(IntentKind.BrightnessSet, (Match m) => Percent(IntentKind.BrightnessSet, m), "(убавь|прибавь|сделай|поставь|уменьши|увеличь|понизь|подними|выставь|установи) яркость [экрана] до {n} [процентов|процента|процент]", "яркость [экрана] до {n} [процентов|процента|процент]", "(ярче|темнее|поярче|потемнее) до {n} [процентов|процента|процент]");
		R(IntentKind.BrightnessSet, (Match _) => new AssistantIntent(IntentKind.BrightnessSet, 50), "[сделай|поставь] яркость (на половину|наполовину|вполовину|на середину)");
		R(IntentKind.BrightnessUp, (Match m) => Relative(IntentKind.BrightnessUp, m), "[сделай|сделать] [экран|яркость] " + I + " (поярче|ярче|светлее|посветлее)", I + " (поярче|ярче|светлее|посветлее)", "(прибавь|добавь|подними|увеличь) " + I + " яркость", "(экран|яркость) (поярче|повыше|побольше|светлее)", "(слишком|очень) темно", "(темно|плохо видно|ничего не видно)", "(светлее|посветлее)");
		R(IntentKind.BrightnessDown, (Match m) => Relative(IntentKind.BrightnessDown, m), "[сделай|сделать] [экран|яркость] " + I + " (потемнее|темнее|потусклее)", I + " (потемнее|темнее|потусклее)", "(убавь|уменьши|понизь|снизь|приглуши) " + I + " яркость", "(экран|яркость) (потемнее|пониже|поменьше|темнее)", "(слишком|очень) ярко", "(ярко|глаза болят|режет глаза|слепит)");
		// Timer, lock, screen, repeat.
		R(IntentKind.FocusStart, (Match m) => Timer(IntentKind.FocusStart, m), "засеки {d}", "(поставь|заведи|включи) [мне] таймер {d}", "таймер {d}");
		R(IntentKind.FocusStart, (Match _) => new AssistantIntent(IntentKind.FocusStart), "засеки время", "(запусти|включи) отсчет");
		R(IntentKind.TimerStatus, "сколько [еще|ещё] осталось [времени|минут] [до конца|до перерыва] [фокуса|таймера|перерыва|работать|отдыхать]", "сколько (минут|времени) [еще|ещё] осталось", "(когда|скоро) (перерыв|конец таймера|закончится таймер|кончится фокус)", "(сколько|что) (на|по) таймер[у]", "что с таймером");
		R(IntentKind.TimerPause, "(продолжи|возобнови|запусти снова) таймер", "(сними|снять) таймер с паузы");
		R(IntentKind.Lock, "(заблокируй|блокируй|заблокировать) [мой] (компьютер|экран|пк|комп|ноутбук|ноут|систему|windows|винду)", "(заблокируй|блокировка)", "блокировка (экрана|компьютера)");
		R(IntentKind.ScreenOff, "(выключи|погаси|отключи|потуши) (экран|монитор|мониторы|дисплей)", "(экран|монитор) (выключи|погаси|выкл)");
		R(IntentKind.Repeat, "(повтори|повтори пожалуйста|повтори еще раз|повтори ещё раз)", "(что|как) ты сказал[а]", "(еще|ещё) раз", "не расслышал[а]", "(скажи|сказать) (еще|ещё) раз");
		R(IntentKind.Weather, (Match _) => new AssistantIntent(IntentKind.Weather), "(что|как) [там] на улице", "(что|как) (одеться|надеть) [сегодня]", "(дождь|снег) (будет|идет|идёт) [сегодня]");
		// Small talk and help, answered offline (see SmallTalk).
		R(IntentKind.Chat, (Match _) => Chat("greet"), "(привет|приветик|приветствую|здравствуй|здравствуйте|хай|хелло|салют|доброе утро|добрый день|добрый вечер|доброй ночи|здорово)");
		R(IntentKind.Chat, (Match _) => Chat("who"), "(кто ты|ты кто|как тебя зовут|как тебя называть|что ты такое|представься|расскажи о себе|кто ты такой|кто ты такая)");
		R(IntentKind.Chat, (Match _) => Chat("howareyou"), "(как дела|как ты|как поживаешь|как настроение|как жизнь|что нового|как ты там|как сама|как сам)");
		R(IntentKind.Chat, (Match _) => Chat("thanks"), "(спасибо|спасибочки|спс|благодарю|молодец|умница|умничка|класс|отлично|супер|круто|спасибо большое|большое спасибо)");
		R(IntentKind.Chat, (Match _) => Chat("bye"), "(пока|до свидания|до встречи|увидимся|спокойной ночи|всего доброго|пока пока)");
		R(IntentKind.Chat, (Match _) => Chat("here"), "(ты тут|ты здесь|ты меня слышишь|ты слышишь|алло|ау)");
		R(IntentKind.Chat, (Match _) => Chat("help"), "(что ты умеешь|что умеешь|что ты можешь|что можешь|помощь|помоги|справка|какие [есть] команды|список команд|что можно (сказать|спросить)|как тобой пользоваться|подскажи команды|что ты умеешь делать)");
		R(IntentKind.Chat, (Match _) => Chat("joke"), "(расскажи|скажи) (шутку|анекдот|что нибудь смешное)", "(пошути|рассмеши меня)");
		R(IntentKind.Chat, (Match _) => Chat("creator"), "кто тебя (создал|сделал|придумал|написал)", "откуда ты");
		R(IntentKind.Chat, (Match _) => Chat("howto:volume"), "как (сделать|изменить|поменять|убавить|прибавить|настроить) (громкость|звук)", "как сделать (тише|громче)");
		R(IntentKind.Chat, (Match _) => Chat("howto:brightness"), "как (сделать|изменить|поменять|настроить) яркость", "как сделать (ярче|темнее)");
		R(IntentKind.Chat, (Match _) => Chat("howto:timer"), "как (поставить|запустить|включить|завести) (таймер|фокус|помодоро|перерыв)");
		R(IntentKind.Chat, (Match _) => Chat("howto:reminder"), "как (поставить|создать|сделать|добавить) (напоминание|будильник)");
		R(IntentKind.Chat, (Match _) => Chat("howto:ai"), "как (подключить|добавить|включить|выбрать|настроить) (нейросеть|ии|искусственный интеллект|ollama|олламу|яндекс|гигачат|чатгпт|gpt)", "как (задать|спросить) вопрос");
		R(IntentKind.Chat, (Match _) => Chat("howto:voice"), "как (поменять|сменить|выбрать|изменить|настроить) голос");
		R(IntentKind.Chat, (Match _) => Chat("howto:off"), "как (тебя|ассистента|моку) (выключить|отключить|остановить)", "как тебя (выключить|отключить|остановить)");
		R(IntentKind.Chat, (Match _) => Chat("howto:app"), "как (открыть|запустить) (приложение|программу|сайт|папку)");
		R(IntentKind.Chat, (Match _) => Chat("howto:screenshot"), "как (сделать|снять) (скриншот|скрин|снимок экрана)");
		R(IntentKind.Chat, (Match _) => Chat("howto:music"), "как (включить|переключить|остановить|поставить на паузу) (музыку|трек|песню)");
		R(IntentKind.Chat, (Match _) => Chat("howto:nightlight"), "как (включить|выключить) (ночной свет|ночной режим|не беспокоить)");
		R(IntentKind.Chat, (Match _) => Chat("howto:wake"), "как (тебя|к тебе) (позвать|вызвать|обратиться)");
		R(IntentKind.Chat, (Match _) => Chat("howto:search"), "как (найти|искать) [что нибудь] в интернете");
		// Apps, their windows, players and search come last: their slots catch anything, and each builder
		// checks the name (weak verbs such as «включи» or «покажи» take only apps from the catalog).
		const string Send = "(отправь|отправить|скинь|скинуть|кинь|перешли|переслать|пошли|отошли|закинь)";
		R(IntentKind.Screenshot, ShotTo("send"), Send + " [мне] [этот|последний|тот] " + Shots + " {rest}");
		R(IntentKind.Screenshot, ShotTo("send-new"), "[сделай|сними] " + Shots + " [и] [скопируй [его]] [и] " + Send + " [его] {rest}", "(заскринь|заскриншоть|скринь) [экран] [и] " + Send + " [его] {rest}");
		const string PlayVerb = "(включи|вруби|врубай|включай|поставь|запусти|давай|играй|воспроизведи)";
		R(IntentKind.PlayInApp, MusicIn, PlayVerb + " [мне] [какую нибудь|что нибудь|мою|любую] (музыку|музон|музычку|музло|трек|песню|песни|плейлист|радио|что нибудь|волну|мою волну|видео|видос) {rest}", "(послушаем|послушать|хочу музыку|хочу послушать) {rest}");
		R(IntentKind.PlayInApp, PlayWhat, PlayVerb + " [мне] [трек|песню|альбом|исполнителя|группу|плейлист|клип|видео|ролик|фильм|сериал] {rest}", "(найди|поищи) (трек|песню|альбом|исполнителя|группу|плейлист|клип|видео|ролик|фильм|сериал) {rest}");
		R(IntentKind.PlayInApp, FindIn, "(найди|поищи|ищи|загугли|поиск) {rest}");
		R(IntentKind.Search, (Match m) => new AssistantIntent(IntentKind.Search, null, null, null, m.Groups["q"].Value.Trim()), "(найди|поищи|загугли|погугли|поиск|ищи) [в интернете|в гугле|в яндексе|в сети] {q}");
		R(IntentKind.CloseApp, (Match m) => CloseApp(m, force: true, strong: true), "(убей|убить|прибей|прибить|кильни|грохни|снеси) [процесс|приложение|программу] {app}", "(принудительно|насильно|жестко) (закрой|закрыть|заверши|завершить|выключи|выруби) {app}", "(закрой|закрыть|заверши|завершить|выключи|выруби) {app} (принудительно|насильно|жестко)", "(заверши|завершить|сними|снять) (процесс|задачу) {app}");
		R(IntentKind.CloseApp, (Match m) => CloseApp(m, force: false, strong: true), "(закрой|закрыть|закрывай|заверши|завершить|выйди из|выйти из|выход из) {app}");
		R(IntentKind.CloseApp, (Match m) => CloseApp(m, force: false, strong: false), "(выключи|выключить|выключай|выруби|вырубай|вырубить|отключи|отключить|гаси|потуши) {app}");
		R(IntentKind.Window, AppWindow("minimize"), "(сверни|свернуть|сворачивай|убери|скрой|спрячь) {app}");
		R(IntentKind.Window, AppWindow("maximize"), "(разверни|развернуть) {app} (на весь экран|во весь экран|на полный экран)");
		R(IntentKind.FocusApp, (Match m) => FocusApp(m, strong: true, needPreposition: true), "(переключись|переключи|переключиться|переключайся) {app}");
		R(IntentKind.FocusApp, (Match m) => FocusApp(m, strong: false, needPreposition: true), "(перейди|перейти|вернись|вернуться|иди) {app}");
		R(IntentKind.FocusApp, (Match m) => FocusApp(m, strong: false, needPreposition: false), "(разверни|развернуть|покажи|показать|верни|подними|открой окно) {app}");
		R(IntentKind.OpenApp, (Match m) => OpenApp(m, strong: true), "(открой|открыть|открывай|запусти|запустить|запускай|стартани|включи приложение|открой приложение|запусти приложение|открой программу|запусти программу|открой сайт|зайди на сайт|запусти игру|включи игру) {app}");
		R(IntentKind.PlayInApp, PlayApp, "(включи|вруби|врубай|включай|поставь|играй) {app}");
		R(IntentKind.OpenApp, (Match m) => OpenApp(m, strong: false), "(включи|вруби|врубай|включай|загрузи|зайди|заходи|погнали|го) {app}");
		R(IntentKind.OpenApp, OpenBare, "{app}");
		E(IntentKind.Chat, (Match _) => Chat("greet"), "(hi|hello|good morning|good afternoon|good evening)");
		E(IntentKind.Chat, (Match _) => Chat("who"), "(who are you|what('s| is) your name)");
		E(IntentKind.Chat, (Match _) => Chat("howareyou"), "(how are you|how's it going)");
		E(IntentKind.Chat, (Match _) => Chat("thanks"), "(thanks|thank you)");
		E(IntentKind.Chat, (Match _) => Chat("bye"), "(bye|goodbye|good night)");
		E(IntentKind.Chat, (Match _) => Chat("help"), "(what can you do|help)");
		E(IntentKind.Repeat, "(repeat [that]|say that again|what did you say)");
		E(IntentKind.TimerStatus, "how much time is left", "how long (is left|until the break)");
		E(IntentKind.Lock, "lock [the] (computer|screen|pc)");
		E(IntentKind.ScreenOff, "turn off the (screen|monitor|display)");
		E(IntentKind.Cancel, "(cancel|never mind|nevermind|forget it|shut up|quiet)");
		E(IntentKind.Stop, "(stop|stop it|stop playback|stop everything|stop the video)");
		E(IntentKind.Pause, "pause [the] [music|song|track]", "stop [the] music");
		E(IntentKind.Play, "(play|resume|continue) [the] [music|playback]", "unpause");
		E(IntentKind.Next, "(next|skip) [song|track]", "play [the] next (song|track)");
		E(IntentKind.Previous, "(previous|last) [song|track]", "play [the] previous (song|track)", "go back");
		E(IntentKind.NowPlaying, "what('s| is) (playing|this song)");
		E(IntentKind.Mute, "mute [the] [sound|volume]");
		E(IntentKind.Unmute, "unmute [the] [sound|volume]");
		E(IntentKind.VolumeSet, (Match m) => Percent(IntentKind.VolumeSet, m), "[set] [the] volume [to] {n} [percent]");
		E(IntentKind.VolumeUp, (Match m) => Relative(IntentKind.VolumeUp, m), "(louder|volume up|turn it up|turn up the volume)");
		E(IntentKind.VolumeDown, (Match m) => Relative(IntentKind.VolumeDown, m), "(quieter|softer|volume down|turn it down|turn down the volume)");
		E(IntentKind.BrightnessSet, (Match m) => Percent(IntentKind.BrightnessSet, m), "[set] [the] brightness [to] {n} [percent]");
		E(IntentKind.BrightnessUp, (Match m) => Relative(IntentKind.BrightnessUp, m), "(brighter|brightness up|increase [the] brightness)");
		E(IntentKind.BrightnessDown, (Match m) => Relative(IntentKind.BrightnessDown, m), "(darker|dimmer|brightness down|dim the screen|decrease [the] brightness)");
		E(IntentKind.FocusStart, (Match m) => Timer(IntentKind.FocusStart, m), "(focus|start [a] focus [timer]|set a timer|timer) (for|of) {d}", "{d} (focus|timer)");
		E(IntentKind.FocusStart, (Match _) => new AssistantIntent(IntentKind.FocusStart), "(start [a] focus [timer]|focus|pomodoro)");
		E(IntentKind.BreakStart, (Match m) => Timer(IntentKind.BreakStart, m), "[take a] break (for|of) {d}");
		E(IntentKind.BreakStart, (Match _) => new AssistantIntent(IntentKind.BreakStart), "[take a|start a] break");
		E(IntentKind.TimerStop, "(stop|cancel|reset) [the] (timer|focus)");
		E(IntentKind.Reminder, (Match m) => Reminder(m.Groups["rest"].Value), "remind me {rest}");
		E(IntentKind.Alarm, (Match m) => Alarm(m.Groups["rest"].Value), "(set [an] alarm|wake me up) {rest}");
		E(IntentKind.NightLightOn, "turn on [the] night light", "night light on");
		E(IntentKind.NightLightOff, "turn off [the] night light", "night light off");
		E(IntentKind.FocusAssistOn, "(turn on|enable) (do not disturb|focus assist)", "do not disturb");
		E(IntentKind.FocusAssistOff, "(turn off|disable) (do not disturb|focus assist)");
		E(IntentKind.WifiOn, "(turn on|enable) [the] wifi", "wifi on");
		E(IntentKind.WifiOff, "(turn off|disable) [the] wifi", "wifi off");
		E(IntentKind.BluetoothOn, "(turn on|enable) bluetooth", "bluetooth on");
		E(IntentKind.BluetoothOff, "(turn off|disable) bluetooth", "bluetooth off");
		E(IntentKind.Screenshot, "(take a|make a) (screenshot|screen shot)", "screenshot");
		E(IntentKind.Time, "what time is it", "what('s| is) the time", "time");
		E(IntentKind.Date, "what('s| is) the date [today]", "what day is it [today]");
		E(IntentKind.Weather, (Match _) => new AssistantIntent(IntentKind.Weather), "what('s| is) the weather [like] [today]", "weather", "how (cold|warm|hot) is it [outside]");
		E(IntentKind.Rates, CurrencyIntent, "[what('s| is) the] {c} (rate|price)", "how much is [the|a] {c}");
		E(IntentKind.Screenshot, Shot("copy"), "(take a|make a) (screenshot|screen shot) and copy it", "screenshot to [the] clipboard");
		E(IntentKind.Screenshot, Shot("copy-last"), "copy the (screenshot|screen shot)");
		E(IntentKind.Screenshot, Shot("area"), "screenshot [of] (an area|a region|part of the screen)");
		E(IntentKind.Hotkey, Key("ctrl+c"), "copy [that|this|it|the selection]");
		E(IntentKind.Hotkey, Key("ctrl+v"), "paste [it|that|here]");
		E(IntentKind.Hotkey, Key("ctrl+x"), "cut [that|this|it]");
		E(IntentKind.Hotkey, Key("ctrl+a"), "select all");
		E(IntentKind.Hotkey, Key("ctrl+z"), "undo [that]");
		E(IntentKind.Hotkey, Key("ctrl+y"), "redo [that]");
		E(IntentKind.Hotkey, Key("ctrl+s"), "save [it|the file|this]");
		E(IntentKind.Hotkey, Key("enter"), "press enter");
		E(IntentKind.Hotkey, Key("esc"), "press (escape|esc)");
		E(IntentKind.Hotkey, Key("alt+tab"), "switch (window|windows)", "(next|previous|other) window");
		E(IntentKind.Hotkey, Key("win+d"), "show [the] desktop");
		E(IntentKind.Hotkey, Key("win+m"), "minimize (all|everything) [windows]");
		E(IntentKind.Hotkey, Key("ctrl+t"), "[open a] new tab");
		E(IntentKind.Hotkey, Key("ctrl+w"), "close [the|this] tab");
		E(IntentKind.Hotkey, Key("ctrl+shift+t"), "reopen [the] [closed|last] tab");
		E(IntentKind.Hotkey, Key("f5"), "(refresh|reload) [the] [page]");
		E(IntentKind.Hotkey, Key("pagedown"), "scroll down");
		E(IntentKind.Hotkey, Key("pageup"), "scroll up");
		E(IntentKind.Window, Window("minimize"), "minimize [the|this] window");
		E(IntentKind.Window, Window("maximize"), "maximize [the|this] window");
		E(IntentKind.Window, Window("close"), "close [the|this] window");
		E(IntentKind.ListApps, "what('s| is) open", "(which|what) apps are (open|running)");
		E(IntentKind.RestartShell, "restart [the] explorer");
		E(IntentKind.CloseAll, "close (everything|all apps|all windows|all programs)");
		E(IntentKind.ShutdownAbort, "(cancel|abort|stop) [the] shutdown", "don't shut down");
		E(IntentKind.WindDown, "(let's|time to) wrap (it )?up", "wrap it up [it's bedtime]");
		E(IntentKind.WantWatch, (Match _) => Want(IntentKind.WantWatch, "movie"), "(i want to|let's) watch a (movie|film)", "what (movie|film) (to|should i) watch");
		E(IntentKind.WantWatch, (Match _) => Want(IntentKind.WantWatch, "video"), "(i want to|let's) watch something", "something to watch", "i'm bored");
		E(IntentKind.WantMusic, (Match _) => Want(IntentKind.WantMusic, ""), "(i want|let's have) [some] music", "(i want to|let's) listen to (something|music)", "something to listen to");
		E(IntentKind.Screenshot, ShotTo("send"), "(send|share) [the|a|this] (screenshot|screen shot) {rest}");
		E(IntentKind.Screenshot, ShotTo("send-new"), "take a (screenshot|screen shot) and (send|share) it {rest}");
		E(IntentKind.PlayInApp, MusicIn, "play [some] music {rest}");
		E(IntentKind.PlayInApp, PlayWhat, "play {rest}");
		E(IntentKind.Search, (Match m) => new AssistantIntent(IntentKind.Search, null, null, null, m.Groups["q"].Value.Trim()), "(search [for]|look up|google|find) {q}");
		E(IntentKind.CloseApp, (Match m) => CloseApp(m, force: true, strong: true), "(kill|force close|force quit) {app}");
		E(IntentKind.CloseApp, (Match m) => CloseApp(m, force: false, strong: true), "(close|quit|exit) {app}");
		E(IntentKind.Window, AppWindow("minimize"), "minimize {app}");
		E(IntentKind.FocusApp, (Match m) => FocusApp(m, strong: true, needPreposition: false), "(switch to|go to|focus) {app}");
		E(IntentKind.OpenApp, (Match m) => OpenApp(m, strong: true), "(open|launch|start) {app}");
	}

	private static void R(IntentKind kind, params string[] templates)
	{
		R(kind, null, templates);
	}

	private static void R(IntentKind kind, Func<Match, AssistantIntent?>? build, params string[] templates)
	{
		foreach (string template in templates)
		{
			Ru.Add(new Template(kind, Compile(template), build, template));
		}
	}

	private static void E(IntentKind kind, params string[] templates)
	{
		E(kind, null, templates);
	}

	private static void E(IntentKind kind, Func<Match, AssistantIntent?>? build, params string[] templates)
	{
		foreach (string template in templates)
		{
			En.Add(new Template(kind, Compile(template), build, template));
		}
	}

	private const string Shots = "(скриншотик|скриншоты|скриншота|скриншот|скринчик|скрина|скрины|скрин|снимок экрана|фото экрана|снимок)";

	private static readonly string[] AppPrepositions = new string[] { "в", "во", "на", "из", "через", "к", "ко", "in", "on", "to", "from" };

	/// <summary>Words that follow «закрой»/«открой» but are not apps («закрой окно», «открой всё»).</summary>
	private static readonly HashSet<string> NotApps = new HashSet<string>(StringComparer.Ordinal)
	{
		"окно", "окна", "вкладку", "вкладка", "вкладки", "все", "это", "его", "ее", "их", "программу", "приложение", "глаза", "рот", "дверь",
		"window", "tab", "it", "this", "all", "everything"
	};

	private static Func<Match, AssistantIntent?> Key(string combo)
	{
		return (Match _) => new AssistantIntent(IntentKind.Hotkey, null, null, null, combo);
	}

	private static Func<Match, AssistantIntent?> Window(string action)
	{
		return (Match _) => new AssistantIntent(IntentKind.Window, null, null, null, action);
	}

	private static Func<Match, AssistantIntent?> Shot(string mode)
	{
		return (Match _) => new AssistantIntent(IntentKind.Screenshot, null, null, null, mode);
	}

	private static AssistantIntent Want(IntentKind kind, string what)
	{
		return new AssistantIntent(kind, null, null, null, what);
	}

	/// <summary>
	/// The app slot as said: "" when it starts inside a word («закройся») or swallows a second command
	/// («телеграм и вставь», which the compound splitter then takes). A leading «в»/«на» is dropped and reported.
	/// </summary>
	internal static string AppSlot(Match m, out bool preposition)
	{
		preposition = false;
		Group group = m.Groups["app"];
		if (!group.Success || group.Length == 0 || (group.Index > 0 && m.Value[group.Index - 1] != ' '))
		{
			return "";
		}
		string text = group.Value.Trim();
		int num = text.IndexOf(' ');
		if (num > 0 && AppPrepositions.Contains(text.Substring(0, num)))
		{
			text = text.Substring(num + 1);
			preposition = true;
		}
		string padded = " " + text + " ";
		if (Joints.Any((string j) => padded.Contains(j, StringComparison.Ordinal)))
		{
			return "";
		}
		return text;
	}

	private static AssistantIntent? OpenApp(Match m, bool strong)
	{
		string text = AppSlot(m, out bool _);
		if (text.Length == 0 || NotApps.Contains(text))
		{
			return null;
		}
		if (!strong && AppCatalog.Find(text) == null && AppFinder.Folder(text) == null)
		{
			return null;
		}
		return new AssistantIntent(IntentKind.OpenApp, null, null, null, text);
	}

	/// <summary>A bare app name («телега», «спотифай»); «ютуб» alone means «something to watch» and is asked first.</summary>
	private static AssistantIntent? OpenBare(Match m)
	{
		CatalogApp? catalogApp = AppCatalog.FindBare(m.Value);
		if (catalogApp == null)
		{
			return null;
		}
		if (catalogApp.Id == "youtube")
		{
			return Want(IntentKind.WantWatch, "video");
		}
		return new AssistantIntent(IntentKind.OpenApp, null, null, null, m.Value.Trim());
	}

	private static AssistantIntent? CloseApp(Match m, bool force, bool strong)
	{
		string text = AppSlot(m, out bool _);
		if (text.Length == 0 || NotApps.Contains(text))
		{
			return null;
		}
		if (!strong && AppCatalog.Find(text) == null)
		{
			return null;
		}
		return new AssistantIntent(IntentKind.CloseApp, force ? 1 : null, null, null, text);
	}

	private static AssistantIntent? FocusApp(Match m, bool strong, bool needPreposition)
	{
		bool preposition;
		string text = AppSlot(m, out preposition);
		if (text.Length == 0 || NotApps.Contains(text) || (needPreposition && !preposition))
		{
			return null;
		}
		if (!strong && AppCatalog.Find(text) == null)
		{
			return null;
		}
		return new AssistantIntent(IntentKind.FocusApp, null, null, null, text);
	}

	private static Func<Match, AssistantIntent?> AppWindow(string action)
	{
		return delegate(Match m)
		{
			string text = AppSlot(m, out bool _);
			return (text.Length == 0 || AppCatalog.Find(text) == null) ? null : new AssistantIntent(IntentKind.Window, null, null, null, action)
			{
				Query = text
			};
		};
	}

	/// <summary>«включи спотифай», «вруби яндекс музыку»: a player starts and plays. Other apps fall to plain opening.</summary>
	private static AssistantIntent? PlayApp(Match m)
	{
		string text = AppSlot(m, out bool _);
		CatalogApp? catalogApp = ((text.Length > 0) ? AppCatalog.Find(text) : null);
		if (catalogApp == null || !catalogApp.Is(AppTraits.Music))
		{
			return null;
		}
		return new AssistantIntent(IntentKind.PlayInApp, null, null, null, text);
	}

	private static string[] Words(string text)
	{
		return text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
	}

	/// <summary>«в спотифай», «на ютубе»: the app after a leading preposition, or "".</summary>
	internal static string AfterPreposition(string rest)
	{
		string[] array = Words(rest);
		if (array.Length < 2 || !AppPrepositions.Contains(array[0]))
		{
			return "";
		}
		return string.Join(' ', array.Skip(1));
	}

	/// <summary>«поставь музыку в спотифае»: play in that player (or open that site).</summary>
	private static AssistantIntent? MusicIn(Match m)
	{
		string text = AfterPreposition(m.Groups["rest"].Value);
		CatalogApp? catalogApp = ((text.Length > 0) ? AppCatalog.Find(text) : null);
		if (catalogApp == null || !catalogApp.PlaysMedia)
		{
			return null;
		}
		return new AssistantIntent(IntentKind.PlayInApp, null, null, null, text);
	}

	/// <summary>«кино группа крови в спотифай»: the app after the last preposition, and what to find there.</summary>
	private static AssistantIntent? PlayWhat(Match m)
	{
		string[] array = Words(m.Groups["rest"].Value);
		for (int num = array.Length - 2; num >= 1; num--)
		{
			if (AppPrepositions.Contains(array[num]))
			{
				string text = string.Join(' ', array.Skip(num + 1));
				CatalogApp? catalogApp = AppCatalog.Find(text);
				if (catalogApp != null && catalogApp.PlaysMedia)
				{
					return new AssistantIntent(IntentKind.PlayInApp, null, null, null, text)
					{
						Query = string.Join(' ', array.Take(num))
					};
				}
			}
		}
		return null;
	}

	/// <summary>«найди на ютубе котиков»: a site or player with a search page right after the preposition.</summary>
	private static AssistantIntent? FindIn(Match m)
	{
		string[] array = Words(m.Groups["rest"].Value);
		if (array.Length < 3 || !AppPrepositions.Contains(array[0]))
		{
			return null;
		}
		for (int num = Math.Min(3, array.Length - 2); num >= 1; num--)
		{
			string text = string.Join(' ', array.Skip(1).Take(num));
			CatalogApp? catalogApp = AppCatalog.Find(text);
			if (catalogApp != null && (catalogApp.WebSearch != null || catalogApp.AppSearch != null))
			{
				return new AssistantIntent(IntentKind.PlayInApp, null, null, null, text)
				{
					Query = string.Join(' ', array.Skip(1 + num))
				};
			}
		}
		return null;
	}

	/// <summary>«отправь скрин в телеграм»: the app the screenshot goes to.</summary>
	private static Func<Match, AssistantIntent?> ShotTo(string mode)
	{
		return delegate(Match m)
		{
			string text = AfterPreposition(m.Groups["rest"].Value);
			return (text.Length == 0 || AppCatalog.Find(text) == null) ? null : new AssistantIntent(IntentKind.Screenshot, null, null, null, mode)
			{
				Query = text
			};
		};
	}

	/// <summary>Turns a hassil-style template into an anchored regex over normalised text.</summary>
	internal static Regex Compile(string template)
	{
		StringBuilder stringBuilder = new StringBuilder("^");
		int i = 0;
		while (i < template.Length)
		{
			char c = template[i];
			switch (c)
			{
			case '(':
				if (i + 2 < template.Length && template[i + 1] == '?' && template[i + 2] == '<')
				{
					int num = template.IndexOf('>', i);
					stringBuilder.Append(template, i, num - i + 1);
					i = num + 1;
					continue;
				}
				stringBuilder.Append("(?:");
				break;
			case ')':
				stringBuilder.Append(')');
				break;
			case '[':
				stringBuilder.Append("(?:");
				break;
			case ']':
				stringBuilder.Append(")?");
				break;
			case '|':
				stringBuilder.Append('|');
				break;
			case '?':
				stringBuilder.Append('?');
				break;
			case ' ':
				stringBuilder.Append(@"\s*");
				break;
			case '{':
			{
				int num2 = template.IndexOf('}', i);
				string name = template.Substring(i + 1, num2 - i - 1);
				stringBuilder.Append("(?<").Append(name).Append(">.+?)");
				i = num2 + 1;
				continue;
			}
			default:
				stringBuilder.Append(Regex.Escape(c.ToString()));
				break;
			}
			i++;
		}
		stringBuilder.Append("$");
		return new Regex(stringBuilder.ToString(), RegexOptions.CultureInvariant | RegexOptions.Compiled);
	}

	/// <summary>Lower case, ё → е, no punctuation, single spaces; Wi-Fi and Bluetooth spelled one way.</summary>
	public static string Normalize(string text)
	{
		StringBuilder stringBuilder = new StringBuilder(text.Length);
		foreach (char c in text.ToLowerInvariant())
		{
			char c2 = ((c == 'ё') ? 'е' : c);
			if (char.IsLetterOrDigit(c2) || c2 == ':' || c2 == '%' || c2 == '\'')
			{
				stringBuilder.Append(c2);
			}
			else if (c2 == '-' || char.IsWhiteSpace(c2) || char.IsPunctuation(c2))
			{
				stringBuilder.Append(' ');
			}
		}
		string input = " " + Regex.Replace(stringBuilder.ToString(), @"\s+", " ").Trim() + " ";
		// Recognisers often lose the first sound of a command («делай потише») or hear the polite form.
		input = input.Replace(" делай ", " сделай ").Replace(" сделайте ", " сделай ").Replace(" поставьте ", " поставь ").Replace(" включите ", " включи ").Replace(" выключите ", " выключи ");
		input = input.Replace(" вай фай ", " вайфай ").Replace(" wi fi ", " вайфай ").Replace(" wifi ", " вайфай ").Replace(" вифи ", " вайфай ").Replace(" блютус ", " блютуз ").Replace(" блютус ", " блютуз ").Replace(" bluetooth ", " блютуз ").Replace(" блю туз ", " блютуз ");
		return input.Trim();
	}

	/// <summary>Drops the assistant's name and politeness so templates can be strict.</summary>
	public static string StripFillers(string normalized)
	{
		string text = " " + normalized + " ";
		bool flag;
		do
		{
			flag = false;
			string[] fillers = Fillers;
			foreach (string text2 in fillers)
			{
				if (text.StartsWith(" " + text2 + " ", StringComparison.Ordinal))
				{
					text = text.Substring(text2.Length + 1);
					flag = true;
				}
				if (text.EndsWith(" " + text2 + " ", StringComparison.Ordinal) && text.Trim().Length > text2.Length)
				{
					text = text.Substring(0, text.Length - text2.Length - 1);
					flag = true;
				}
			}
		}
		while (flag);
		return text.Replace(" пожалуйста ", " ").Trim();
	}

	public static AssistantIntent Parse(string text, string language = "ru")
	{
		return Parse(text, language, DateTimeOffset.Now);
	}

	public static AssistantIntent Parse(string text, string language, DateTimeOffset now)
	{
		_now = now;
		string text2 = StripFillers(Normalize(text));
		if (text2.Length == 0)
		{
			return AssistantIntent.None;
		}
		AssistantIntent assistantIntent = Single(text2, language);
		// «подожди» alone is no command: it only spaces out the steps of a chain.
		if (assistantIntent.Kind != IntentKind.None && assistantIntent.Kind != IntentKind.Wait)
		{
			return assistantIntent;
		}
		return Compound(text2, language);
	}

	private static readonly string[] Joints = new string[11] { " а потом ", " и потом ", " и затем ", " а затем ", " после этого ", " потом ", " затем ", " и ещё ", " и еще ", " и ", " then " };

	/// <summary>«открой телегу подожди и вставь»: «подожди» becomes a step of its own.</summary>
	private static readonly Regex WaitJoint = new Regex(@"\s(подожди|подождите|погоди|обожди|жди)(\s(?:секунду|секундочку|немного|чуть чуть|чуть|чуток|пару секунд|две секунды|три секунды|несколько секунд))?(?=\s)", RegexOptions.CultureInvariant | RegexOptions.Compiled);

	/// <summary>
	/// «сделай потише и поставь фокус на час»: split at the joints and accept only when every piece is a
	/// command on its own (a reminder's «купить хлеб и молоко» never splits, the whole phrase matched first).
	/// The host runs the pieces in order and waits for an app it has just opened before pressing keys in it.
	/// </summary>
	private static AssistantIntent Compound(string text, string language)
	{
		string text2 = WaitJoint.Replace(" " + text + " ", " и $1$2 и ");
		text2 = Regex.Replace(text2, @"\s+", " ");
		while (text2.Contains(" и и ", StringComparison.Ordinal))
		{
			text2 = text2.Replace(" и и ", " и ");
		}
		List<string> list = new List<string> { text2.Trim() };
		string[] joints = Joints;
		foreach (string separator in joints)
		{
			list = list.SelectMany((string p) => (" " + p + " ").Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Where((string p) => p.Length > 0 && p != "и").ToList();
		}
		if (list.Count < 2 || list.Count > 6)
		{
			return AssistantIntent.None;
		}
		List<AssistantIntent> list2 = new List<AssistantIntent>();
		foreach (string item in list)
		{
			AssistantIntent assistantIntent = Single(StripFillers(item), language);
			IntentKind kind = assistantIntent.Kind;
			if (kind == IntentKind.None || kind == IntentKind.Cancel || kind == IntentKind.Chat || kind == IntentKind.Search || kind == IntentKind.Repeat || kind == IntentKind.WindDown || kind == IntentKind.WantMusic || kind == IntentKind.WantWatch)
			{
				return AssistantIntent.None;
			}
			// Inside a chain «стоп» only pauses the music: it never closes Moku halfway through.
			if (kind == IntentKind.Stop)
			{
				assistantIntent = assistantIntent with
				{
					Number = -1
				};
			}
			list2.Add(assistantIntent);
		}
		if (list2.All((AssistantIntent p) => p.Kind == IntentKind.Wait))
		{
			return AssistantIntent.None;
		}
		return new AssistantIntent(IntentKind.Multi)
		{
			Parts = list2
		};
	}

	private static AssistantIntent Single(string text2, string language)
	{
		foreach (List<Template> item in (language == "en") ? new List<Template>[2] { En, Ru } : new List<Template>[2] { Ru, En })
		{
			foreach (Template item2 in item)
			{
				Match match = item2.Pattern.Match(text2);
				if (match.Success)
				{
					AssistantIntent assistantIntent = ((item2.Build == null) ? new AssistantIntent(item2.Kind) : item2.Build(match));
					if ((object)assistantIntent != null)
					{
						return assistantIntent;
					}
				}
			}
		}
		return AssistantIntent.None;
	}

	[ThreadStatic]
	private static DateTimeOffset _now;

	private static DateTimeOffset Now
	{
		get
		{
			if (!(_now == default(DateTimeOffset)))
			{
				return _now;
			}
			return DateTimeOffset.Now;
		}
	}

	private static AssistantIntent? Percent(IntentKind kind, Match m)
	{
		int? num = SpokenNumbers.Parse(m.Groups["n"].Value);
		if (!num.HasValue || num < 0 || num > 100)
		{
			return null;
		}
		return new AssistantIntent(kind, num);
	}

	private static AssistantIntent? Chat(string topic)
	{
		return new AssistantIntent(IntentKind.Chat, null, null, null, topic);
	}

	/// <summary>The step a relative change takes: «чуть» 5, plain 10, «намного» 25, or the number said.</summary>
	private static AssistantIntent? Relative(IntentKind kind, Match m)
	{
		Group group = m.Groups["n"];
		if (!group.Success || group.Value.Length == 0)
		{
			string value = m.Groups["i"].Value;
			int? number = value switch
			{
				"чуть" or "чуть чуть" or "чуточку" or "немного" or "немножко" or "слегка" or "капельку" or "a bit" or "a little" or "slightly" => 5,
				"намного" or "гораздо" or "сильно" or "значительно" or "очень" or "much" or "a lot" => 25,
				_ => null,
			};
			return new AssistantIntent(kind, number);
		}
		int? num = SpokenNumbers.Parse(group.Value);
		if (!num.HasValue || num <= 0 || num > 100)
		{
			return null;
		}
		return new AssistantIntent(kind, num);
	}

	private static AssistantIntent? Timer(IntentKind kind, Match m)
	{
		TimeSpan? timeSpan = SpokenNumbers.ParseDuration(m.Groups["d"].Value);
		if (!timeSpan.HasValue)
		{
			int? num = SpokenNumbers.Parse(m.Groups["d"].Value);
			if (!num.HasValue || num <= 0)
			{
				return null;
			}
			timeSpan = TimeSpan.FromMinutes(num.Value);
		}
		if (timeSpan.Value <= TimeSpan.Zero || timeSpan.Value > TimeSpan.FromHours(3.0))
		{
			return null;
		}
		return new AssistantIntent(kind, null, timeSpan);
	}

	private static AssistantIntent? CurrencyIntent(Match m)
	{
		string text = Currency(m.Groups["c"].Value);
		if (text.Length != 0)
		{
			return new AssistantIntent(IntentKind.Rates, null, null, null, text);
		}
		return null;
	}

	private static string Currency(string spoken)
	{
		string text = spoken.Trim();
		if (text.StartsWith("доллар", StringComparison.Ordinal) || text.StartsWith("бакс", StringComparison.Ordinal) || text.Contains("usd") || text.StartsWith("dollar", StringComparison.Ordinal))
		{
			return "USD";
		}
		if (text.StartsWith("евро", StringComparison.Ordinal) || text.StartsWith("euro", StringComparison.Ordinal) || text == "eur")
		{
			return "EUR";
		}
		if (text.StartsWith("юан", StringComparison.Ordinal) || text.StartsWith("yuan", StringComparison.Ordinal))
		{
			return "CNY";
		}
		if (text.StartsWith("фунт", StringComparison.Ordinal) || text.StartsWith("pound", StringComparison.Ordinal))
		{
			return "GBP";
		}
		if (text.StartsWith("иен", StringComparison.Ordinal) || text.StartsWith("йен", StringComparison.Ordinal) || text.StartsWith("yen", StringComparison.Ordinal))
		{
			return "JPY";
		}
		if (text.StartsWith("тенге", StringComparison.Ordinal))
		{
			return "KZT";
		}
		if (text.StartsWith("лир", StringComparison.Ordinal))
		{
			return "TRY";
		}
		if (text.StartsWith("биткоин", StringComparison.Ordinal) || text.StartsWith("биткойн", StringComparison.Ordinal) || text.StartsWith("bitcoin", StringComparison.Ordinal))
		{
			return "BTC";
		}
		if (text.StartsWith("эфир", StringComparison.Ordinal) || text.StartsWith("ethereum", StringComparison.Ordinal))
		{
			return "ETH";
		}
		if (text.StartsWith("рубл", StringComparison.Ordinal) || text.StartsWith("ruble", StringComparison.Ordinal) || text.StartsWith("rouble", StringComparison.Ordinal))
		{
			return "RUB";
		}
		if (text.StartsWith("франк", StringComparison.Ordinal))
		{
			return "CHF";
		}
		if (text.Length == 3 && text.All(char.IsAsciiLetter))
		{
			return text.ToUpperInvariant();
		}
		return "";
	}

	/// <summary>"через двадцать минут позвонить маме", "позвонить маме в шесть вечера", "завтра в девять про встречу".</summary>
	internal static AssistantIntent? Reminder(string rest)
	{
		if (!FindTime(rest, out var when, out var text, out var tomorrow))
		{
			return null;
		}
		text = CleanReminderText(text);
		if (text.Length == 0)
		{
			text = "Напоминание";
		}
		return new AssistantIntent(IntentKind.Reminder, null, null, when, text, tomorrow);
	}

	internal static AssistantIntent? Alarm(string rest)
	{
		string text = rest.Trim();
		if (text.StartsWith("на ", StringComparison.Ordinal))
		{
			text = "в " + text.Substring(3);
		}
		else if (text.StartsWith("at ", StringComparison.Ordinal) || text.StartsWith("for ", StringComparison.Ordinal))
		{
			text = "в " + text.Substring(text.IndexOf(' ') + 1);
		}
		if (!FindTime(text, out var when, out var _, out var tomorrow))
		{
			return null;
		}
		return new AssistantIntent(IntentKind.Alarm, null, null, when, "Будильник", tomorrow);
	}

	private static string CleanReminderText(string text)
	{
		string text2 = " " + text.Trim() + " ";
		string[] array = new string[14] { " о том что ", " о том чтобы ", " что надо ", " что нужно ", " чтобы ", " что ", " про ", " о ", " об ", " насчет ", " to ", " that ", " about ", " мне " };
		bool flag = true;
		while (flag)
		{
			flag = false;
			string[] array2 = array;
			foreach (string text3 in array2)
			{
				if (text2.StartsWith(text3, StringComparison.Ordinal))
				{
					text2 = " " + text2.Substring(text3.Length);
					flag = true;
				}
			}
		}
		string text4 = text2.Trim();
		if (text4.Length > 0)
		{
			text4 = char.ToUpper(text4[0]) + text4.Substring(1);
		}
		return text4;
	}

	/// <summary>Finds "через …", "[завтра] в …", "завтра", "in …", "at …" anywhere in the phrase; the rest is the text.</summary>
	internal static bool FindTime(string phrase, out DateTimeOffset when, out string text, out bool tomorrow)
	{
		when = default(DateTimeOffset);
		text = phrase;
		tomorrow = false;
		string[] array = SpokenNumbers.Words2(phrase);
		DateTimeOffset now = Now;
		for (int i = 0; i < array.Length; i++)
		{
			string text2 = array[i];
			if (text2 == "через" || text2 == "in")
			{
				TimeSpan duration;
				int num = SpokenNumbers.TakeDuration(array, i + 1, out duration);
				if (num > 0 && duration > TimeSpan.Zero)
				{
					when = now + duration;
					text = Join(array, 0, i) + " " + Join(array, i + 1 + num, array.Length);
					text = text.Trim();
					return true;
				}
			}
			int num2 = i;
			int dayShift = 0;
			if (text2 == "завтра" || text2 == "tomorrow")
			{
				dayShift = 1;
				num2 = i + 1;
			}
			else if (text2 == "послезавтра")
			{
				dayShift = 2;
				num2 = i + 1;
			}
			if (num2 < array.Length && (array[num2] == "в" || array[num2] == "во" || array[num2] == "at" || array[num2] == "к"))
			{
				int num3 = SpokenNumbers.TakeClock(array, num2 + 1, out var hour, out var minute);
				if (num3 > 0)
				{
					int num4 = num2 + 1 + num3;
					if (num4 < array.Length && (array[num4] == "утра" || array[num4] == "вечера"))
					{
						num4++;
					}
					DateTimeOffset dateTimeOffset = new DateTimeOffset(now.Year, now.Month, now.Day, hour, minute, 0, now.Offset).AddDays(dayShift);
					if (dayShift == 0 && dateTimeOffset <= now)
					{
						if (hour < 12 && !ClockHadDaypart(array, num2 + 1, num3) && dateTimeOffset.AddHours(12.0) > now)
						{
							dateTimeOffset = dateTimeOffset.AddHours(12.0);
						}
						else
						{
							dateTimeOffset = dateTimeOffset.AddDays(1.0);
							tomorrow = true;
						}
					}
					when = dateTimeOffset;
					tomorrow |= dayShift > 0;
					text = (Join(array, 0, i) + " " + Join(array, num4, array.Length)).Trim();
					return true;
				}
			}
			if (dayShift > 0)
			{
				DateTimeOffset dateTimeOffset2 = new DateTimeOffset(now.Year, now.Month, now.Day, 9, 0, 0, now.Offset).AddDays(dayShift);
				when = dateTimeOffset2;
				tomorrow = true;
				text = (Join(array, 0, i) + " " + Join(array, i + 1, array.Length)).Trim();
				return true;
			}
		}
		return false;
	}

	private static bool ClockHadDaypart(string[] words, int start, int count)
	{
		for (int i = start; i < start + count && i < words.Length; i++)
		{
			switch (words[i])
			{
			case "утра":
			case "дня":
			case "вечера":
			case "ночи":
			case "am":
			case "pm":
				return true;
			}
			if (words[i].Contains(':'))
			{
				return true;
			}
		}
		if (start < words.Length)
		{
			int? num = SpokenNumbers.Parse(words[start]);
			if (num.HasValue && num >= 13)
			{
				return true;
			}
		}
		return false;
	}

	private static string Join(string[] words, int from, int to)
	{
		if (from >= to)
		{
			return "";
		}
		return string.Join(" ", words, from, to - from);
	}

	/// <summary>Every word the Russian templates can say, for the Vosk command grammar.</summary>
	public static IReadOnlyList<string> Vocabulary()
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		foreach (Template item in Ru)
		{
			foreach (string item2 in Expand(item.Source))
			{
				foreach (Match item3 in Regex.Matches(item2, @"\p{IsCyrillic}+"))
				{
					hashSet.Add(item3.Value);
				}
			}
		}
		// App names («телеграм», «дискорд», «спотифай») sit in {app} slots, so the grammar learns them from the catalog.
		foreach (string word in AppCatalog.SpokenWords())
		{
			if (word.Length >= 3)
			{
				hashSet.Add(word);
			}
		}
		return hashSet.OrderBy((string w) => w, StringComparer.Ordinal).ToArray();
	}

	/// <summary>Every sentence a template can say (slots left empty), capped so no template can explode.</summary>
	internal static List<string> Expand(string template)
	{
		int pos = 0;
		return Sequence(template, ref pos);
	}

	private static List<string> Sequence(string t, ref int pos)
	{
		List<string> list = new List<string> { "" };
		while (pos < t.Length && t[pos] != '|' && t[pos] != ')' && t[pos] != ']')
		{
			char c = t[pos];
			if (c == '(' || c == '[')
			{
				pos++;
				if (pos + 1 < t.Length && t[pos] == '?' && t[pos + 1] == '<')
				{
					pos = t.IndexOf('>', pos) + 1;
				}
				List<string> list2 = new List<string>();
				while (true)
				{
					list2.AddRange(Sequence(t, ref pos));
					if (pos < t.Length && t[pos] == '|')
					{
						pos++;
						continue;
					}
					break;
				}
				pos++;
				if (c == '[' || (pos < t.Length && t[pos] == '?'))
				{
					list2.Add("");
					if (pos < t.Length && t[pos] == '?')
					{
						pos++;
					}
				}
				List<string> list3 = new List<string>();
				foreach (string item in list)
				{
					foreach (string item2 in list2)
					{
						if (list3.Count < 4096)
						{
							list3.Add(item + item2);
						}
					}
				}
				list = list3;
			}
			else if (c == '{')
			{
				pos = t.IndexOf('}', pos) + 1;
				list = list.Select((string s) => s + " ").ToList();
			}
			else
			{
				int num = pos;
				while (pos < t.Length && "()[]{}|?".IndexOf(t[pos]) < 0)
				{
					pos++;
				}
				string lit = t.Substring(num, pos - num);
				list = list.Select((string s) => s + lit).ToList();
				if (pos < t.Length && t[pos] == '?')
				{
					pos++;
				}
			}
		}
		return list;
	}
}
