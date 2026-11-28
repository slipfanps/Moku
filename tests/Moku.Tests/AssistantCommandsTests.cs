using System;
using System.Linq;
using System.Text.Json.Nodes;
using Moku.Services.Assistant;
using Xunit;

namespace Moku.Tests;

/// <summary>Computer control by voice: «стоп», apps, keys, windows, screenshot chains, the catalog and the AI tools.</summary>
public class AssistantCommandsTests
{
	private static readonly DateTimeOffset Noon = new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.FromHours(3));

	private static AssistantIntent P(string text, string language = "ru")
	{
		return IntentParser.Parse(text, language, Noon);
	}

	[Theory]
	[InlineData("стоп")]
	[InlineData("Стоп!")]
	[InlineData("Моку, стоп")]
	[InlineData("стоп стоп")]
	[InlineData("стой")]
	[InlineData("останови")]
	[InlineData("хватит играть")]
	[InlineData("останови видео")]
	[InlineData("выруби видос")]
	[InlineData("стоп всё")]
	[InlineData("stop")]
	public void StopPausesWhateverPlays(string text)
	{
		AssistantIntent intent = P(text);
		Assert.Equal(IntentKind.Stop, intent.Kind);
		Assert.Null(intent.Number);
	}

	[Theory]
	[InlineData("стоп таймер", IntentKind.TimerStop)]
	[InlineData("стоп музыка", IntentKind.Pause)]
	[InlineData("выключи музыку", IntentKind.Pause)]
	[InlineData("врубай музон", IntentKind.Play)]
	[InlineData("вырубай музон", IntentKind.Pause)]
	[InlineData("поставь музычку", IntentKind.Play)]
	[InlineData("отмена", IntentKind.Cancel)]
	[InlineData("хватит", IntentKind.Cancel)]
	[InlineData("замолчи", IntentKind.Cancel)]
	[InlineData("отмени", IntentKind.Cancel)]
	[InlineData("повтори", IntentKind.Repeat)]
	[InlineData("выключи звук", IntentKind.Mute)]
	[InlineData("вырубай звук", IntentKind.Mute)]
	[InlineData("дальше", IntentKind.Next)]
	[InlineData("скипни", IntentKind.Next)]
	[InlineData("назад", IntentKind.Previous)]
	[InlineData("пауза", IntentKind.Pause)]
	[InlineData("громче", IntentKind.VolumeUp)]
	public void StopDoesNotSwallowOtherCommands(string text, IntentKind kind)
	{
		Assert.Equal(kind, P(text).Kind);
	}

	[Theory]
	[InlineData("открой телеграм", "telegram")]
	[InlineData("запусти телегу", "telegram")]
	[InlineData("включи телегу", "telegram")]
	[InlineData("врубай дискорд", "discord")]
	[InlineData("давай стим", "steam")]
	[InlineData("открой хром", "chrome")]
	[InlineData("запусти яндекс музыку", "yandexmusic")]
	[InlineData("открой вотсап", "whatsapp")]
	[InlineData("зайди в вк", "vk")]
	[InlineData("открой ютубчик", "youtube")]
	[InlineData("телега", "telegram")]
	[InlineData("дискорд", "discord")]
	[InlineData("открой эпик геймс", "epic")]
	[InlineData("запусти батл нет", "battlenet")]
	[InlineData("открой диспетчер задач", "taskmgr")]
	[InlineData("открой калькулятор", "calculator")]
	[InlineData("открой блокнот", "notepad")]
	[InlineData("запусти обс", "obs")]
	[InlineData("открой вс код", "vscode")]
	[InlineData("открой проводник", "explorer")]
	[InlineData("open spotify", "spotify", "en")]
	public void OpenAnApp(string text, string id, string language = "ru")
	{
		AssistantIntent intent = P(text, language);
		Assert.Equal(IntentKind.OpenApp, intent.Kind);
		Assert.Equal(id, AppCatalog.Find(intent.Text)?.Id);
	}

	[Theory]
	[InlineData("закрой телеграм", "telegram", false)]
	[InlineData("закрой телегу", "telegram", false)]
	[InlineData("выключи дискорд", "discord", false)]
	[InlineData("вырубай стим", "steam", false)]
	[InlineData("выйди из стима", "steam", false)]
	[InlineData("закрой хром", "chrome", false)]
	[InlineData("закрой яндекс музыку", "yandexmusic", false)]
	[InlineData("убей телегу", "telegram", true)]
	[InlineData("закрой хром принудительно", "chrome", true)]
	[InlineData("принудительно закрой дискорд", "discord", true)]
	[InlineData("заверши процесс стим", "steam", true)]
	[InlineData("close telegram", "telegram", false, "en")]
	[InlineData("kill discord", "discord", true, "en")]
	public void CloseAnApp(string text, string id, bool force, string language = "ru")
	{
		AssistantIntent intent = P(text, language);
		Assert.Equal(IntentKind.CloseApp, intent.Kind);
		Assert.Equal(id, AppCatalog.Find(intent.Text)?.Id);
		Assert.Equal(force ? 1 : null, intent.Number);
	}

	[Theory]
	[InlineData("закрой окно", IntentKind.Window)]
	[InlineData("закрой вкладку", IntentKind.Hotkey)]
	[InlineData("выключи экран", IntentKind.ScreenOff)]
	[InlineData("выключи ночной свет", IntentKind.NightLightOff)]
	public void CloseWordsKeepTheirOldMeaning(string text, IntentKind kind)
	{
		Assert.Equal(kind, P(text).Kind);
	}

	[Theory]
	[InlineData("выключи компьютер")]
	[InlineData("выключи свет")]
	[InlineData("включи режим полета")]
	[InlineData("покажи погоду завтра в москве")]
	public void WeakVerbsTakeOnlyKnownApps(string text)
	{
		IntentKind kind = P(text).Kind;
		Assert.NotEqual(IntentKind.CloseApp, kind);
		Assert.NotEqual(IntentKind.OpenApp, kind);
		Assert.NotEqual(IntentKind.FocusApp, kind);
	}

	[Theory]
	[InlineData("переключись на телеграм", "telegram")]
	[InlineData("перейди в дискорд", "discord")]
	[InlineData("покажи стим", "steam")]
	[InlineData("switch to chrome", "chrome", "en")]
	public void FocusAnApp(string text, string id, string language = "ru")
	{
		AssistantIntent intent = P(text, language);
		Assert.Equal(IntentKind.FocusApp, intent.Kind);
		Assert.Equal(id, AppCatalog.Find(intent.Text)?.Id);
	}

	[Theory]
	[InlineData("скопируй", "ctrl+c")]
	[InlineData("скопируй это", "ctrl+c")]
	[InlineData("копируй текст", "ctrl+c")]
	[InlineData("вставь", "ctrl+v")]
	[InlineData("вставь сюда", "ctrl+v")]
	[InlineData("вставь скрин", "ctrl+v")]
	[InlineData("вырежи", "ctrl+x")]
	[InlineData("выдели всё", "ctrl+a")]
	[InlineData("сохрани", "ctrl+s")]
	[InlineData("сохрани файл", "ctrl+s")]
	[InlineData("отмени действие", "ctrl+z")]
	[InlineData("верни как было", "ctrl+z")]
	[InlineData("повтори действие", "ctrl+y")]
	[InlineData("нажми энтер", "enter")]
	[InlineData("нажми эскейп", "esc")]
	[InlineData("переключи окно", "alt+tab")]
	[InlineData("переключись на другое окно", "alt+tab")]
	[InlineData("покажи рабочий стол", "win+d")]
	[InlineData("сверни все окна", "win+m")]
	[InlineData("новая вкладка", "ctrl+t")]
	[InlineData("закрой вкладку", "ctrl+w")]
	[InlineData("верни закрытую вкладку", "ctrl+shift+t")]
	[InlineData("обнови страницу", "f5")]
	[InlineData("пролистай вниз", "pagedown")]
	[InlineData("смени раскладку", "win+space")]
	[InlineData("найди на странице", "ctrl+f")]
	[InlineData("copy", "ctrl+c", "en")]
	[InlineData("paste it", "ctrl+v", "en")]
	[InlineData("select all", "ctrl+a", "en")]
	public void KeysFromTheAllowedList(string text, string combo, string language = "ru")
	{
		AssistantIntent intent = P(text, language);
		Assert.Equal(IntentKind.Hotkey, intent.Kind);
		Assert.Equal(combo, intent.Text);
		Assert.True(DesktopControl.IsAllowed(intent.Text));
	}

	[Theory]
	[InlineData("сверни окно", "minimize", "")]
	[InlineData("сверни", "minimize", "")]
	[InlineData("разверни окно на весь экран", "maximize", "")]
	[InlineData("закрой это окно", "close", "")]
	[InlineData("сверни телеграм", "minimize", "телеграм")]
	[InlineData("убери дискорд", "minimize", "дискорд")]
	public void WindowCommands(string text, string action, string app)
	{
		AssistantIntent intent = P(text);
		Assert.Equal(IntentKind.Window, intent.Kind);
		Assert.Equal(action, intent.Text);
		Assert.Equal(app, intent.Query);
	}

	[Theory]
	[InlineData("сделай скриншот", "", "")]
	[InlineData("скрин", "", "")]
	[InlineData("заскринь", "", "")]
	[InlineData("сделай скриншот и скопируй", "copy", "")]
	[InlineData("сделай скрин и скопируй его", "copy", "")]
	[InlineData("заскринь и скопируй", "copy", "")]
	[InlineData("скриншот в буфер", "copy", "")]
	[InlineData("скопируй скрин", "copy-last", "")]
	[InlineData("скопируй скриншот", "copy-last", "")]
	[InlineData("скопируй его", "copy-it", "")]
	[InlineData("отправь скрин в телеграм", "send", "телеграм")]
	[InlineData("скинь скриншот в ватсап", "send", "ватсап")]
	[InlineData("сделай скриншот и отправь в телегу", "send-new", "телегу")]
	[InlineData("скриншот области", "area", "")]
	[InlineData("take a screenshot and copy it", "copy", "", "en")]
	public void ScreenshotChains(string text, string mode, string app, string language = "ru")
	{
		AssistantIntent intent = P(text, language);
		Assert.Equal(IntentKind.Screenshot, intent.Kind);
		Assert.Equal(mode, intent.Text);
		Assert.Equal(app, intent.Query);
	}

	[Fact]
	public void ChainsRunInOrder()
	{
		AssistantIntent intent = P("открой телеграм и вставь");
		Assert.Equal(IntentKind.Multi, intent.Kind);
		Assert.Equal(new[] { IntentKind.OpenApp, IntentKind.Hotkey }, intent.Parts.Select(p => p.Kind));
		Assert.Equal("телеграм", intent.Parts[0].Text);
		Assert.Equal("ctrl+v", intent.Parts[1].Text);
		AssistantIntent intent2 = P("открой телегу подожди и вставь");
		Assert.Equal(new[] { IntentKind.OpenApp, IntentKind.Wait, IntentKind.Hotkey }, intent2.Parts.Select(p => p.Kind));
		Assert.Equal(new[] { "ctrl+a", "ctrl+c" }, P("выдели всё и скопируй").Parts.Select(p => p.Text));
		Assert.Equal(new[] { IntentKind.CloseApp, IntentKind.OpenApp }, P("закрой хром и открой стим").Parts.Select(p => p.Kind));
		Assert.Equal(new[] { IntentKind.Hotkey, IntentKind.FocusApp, IntentKind.Hotkey }, P("скопируй потом переключись на телеграм и вставь").Parts.Select(p => p.Kind));
	}

	[Fact]
	public void StopInsideAChainNeverClosesMoku()
	{
		AssistantIntent intent = P("стоп и открой телеграм");
		Assert.Equal(IntentKind.Multi, intent.Kind);
		Assert.Equal(IntentKind.Stop, intent.Parts[0].Kind);
		Assert.Equal(-1, intent.Parts[0].Number);
	}

	[Theory]
	[InlineData("подожди")]
	[InlineData("подожди секунду")]
	public void WaitAloneIsNoCommand(string text)
	{
		Assert.NotEqual(IntentKind.Wait, P(text).Kind);
		Assert.NotEqual(IntentKind.Multi, P(text).Kind);
	}

	[Theory]
	[InlineData("включи музыку в спотифае", "spotify", "")]
	[InlineData("поставь музыку в яндекс музыке", "yandexmusic", "")]
	[InlineData("включи трек в яндекс музыке", "yandexmusic", "")]
	[InlineData("включи спотифай", "spotify", "")]
	[InlineData("вруби яндекс музыку", "yandexmusic", "")]
	[InlineData("включи кино группа крови в спотифай", "spotify", "кино группа крови")]
	[InlineData("включи в лесу родилась елочка в яндекс музыке", "yandexmusic", "в лесу родилась елочка")]
	[InlineData("найди на ютубе котиков", "youtube", "котиков")]
	[InlineData("play despacito on spotify", "spotify", "despacito", "en")]
	public void PlayInAnApp(string text, string id, string query, string language = "ru")
	{
		AssistantIntent intent = P(text, language);
		Assert.Equal(IntentKind.PlayInApp, intent.Kind);
		Assert.Equal(id, AppCatalog.Find(intent.Text)?.Id);
		Assert.Equal(query, intent.Query);
	}

	[Fact]
	public void SearchStillSearches()
	{
		AssistantIntent intent = P("найди в интернете рецепт борща");
		Assert.Equal(IntentKind.Search, intent.Kind);
		Assert.Equal("рецепт борща", intent.Text);
		Assert.Equal(IntentKind.OpenApp, P("открой спотифай").Kind);
	}

	[Theory]
	[InlineData("перерыв")]
	[InlineData("сделаем перерыв")]
	[InlineData("отдохнём")]
	[InlineData("давай отдохнём")]
	[InlineData("передохнём")]
	[InlineData("кофе-брейк")]
	[InlineData("залипнем")]
	[InlineData("чилл")]
	[InlineData("пора отдохнуть")]
	public void ARestOpensSomethingToWatch(string text)
	{
		AssistantIntent intent = P(text);
		Assert.Equal(IntentKind.BreakStart, intent.Kind);
		Assert.Equal("watch", intent.Text);
	}

	[Fact]
	public void TimedBreaksStayTimers()
	{
		AssistantIntent intent = P("перерыв на десять минут");
		Assert.Equal(IntentKind.BreakStart, intent.Kind);
		Assert.Equal("", intent.Text);
		Assert.Equal(TimeSpan.FromMinutes(10), intent.Duration);
		Assert.Equal("", P("поставь перерыв").Text);
	}

	[Theory]
	[InlineData("хочу что-нибудь посмотреть", "video")]
	[InlineData("чё-нить посмотреть", "video")]
	[InlineData("включи видос", "video")]
	[InlineData("давай ютуб", "video")]
	[InlineData("скучно, включи что-нибудь", "video")]
	[InlineData("видосик бы", "video")]
	[InlineData("киношку бы", "movie")]
	[InlineData("посмотрим фильм", "movie")]
	[InlineData("что посмотреть", "movie")]
	[InlineData("чё посмотреть", "movie")]
	[InlineData("давай посмотрим киношку", "movie")]
	public void WantsToWatch(string text, string what)
	{
		AssistantIntent intent = P(text);
		Assert.Equal(IntentKind.WantWatch, intent.Kind);
		Assert.Equal(what, intent.Text);
	}

	[Theory]
	[InlineData("хочу музыку")]
	[InlineData("включи что-нибудь послушать")]
	[InlineData("скучно, давай музыку")]
	[InlineData("музыку бы")]
	[InlineData("чё-нить для настроения")]
	[InlineData("давай музыку")]
	[InlineData("хочу послушать")]
	[InlineData("что послушать")]
	public void WantsToListen(string text)
	{
		Assert.Equal(IntentKind.WantMusic, P(text).Kind);
	}

	[Theory]
	[InlineData("выключай шарманку")]
	[InlineData("вырубай шарманку")]
	[InlineData("закрой всё")]
	[InlineData("закрывай всё")]
	[InlineData("закрой все программы")]
	public void CloseEverything(string text)
	{
		Assert.Equal(IntentKind.CloseAll, P(text).Kind);
	}

	[Theory]
	[InlineData("закругляемся, спать пора", IntentKind.WindDown)]
	[InlineData("всё, закругляемся", IntentKind.WindDown)]
	[InlineData("закругляемся", IntentKind.WindDown)]
	[InlineData("закругляемся, спать", IntentKind.WindDown)]
	[InlineData("не выключай", IntentKind.ShutdownAbort)]
	[InlineData("отмена выключения", IntentKind.ShutdownAbort)]
	[InlineData("отмени выключение", IntentKind.ShutdownAbort)]
	[InlineData("перезапусти проводник", IntentKind.RestartShell)]
	[InlineData("какие программы открыты", IntentKind.ListApps)]
	public void WindDownAndShell(string text, IntentKind kind)
	{
		Assert.Equal(kind, P(text).Kind);
	}

	[Fact]
	public void NothingEverShutsDownWithoutAQuestion()
	{
		Assert.NotEqual(IntentKind.WindDown, P("спать пора").Kind);
		foreach (string text in new[] { "выключи компьютер", "закругляемся", "спать пора", "выключай всё", "выключи всё" })
		{
			Assert.NotEqual(IntentKind.Shutdown, P(text).Kind);
		}
	}

	[Theory]
	[InlineData("телега", "telegram")]
	[InlineData("тг", "telegram")]
	[InlineData("телеграмм", "telegram")]
	[InlineData("телеге", "telegram")]
	[InlineData("Telegram", "telegram")]
	[InlineData("дс", "discord")]
	[InlineData("дискорде", "discord")]
	[InlineData("стим", "steam")]
	[InlineData("хром", "chrome")]
	[InlineData("хроме", "chrome")]
	[InlineData("Google Chrome", "chrome")]
	[InlineData("яндекс", "yandexbrowser")]
	[InlineData("яндекс браузере", "yandexbrowser")]
	[InlineData("яндекс музыку", "yandexmusic")]
	[InlineData("ватсап", "whatsapp")]
	[InlineData("вацап", "whatsapp")]
	[InlineData("ютубчик", "youtube")]
	[InlineData("спотифае", "spotify")]
	[InlineData("вк", "vk")]
	[InlineData("вк музыка", "vkmusic")]
	[InlineData("опера gx", "operagx")]
	[InlineData("опера", "opera")]
	[InlineData("фаерфокс", "firefox")]
	[InlineData("эпик геймс", "epic")]
	[InlineData("батл нет", "battlenet")]
	[InlineData("ориджин", "ea")]
	[InlineData("юбисофт", "ubisoft")]
	[InlineData("блокнот", "notepad")]
	[InlineData("калькулятор", "calculator")]
	[InlineData("параметры", "settings")]
	[InlineData("диспетчер задач", "taskmgr")]
	[InlineData("ворд", "word")]
	[InlineData("экселе", "excel")]
	[InlineData("пауэрпоинт", "powerpoint")]
	[InlineData("фотошоп", "photoshop")]
	[InlineData("паинт", "paint")]
	[InlineData("кубит", "qbittorrent")]
	[InlineData("винрар", "winrar")]
	[InlineData("7-zip", "7zip")]
	[InlineData("зум", "zoom")]
	[InlineData("скайп", "skype")]
	[InlineData("тимс", "teams")]
	[InlineData("влц", "vlc")]
	[InlineData("аимп", "aimp")]
	[InlineData("кс", "cs2")]
	[InlineData("доту", "dota")]
	[InlineData("приложение телеграм", "telegram")]
	public void CatalogAliases(string spoken, string id)
	{
		Assert.Equal(id, AppCatalog.Find(spoken)?.Id);
	}

	[Fact]
	public void CatalogIsBigAndConsistent()
	{
		Assert.True(AppCatalog.All.Count >= 100, $"only {AppCatalog.All.Count} apps");
		Assert.Equal(AppCatalog.All.Count, AppCatalog.All.Select(a => a.Id).Distinct().Count());
		foreach (CatalogApp app in AppCatalog.All)
		{
			Assert.True(app.Aliases.Length > 0, app.Id);
			Assert.True(app.Is(AppTraits.Site) ? app.Web != null : (app.Processes.Length > 0 || app.Launch != null || app.Id == "browser"), app.Id);
		}
		Assert.Equal(2, AppCatalog.Candidates("торрент").Count);
		Assert.Equal(2, AppCatalog.Candidates("архиватор").Count);
		Assert.Null(AppCatalog.FindBare("тг"));
		Assert.Null(AppCatalog.FindBare("камера"));
		Assert.Equal("telegram", AppCatalog.FindBare("телега")?.Id);
		Assert.Equal("телег", AppCatalog.Stem("телегу"));
		Assert.Equal("chrome", AppCatalog.Stem("chrome"));
		Assert.Contains("телеграм", IntentParser.Vocabulary());
		Assert.Contains("дискорд", IntentParser.Vocabulary());
	}

	[Theory]
	[InlineData("ChromeHTML", "chrome")]
	[InlineData("MSEdgeHTM", "edge")]
	[InlineData("FirefoxURL-308046B0AF4A39CB", "firefox")]
	[InlineData("YandexHTML", "yandexbrowser")]
	[InlineData("OperaGXStable", "operagx")]
	[InlineData("OperaStable", "opera")]
	public void DefaultBrowserFromProgId(string progId, string id)
	{
		Assert.Equal(id, AppCatalog.BrowserForProgId(progId)?.Id);
	}

	[Fact]
	public void LabelsAndMediaSessionsMatchTheRightApp()
	{
		Assert.True(AppFinder.LabelFits(AppCatalog.ById("photoshop")!, "Adobe Photoshop 2025"));
		Assert.False(AppFinder.LabelFits(AppCatalog.ById("yandexbrowser")!, "Яндекс Музыка"));
		Assert.True(AppFinder.LabelFits(AppCatalog.ById("telegram")!, "Telegram"));
		Assert.True(MediaKeys.Matches(AppCatalog.ById("spotify")!, "Spotify.exe"));
		Assert.Equal("spotify", MediaKeys.AppOfSession("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify")?.Id);
		Assert.Null(MediaKeys.AppOfSession("chrome.exe"));
		Assert.Equal("https://www.youtube.com", AppFinder.Find("ютубчик", Array.Empty<(string, string)>())!.Value.Target);
	}

	[Theory]
	[InlineData("Ctrl + C", "ctrl+c")]
	[InlineData("control+v", "ctrl+v")]
	[InlineData("shift+ctrl+tab", "ctrl+shift+tab")]
	[InlineData("Win+Shift+S", "win+shift+s")]
	[InlineData("Escape", "esc")]
	[InlineData("ctrl++", "ctrl+plus")]
	public void KeyNamesAreCanonical(string spoken, string canonical)
	{
		Assert.Equal(canonical, DesktopControl.Canonical(spoken));
		Assert.True(DesktopControl.IsAllowed(spoken));
	}

	[Theory]
	[InlineData("alt+f4")]
	[InlineData("delete")]
	[InlineData("ctrl+alt+delete")]
	[InlineData("win+l")]
	[InlineData("shift+delete")]
	[InlineData("ctrl+shift+esc")]
	public void DangerousKeysAreRefused(string combo)
	{
		Assert.False(DesktopControl.IsAllowed(combo));
		Assert.Null(AssistantTools.ToIntent("press_keys", new JsonObject { ["keys"] = combo }, Noon));
	}

	[Fact]
	public void EveryAllowedKeyIsAlreadyCanonical()
	{
		foreach (string key in DesktopControl.KeyNames)
		{
			Assert.Equal(key, DesktopControl.Canonical(key));
		}
		Assert.False(DesktopControl.IsProtected("Telegram"));
		Assert.True(DesktopControl.IsProtected("explorer"));
		Assert.True(DesktopControl.IsProtected("csrss"));
	}

	[Fact]
	public void NewToolsBecomeIntents()
	{
		AssistantIntent? close = AssistantTools.ToIntent("close_app", new JsonObject { ["name"] = "Telegram", ["force"] = true }, Noon);
		Assert.Equal(IntentKind.CloseApp, close!.Kind);
		Assert.Equal(1, close.Number);
		Assert.Null(AssistantTools.ToIntent("close_app", new JsonObject { ["name"] = "Telegram" }, Noon)!.Number);
		Assert.Equal(IntentKind.FocusApp, AssistantTools.ToIntent("focus_app", new JsonObject { ["name"] = "discord" }, Noon)!.Kind);
		AssistantIntent? stop = AssistantTools.ToIntent("media", new JsonObject { ["action"] = "stop" }, Noon);
		Assert.Equal(IntentKind.Stop, stop!.Kind);
		Assert.Equal(-1, stop.Number);
		Assert.Equal(IntentKind.Pause, AssistantTools.ToIntent("media", new JsonObject { ["action"] = "pause" }, Noon)!.Kind);
		Assert.Equal("ctrl+c", AssistantTools.ToIntent("press_keys", new JsonObject { ["keys"] = "Ctrl+C" }, Noon)!.Text);
		Assert.Equal("ctrl+v", AssistantTools.ToIntent("clipboard", new JsonObject { ["action"] = "paste" }, Noon)!.Text);
		AssistantIntent? window = AssistantTools.ToIntent("window", new JsonObject { ["action"] = "minimize", ["app"] = "telegram" }, Noon);
		Assert.Equal(IntentKind.Window, window!.Kind);
		Assert.Equal("telegram", window.Query);
		Assert.Equal("win+d", AssistantTools.ToIntent("window", new JsonObject { ["action"] = "show_desktop" }, Noon)!.Text);
		AssistantIntent? shot = AssistantTools.ToIntent("screenshot", new JsonObject { ["send_to"] = "telegram" }, Noon);
		Assert.Equal("send-new", shot!.Text);
		Assert.Equal("telegram", shot.Query);
		Assert.Equal("copy", AssistantTools.ToIntent("screenshot", new JsonObject { ["copy"] = true }, Noon)!.Text);
		Assert.Equal("", AssistantTools.ToIntent("screenshot", new JsonObject(), Noon)!.Text);
		Assert.Equal(2500, AssistantTools.ToIntent("wait", new JsonObject { ["seconds"] = 2.5 }, Noon)!.Number);
		Assert.Equal(5000, AssistantTools.ToIntent("wait", new JsonObject { ["seconds"] = 60 }, Noon)!.Number);
		Assert.Equal(IntentKind.ListApps, AssistantTools.ToIntent("list_open_apps", new JsonObject(), Noon)!.Kind);
		AssistantIntent? play = AssistantTools.ToIntent("play_in_app", new JsonObject { ["app"] = "spotify", ["query"] = "Кино" }, Noon);
		Assert.Equal(IntentKind.PlayInApp, play!.Kind);
		Assert.Equal("Кино", play.Query);
		Assert.Null(AssistantTools.ToIntent("close_app", new JsonObject(), Noon));
		var names = AssistantTools.Functions(withSearch: false).Select(f => f["name"]!.GetValue<string>()).ToArray();
		foreach (string name in new[] { "open_app", "close_app", "focus_app", "play_in_app", "press_keys", "clipboard", "window", "list_open_apps", "wait", "screenshot", "media" })
		{
			Assert.Contains(name, names);
		}
	}

	[Fact]
	public void TheGuideTeachesChaining()
	{
		Assert.Contains("по одному", AssistantTools.Guide(russian: true));
		Assert.Contains("one at a time", AssistantTools.Guide(russian: false));
		Assert.True(AssistantTools.Guide(russian: true).Length < 1200);
	}

	[Fact]
	public void MusicAppNamesTakeTheAccusative()
	{
		Assert.Equal("Яндекс Музыку", AppCatalog.Accusative("Яндекс Музыка"));
		Assert.Equal("VK Музыку", AppCatalog.Accusative("VK Музыка"));
		Assert.Equal("Spotify", AppCatalog.Accusative("Spotify"));
		Assert.Equal("notepad", AppCatalog.Find("notepad")?.Id);
		Assert.Equal("notepadpp", AppCatalog.Find("нотпад плюс плюс")?.Id);
	}
}

/// <summary>Moku's yes/no questions: the shutdown, «Открою Яндекс Музыку?», «Открыть YouTube в Chrome?».</summary>
public sealed class PendingConfirmTests : IDisposable
{
	public PendingConfirmTests()
	{
		PendingConfirm.Clear();
	}

	public void Dispose()
	{
		PendingConfirm.Clear();
		PendingConfirm.Installed = AppFinder.Installed;
	}

	[Theory]
	[InlineData("да")]
	[InlineData("Да!")]
	[InlineData("ага")]
	[InlineData("угу")]
	[InlineData("ну да")]
	[InlineData("да-да")]
	[InlineData("да да да")]
	[InlineData("еп")]
	[InlineData("ес")]
	[InlineData("yes")]
	[InlineData("ок")]
	[InlineData("окей")]
	[InlineData("давай")]
	[InlineData("давай-давай")]
	[InlineData("делай")]
	[InlineData("газ")]
	[InlineData("го")]
	[InlineData("погнали")]
	[InlineData("поехали")]
	[InlineData("валяй")]
	[InlineData("жги")]
	[InlineData("конечно")]
	[InlineData("естественно")]
	[InlineData("разумеется")]
	[InlineData("можно")]
	[InlineData("хочу")]
	[InlineData("включай")]
	[InlineData("открывай")]
	[InlineData("врубай")]
	[InlineData("выключай")]
	[InlineData("а то")]
	[InlineData("ещё бы")]
	[InlineData("ну давай")]
	[InlineData("давай уже")]
	[InlineData("Моку, да")]
	[InlineData("да, конечно, давай")]
	[InlineData("почему бы и нет")]
	[InlineData("не против")]
	public void YesWords(string text)
	{
		Assert.Equal(PendingConfirm.Answer.Yes, PendingConfirm.Classify(text, out _));
	}

	[Theory]
	[InlineData("нет")]
	[InlineData("неа")]
	[InlineData("не")]
	[InlineData("не надо")]
	[InlineData("не хочу")]
	[InlineData("отмена")]
	[InlineData("отбой")]
	[InlineData("стоп")]
	[InlineData("потом")]
	[InlineData("позже")]
	[InlineData("не сейчас")]
	[InlineData("забей")]
	[InlineData("проехали")]
	[InlineData("ну нафиг")]
	[InlineData("нет, спасибо")]
	[InlineData("да нет")]
	[InlineData("не выключай")]
	[InlineData("no")]
	public void NoWords(string text)
	{
		Assert.Equal(PendingConfirm.Answer.No, PendingConfirm.Classify(text, out _));
	}

	[Theory]
	[InlineData("какая погода")]
	[InlineData("да, кстати, какая погода завтра")]
	[InlineData("сделай громче")]
	[InlineData("расскажи анекдот про программистов и котов")]
	public void OtherPhrasesAreNeither(string text)
	{
		Assert.Equal(PendingConfirm.Answer.Other, PendingConfirm.Classify(text, out _));
	}

	[Fact]
	public void YesRunsTheShutdown()
	{
		PendingConfirm.Ask(new AssistantIntent(IntentKind.Shutdown), "Выключаем компьютер?", 100);
		Assert.True(PendingConfirm.IsPending(105));
		Assert.True(PendingConfirm.TryResolve("да, выключай", 105, out AssistantIntent? run, out string reply));
		Assert.Equal(IntentKind.Shutdown, run!.Kind);
		Assert.Equal("", reply);
		Assert.False(PendingConfirm.TryResolve("да", 106, out _, out _));
	}

	[Fact]
	public void NoKeepsThePcOn()
	{
		PendingConfirm.Ask(new AssistantIntent(IntentKind.Shutdown), "Выключаем компьютер?", 100);
		Assert.True(PendingConfirm.TryResolve("нет", 103, out AssistantIntent? run, out string reply));
		Assert.Null(run);
		Assert.Equal("Ок, не выключаю.", reply);
	}

	[Fact]
	public void TheQuestionExpires()
	{
		PendingConfirm.Ask(new AssistantIntent(IntentKind.Shutdown), "Выключаем компьютер?", 100);
		Assert.False(PendingConfirm.TryResolve("да", 121, out AssistantIntent? run, out _));
		Assert.Null(run);
		PendingConfirm.Ask(new AssistantIntent(IntentKind.Shutdown), "Выключаем компьютер?", 200, ttlSeconds: 5);
		Assert.False(PendingConfirm.TryResolve("да", 206, out _, out _));
	}

	[Fact]
	public void AnUnrelatedPhraseDropsTheQuestion()
	{
		PendingConfirm.Ask(new AssistantIntent(IntentKind.Shutdown), "Выключаем компьютер?", 100);
		Assert.False(PendingConfirm.TryResolve("какая погода", 102, out AssistantIntent? run, out _));
		Assert.Null(run);
		Assert.False(PendingConfirm.IsPending(103));
		Assert.False(PendingConfirm.TryResolve("да", 103, out _, out _));
	}

	[Fact]
	public void CancelInTheGraceWindowStopsTheShutdown()
	{
		PendingConfirm.Grace(new AssistantIntent(IntentKind.ShutdownAbort), 100, 20);
		Assert.False(PendingConfirm.TryResolve("какая погода", 101, out _, out _));
		Assert.True(PendingConfirm.TryResolve("отмена", 105, out AssistantIntent? run, out _));
		Assert.Equal(IntentKind.ShutdownAbort, run!.Kind);
		PendingConfirm.Grace(new AssistantIntent(IntentKind.ShutdownAbort), 200, 20);
		Assert.False(PendingConfirm.TryResolve("отмена", 230, out _, out _));
	}

	[Fact]
	public void MusicOfferTakesAPreferredInstalledPlayer()
	{
		PendingConfirm.Installed = (CatalogApp a) => a.Id == "spotify";
		PendingConfirm.Ask(new AssistantIntent(IntentKind.PlayInApp, null, null, null, "yandexmusic"), "Открою Яндекс Музыку?", 0);
		Assert.True(PendingConfirm.TryResolve("да, только Spotify", 2, out AssistantIntent? run, out _));
		Assert.Equal(IntentKind.PlayInApp, run!.Kind);
		Assert.Equal("spotify", run.Text);
		PendingConfirm.Installed = (CatalogApp a) => false;
		PendingConfirm.Ask(new AssistantIntent(IntentKind.PlayInApp, null, null, null, "yandexmusic"), "Открою Яндекс Музыку?", 10);
		Assert.True(PendingConfirm.TryResolve("давай лучше спотифай", 12, out AssistantIntent? run2, out _));
		Assert.Equal("yandexmusic", run2!.Text);
		PendingConfirm.Ask(new AssistantIntent(IntentKind.PlayInApp, null, null, null, "yandexmusic"), "Открою Яндекс Музыку?", 20);
		Assert.True(PendingConfirm.TryResolve("не хочу", 22, out AssistantIntent? run3, out string reply));
		Assert.Null(run3);
		Assert.Equal("Ладно, в другой раз.", reply);
	}

	[Fact]
	public void WatchOfferTakesAnotherBrowserOrSite()
	{
		PendingConfirm.Installed = (CatalogApp a) => true;
		PendingConfirm.Ask(new AssistantIntent(IntentKind.OpenApp, null, null, null, "youtube") { Query = "chrome" }, "Открыть YouTube в Chrome?", 0);
		Assert.True(PendingConfirm.TryResolve("давай, только в фаерфоксе", 1, out AssistantIntent? run, out _));
		Assert.Equal("youtube", run!.Text);
		Assert.Equal("firefox", run.Query);
		PendingConfirm.Ask(new AssistantIntent(IntentKind.OpenApp, null, null, null, "youtube") { Query = "chrome" }, "Открыть YouTube в Chrome?", 10);
		Assert.True(PendingConfirm.TryResolve("ага, лучше кинопоиск", 11, out AssistantIntent? run2, out _));
		Assert.Equal("kinopoisk", run2!.Text);
		PendingConfirm.Ask(new AssistantIntent(IntentKind.OpenApp, null, null, null, "youtube"), "Open YouTube in Chrome?", 20);
		Assert.True(PendingConfirm.TryResolve("nope", 21, out _, out string reply));
		Assert.Equal("OK, maybe later.", reply);
	}
}
