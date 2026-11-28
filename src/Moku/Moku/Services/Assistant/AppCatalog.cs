using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Moku.Services.Assistant;

[Flags]
internal enum AppTraits
{
	None = 0,
	Browser = 1,
	/// <summary>A player: «включи &lt;app&gt;» starts it and presses play.</summary>
	Music = 2,
	/// <summary>Closing its window leaves it running in the tray.</summary>
	Tray = 4,
	/// <summary>A website only, opened in the browser.</summary>
	Site = 8,
	/// <summary>Part of Windows: always there, started by its command.</summary>
	System = 16,
	/// <summary>A common word («камера», «настройки»): never opened by the bare name alone.</summary>
	NoBare = 32,
	Game = 64,
	Video = 128
}

/// <summary>
/// One well-known app: how people call it (Russian, English, slang), which processes are it, and the ways to
/// start it, tried in order by <see cref="AppFinder"/>: launcher slot, Windows command, exe paths or App Paths,
/// the Store app (AUMID), a Start-menu or Apps-folder name, a registered URL scheme, the uninstall record and,
/// last, the website.
/// </summary>
internal sealed class CatalogApp
{
	public required string Id { get; init; }

	public required string Name { get; init; }

	public required string NameRu { get; init; }

	public required string[] Aliases { get; init; }

	public AppTraits Traits { get; init; }

	/// <summary>Image names without .exe, for focusing and closing.</summary>
	public string[] Processes { get; init; } = Array.Empty<string>();

	/// <summary>The process path must contain this (or, with a leading «!», must not): Opera GX vs Opera, Tor's Firefox.</summary>
	public string? PathHint { get; init; }

	/// <summary>Start-menu / Apps-folder names; a trailing «*» also accepts longer names («Adobe Photoshop 2025»).</summary>
	public string[] Labels { get; init; } = Array.Empty<string>();

	/// <summary>Full paths with %VARIABLES% (one «*» folder allowed) or bare exe names looked up in App Paths.</summary>
	public string[] Exes { get; init; } = Array.Empty<string>();

	public string? Aumid { get; init; }

	/// <summary>A command or URI that starts it (calc.exe, ms-settings:, steam://open/main).</summary>
	public string? Launch { get; init; }

	/// <summary>The URL scheme <see cref="Launch"/> needs registered; null for Windows' own commands.</summary>
	public string? Protocol { get; init; }

	public string? Web { get; init; }

	/// <summary>A search page with {q}: where «включи X в …» can honestly take the user.</summary>
	public string? WebSearch { get; init; }

	/// <summary>The same inside the installed app (spotify:search:{q}).</summary>
	public string? AppSearch { get; init; }

	/// <summary>Pieces of its media-session id (besides its process names).</summary>
	public string[] MediaIds { get; init; } = Array.Empty<string>();

	/// <summary>Words in a browser window title that mean this site's tab is in front.</summary>
	public string[] Titles { get; init; } = Array.Empty<string>();

	/// <summary>A URI that quits it for real (steam://exit), used instead of closing the window.</summary>
	public string? Exit { get; init; }

	public bool Is(AppTraits trait)
	{
		return (Traits & trait) != 0;
	}

	public bool PlaysMedia => Is(AppTraits.Music) || Is(AppTraits.Video) || AppSearch != null || (WebSearch != null && Is(AppTraits.Site));

	public string Label(bool russian)
	{
		return russian ? NameRu : Name;
	}

	public override string ToString()
	{
		return Id;
	}
}

/// <summary>
/// The app arsenal: about a hundred apps and sites people ask for by voice, with their colloquial names
/// («телега», «дс», «стим», «хром», «ютубчик»). Matching is by normalised words with Russian case endings
/// dropped, so «в телеге», «телегу» and «телеграме» find the same app. No I/O here: the parser uses it.
/// </summary>
internal static class AppCatalog
{
	private const AppTraits Browser = AppTraits.Browser;

	private const AppTraits Music = AppTraits.Music;

	private const AppTraits Tray = AppTraits.Tray;

	private const AppTraits Site = AppTraits.Site;

	private const AppTraits Sys = AppTraits.System;

	private const AppTraits NoBare = AppTraits.NoBare;

	private const AppTraits Game = AppTraits.Game;

	private const AppTraits Video = AppTraits.Video;

	private static readonly string[] Prefixes = new string[] { "приложение ", "приложения ", "программу ", "программа ", "программы ", "игру ", "игра ", "сайт ", "мне ", "the ", "app " };

	private static readonly string[] Endings = new string[]
	{
		"ами", "ями", "ого", "его", "ому", "ему", "ах", "ях", "ом", "ем", "ой", "ей", "ую", "юю", "ая", "яя", "ые", "ие", "ый", "ий",
		"а", "я", "у", "ю", "е", "и", "ы", "о", "ь", "й"
	};

	private static CatalogApp A(string id, string name, string nameRu, string aliases, AppTraits traits = AppTraits.None, string proc = "", string labels = "", string exes = "", string? aumid = null, string? launch = null, string? protocol = null, string? web = null, string? webSearch = null, string? appSearch = null, string media = "", string titles = "", string? exit = null, string? pathHint = null)
	{
		return new CatalogApp
		{
			Id = id,
			Name = name,
			NameRu = nameRu,
			Aliases = Split(aliases),
			Traits = traits,
			Processes = Split(proc),
			Labels = Split(labels),
			Exes = Split(exes),
			Aumid = aumid,
			Launch = launch,
			Protocol = protocol,
			Web = web,
			WebSearch = webSearch,
			AppSearch = appSearch,
			MediaIds = Split(media),
			Titles = Split(titles),
			Exit = exit,
			PathHint = pathHint
		};
	}

	private static string[] Split(string list)
	{
		return list.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
	}

	public static readonly IReadOnlyList<CatalogApp> All = new CatalogApp[]
	{
		// Messengers and calls.
		A("telegram", "Telegram", "Телеграм", "телеграм|телеграмм|телеграмчик|телега|тележка|тг|тэгэ|тэ гэ|теле грам|теле грамм|telegram|telegram desktop|tg|аюграм|ayugram", Tray, proc: "Telegram|AyuGram|Kotatogram|64Gram", labels: "Telegram|Telegram Desktop|AyuGram Desktop", exes: @"%APPDATA%\Telegram Desktop\Telegram.exe|%LOCALAPPDATA%\Telegram Desktop\Telegram.exe|%ProgramFiles%\Telegram Desktop\Telegram.exe|%APPDATA%\AyuGram Desktop\AyuGram.exe", aumid: "TelegramMessengerLLP.TelegramDesktop_t4vj0pshhgkwm!Telegram.TelegramDesktop.Store", web: "https://web.telegram.org", titles: "Telegram"),
		A("whatsapp", "WhatsApp", "Ватсап", "ватсап|вотсап|вацап|вацапп|ватсапп|вотсапп|воцап|вотс ап|ватс ап|ватсапчик|whatsapp|whats app", Tray, proc: "WhatsApp|WhatsApp.Root", labels: "WhatsApp", aumid: "5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App", launch: "whatsapp://", protocol: "whatsapp", web: "https://web.whatsapp.com", titles: "WhatsApp"),
		A("discord", "Discord", "Дискорд", "дискорд|дискорт|дискордик|дискорда|дс|дэ эс|discord", Tray, proc: "Discord|DiscordPTB|DiscordCanary", labels: "Discord|Discord PTB|Discord Canary", launch: "discord://", protocol: "discord", web: "https://discord.com/app", titles: "Discord"),
		A("viber", "Viber", "Вайбер", "вайбер|вибер|viber", Tray, proc: "Viber", labels: "Viber", exes: @"%LOCALAPPDATA%\Viber\Viber.exe", launch: "viber://", protocol: "viber"),
		A("skype", "Skype", "Скайп", "скайп|skype", Tray, proc: "Skype", labels: "Skype", exes: @"%ProgramFiles(x86)%\Microsoft\Skype for Desktop\Skype.exe", aumid: "Microsoft.SkypeApp_kzf8qxf38zg5c!App", launch: "skype:", protocol: "skype"),
		A("teams", "Microsoft Teams", "Teams", "тимс|тимз|теамс|майкрософт тимс|мс тимс|teams|microsoft teams|ms teams", Tray, proc: "ms-teams|Teams", labels: "Microsoft Teams|Teams", exes: "ms-teams.exe", aumid: "MSTeams_8wekyb3d8bbwe!MSTeams", launch: "msteams:", protocol: "msteams"),
		A("zoom", "Zoom", "Зум", "зум|зоом|zoom|zoom workplace", Tray, proc: "Zoom", labels: "Zoom|Zoom Workplace", exes: @"%APPDATA%\Zoom\bin\Zoom.exe|%ProgramFiles%\Zoom\bin\Zoom.exe", launch: "zoommtg://", protocol: "zoommtg"),
		A("slack", "Slack", "Slack", "слак|слэк|slack", Tray, proc: "slack", labels: "Slack", exes: @"%LOCALAPPDATA%\slack\slack.exe", aumid: "91750D7E.Slack_8she8kybcnzg4!Slack"),
		A("outlook", "Outlook", "Outlook", "аутлук|outlook|почта аутлук", AppTraits.None, proc: "olk|OUTLOOK", labels: "Outlook|Outlook (new)|Outlook (classic)", exes: "olk.exe|outlook.exe", aumid: "Microsoft.OutlookForWindows_8wekyb3d8bbwe!Microsoft.OutlookforWindows"),
		// Browsers.
		A("browser", "Browser", "Браузер", "браузер|интернет|browser|web browser", Browser),
		A("chrome", "Google Chrome", "Хром", "хром|гугл хром|хромчик|chrome|google chrome", Browser, proc: "chrome", labels: "Google Chrome", exes: @"%ProgramFiles%\Google\Chrome\Application\chrome.exe|%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe|%LOCALAPPDATA%\Google\Chrome\Application\chrome.exe|chrome.exe", media: "chrome"),
		A("edge", "Microsoft Edge", "Edge", "эдж|едж|эйдж|edge|microsoft edge|майкрософт эдж|майкрософт едж|мс эдж", Browser, proc: "msedge", labels: "Microsoft Edge", exes: @"msedge.exe|%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe", media: "msedge|microsoftedge"),
		A("firefox", "Firefox", "Firefox", "фаерфокс|файрфокс|фаер фокс|файр фокс|огнелис|мозилла|мозила|firefox|mozilla|mozilla firefox", Browser, proc: "firefox", pathHint: "!Tor Browser", labels: "Firefox|Mozilla Firefox|Firefox Nightly", exes: @"%ProgramFiles%\Mozilla Firefox\firefox.exe|%ProgramFiles(x86)%\Mozilla Firefox\firefox.exe|%ProgramFiles%\Firefox Nightly\firefox.exe|%LOCALAPPDATA%\Mozilla Firefox\firefox.exe", media: "firefox|308046B0AF4A39CB|6F193CCC56814779"),
		A("opera", "Opera", "Опера", "опера|opera|опера браузер", Browser, proc: "opera", pathHint: "!Opera GX", labels: "Opera Browser|Opera", exes: @"%LOCALAPPDATA%\Programs\Opera\launcher.exe|%LOCALAPPDATA%\Programs\Opera\opera.exe|%ProgramFiles%\Opera\launcher.exe", media: "opera"),
		A("operagx", "Opera GX", "Opera GX", "опера gx|опера джи икс|опера гх|опера гэ икс|опера джиикс|opera gx|оперу gx|опера гейминг", Browser, proc: "opera", pathHint: "Opera GX", labels: "Opera GX Browser|Opera GX", exes: @"%LOCALAPPDATA%\Programs\Opera GX\launcher.exe|%LOCALAPPDATA%\Programs\Opera GX\opera.exe", media: "opera"),
		A("yandexbrowser", "Yandex Browser", "Яндекс Браузер", "яндекс браузер|яндекс|браузер яндекс|я браузер|yandex|yandex browser", Browser, proc: "browser", pathHint: "Yandex", labels: "Yandex|Yandex Browser|Яндекс Браузер|Яндекс", exes: @"%LOCALAPPDATA%\Yandex\YandexBrowser\Application\browser.exe|%ProgramFiles%\Yandex\YandexBrowser\Application\browser.exe", web: "https://ya.ru", media: "yandex.browser|yandexbrowser"),
		A("brave", "Brave", "Brave", "брейв|брэйв|brave|brave browser", Browser, proc: "brave", labels: "Brave", exes: @"%ProgramFiles%\BraveSoftware\Brave-Browser\Application\brave.exe|%LOCALAPPDATA%\BraveSoftware\Brave-Browser\Application\brave.exe", media: "brave"),
		A("vivaldi", "Vivaldi", "Вивальди", "вивальди|vivaldi", Browser, proc: "vivaldi", labels: "Vivaldi", exes: @"%LOCALAPPDATA%\Vivaldi\Application\vivaldi.exe|%ProgramFiles%\Vivaldi\Application\vivaldi.exe", media: "vivaldi"),
		A("tor", "Tor Browser", "Tor Browser", "тор|тор браузер|торбраузер|tor|tor browser", Browser, proc: "firefox|tor", pathHint: "Tor Browser", labels: "Tor Browser"),
		// Music and video.
		A("spotify", "Spotify", "Спотифай", "спотифай|спотифи|спотик|споти|спотифайчик|spotify", Music, proc: "Spotify", labels: "Spotify", exes: @"%APPDATA%\Spotify\Spotify.exe", aumid: "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", launch: "spotify:", protocol: "spotify", web: "https://open.spotify.com", webSearch: "https://open.spotify.com/search/{q}", appSearch: "spotify:search:{q}", media: "spotify", titles: "Spotify"),
		A("yandexmusic", "Yandex Music", "Яндекс Музыка", "яндекс музыка|я музыка|ямузыка|музыка яндекс|яндекс мьюзик|yandex music|яндекс music", Music, proc: "Яндекс Музыка|YandexMusic|Yandex Music", labels: "Яндекс Музыка|Yandex Music", exes: @"%LOCALAPPDATA%\Programs\YandexMusic\Яндекс Музыка.exe|%LOCALAPPDATA%\Programs\YandexMusic\YandexMusic.exe", launch: "yandexmusic://", protocol: "yandexmusic", web: "https://music.yandex.ru", webSearch: "https://music.yandex.ru/search?text={q}", media: "yandex.music|yandexmusic|yandex music|ru.yandex.desktop.music|яндекс музыка", titles: "Яндекс Музыка|Яндекс.Музыка|Yandex Music"),
		A("vkmusic", "VK Music", "VK Музыка", "вк музыка|музыка вк|музыка вконтакте|вконтакте музыка|vk музыка|vk music|вк мьюзик|вкмузыка", Music, proc: "VK Music|VKMusic", labels: "VK Музыка|VK Music", web: "https://vk.com/audio", webSearch: "https://vk.com/audio?q={q}", media: "vk music|vkmusic", titles: "VK Музыка|Музыка"),
		A("youtube", "YouTube", "YouTube", "ютуб|ютюб|ютьюб|ютубчик|ютуп|ю туб|youtube|you tube", Site | Video, web: "https://www.youtube.com", webSearch: "https://www.youtube.com/results?search_query={q}", titles: "YouTube"),
		A("youtubemusic", "YouTube Music", "YouTube Music", "ютуб музыка|ютуб мьюзик|youtube music", Site | Music, web: "https://music.youtube.com", webSearch: "https://music.youtube.com/search?q={q}", titles: "YouTube Music"),
		A("soundcloud", "SoundCloud", "SoundCloud", "саундклауд|саунд клауд|саундклаут|soundcloud", Site | Music, web: "https://soundcloud.com", webSearch: "https://soundcloud.com/search?q={q}", titles: "SoundCloud"),
		A("applemusic", "Apple Music", "Apple Music", "эпл мьюзик|эппл мьюзик|апл мьюзик|apple music", Music, proc: "AppleMusic", labels: "Apple Music", aumid: "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App", media: "applemusic|appleinc"),
		A("aimp", "AIMP", "AIMP", "аимп|эймп|аймп|aimp", Music, proc: "AIMP", labels: "AIMP", exes: @"%ProgramFiles%\AIMP\AIMP.exe|%ProgramFiles(x86)%\AIMP\AIMP.exe", media: "aimp"),
		A("foobar", "foobar2000", "foobar2000", "фубар|фу бар|foobar|foobar2000", Music, proc: "foobar2000", labels: "foobar2000", exes: @"%ProgramFiles%\foobar2000\foobar2000.exe|%ProgramFiles(x86)%\foobar2000\foobar2000.exe", media: "foobar"),
		A("winamp", "Winamp", "Winamp", "винамп|winamp", Music, proc: "winamp", labels: "Winamp", exes: @"%ProgramFiles(x86)%\Winamp\winamp.exe", media: "winamp"),
		A("mediaplayer", "Media Player", "Медиаплеер", "медиаплеер|медиа плеер|проигрыватель|проигрыватель windows|windows media player|media player|плеер виндовс", Music, proc: "Microsoft.Media.Player|wmplayer", labels: "Media Player|Медиаплеер|Windows Media Player Legacy", exes: "wmplayer.exe", aumid: "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic", media: "zunemusic|microsoft.media.player"),
		A("vlc", "VLC", "VLC", "влц|влс|влк|вэлэцэ|ви эл си|vlc|vlc плеер|плеер vlc|плеер влц", Video, proc: "vlc", labels: "VLC media player", exes: @"vlc.exe|%ProgramFiles%\VideoLAN\VLC\vlc.exe", media: "vlc"),
		A("potplayer", "PotPlayer", "PotPlayer", "потплеер|пот плеер|potplayer", Video, proc: "PotPlayerMini64|PotPlayerMini", labels: "PotPlayer 64 bit|PotPlayer", exes: @"%ProgramFiles%\DAUM\PotPlayer\PotPlayerMini64.exe", media: "potplayer"),
		A("kinopoisk", "Kinopoisk", "Кинопоиск", "кинопоиск|kinopoisk", Site | Video, web: "https://www.kinopoisk.ru", webSearch: "https://www.kinopoisk.ru/index.php?kp_query={q}", titles: "Кинопоиск"),
		A("rutube", "Rutube", "Rutube", "рутуб|рутюб|rutube", Site | Video, web: "https://rutube.ru", webSearch: "https://rutube.ru/search/?query={q}", titles: "RUTUBE"),
		A("twitch", "Twitch", "Twitch", "твич|твитч|twitch", Site | Video, web: "https://www.twitch.tv", titles: "Twitch"),
		A("netflix", "Netflix", "Netflix", "нетфликс|netflix", Site | Video, web: "https://www.netflix.com", titles: "Netflix"),
		// Game launchers and games.
		A("steam", "Steam", "Стим", "стим|стимчик|steam", Tray, proc: "steam", labels: "Steam", exes: @"%ProgramFiles(x86)%\Steam\steam.exe|%ProgramFiles%\Steam\steam.exe", launch: "steam://open/main", protocol: "steam", exit: "steam://exit"),
		A("epic", "Epic Games", "Epic Games", "эпик|эпик геймс|эпик гейм|эпик геймс лаунчер|эпик лаунчер|эпик гейм стор|эпик стор|егс|epic|epic games|epic games launcher|epic games store", Tray, proc: "EpicGamesLauncher", labels: "Epic Games Launcher", exes: @"%ProgramFiles(x86)%\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe|%ProgramFiles(x86)%\Epic Games\Launcher\Portal\Binaries\Win32\EpicGamesLauncher.exe|%ProgramFiles%\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe", launch: "com.epicgames.launcher://store", protocol: "com.epicgames.launcher"),
		A("battlenet", "Battle.net", "Battle.net", "батл нет|батлнет|баттл нет|батл нэт|близард|близзард|battle net|battlenet", Tray, proc: "Battle.net", labels: "Battle.net", exes: @"%ProgramFiles(x86)%\Battle.net\Battle.net Launcher.exe|%ProgramFiles(x86)%\Battle.net\Battle.net.exe|%ProgramFiles%\Battle.net\Battle.net Launcher.exe", launch: "battlenet://", protocol: "battlenet"),
		A("ea", "EA app", "EA app", "еа|еа апп|иа апп|ea|ea app|ea desktop|ориджин|ориджн|origin|электроник артс|electronic arts", Tray, proc: "EADesktop|Origin", labels: "EA|EA app|Origin", exes: @"%ProgramFiles%\Electronic Arts\EA Desktop\EA Desktop\EADesktop.exe|%ProgramFiles(x86)%\Origin\Origin.exe", launch: "origin2://", protocol: "origin2"),
		A("ubisoft", "Ubisoft Connect", "Ubisoft Connect", "юбисофт|убисофт|юбисофт коннект|убисофт коннект|юплей|юбик|uplay|ubisoft|ubisoft connect", Tray, proc: "UbisoftConnect|upc", labels: "Ubisoft Connect", exes: @"%ProgramFiles(x86)%\Ubisoft\Ubisoft Game Launcher\UbisoftConnect.exe|%ProgramFiles(x86)%\Ubisoft\Ubisoft Game Launcher\upc.exe", launch: "uplay://", protocol: "uplay"),
		A("gog", "GOG Galaxy", "GOG Galaxy", "гог|гог галакси|gog|gog galaxy", Tray, proc: "GalaxyClient", labels: "GOG GALAXY|GOG Galaxy", exes: @"%ProgramFiles(x86)%\GOG Galaxy\GalaxyClient.exe"),
		A("xbox", "Xbox", "Xbox", "иксбокс|икс бокс|хбокс|xbox", AppTraits.None, proc: "XboxPcApp", labels: "Xbox", aumid: "Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App"),
		A("faceit", "FACEIT", "FACEIT", "фейсит|фэйсит|фасеит|faceit", Tray, proc: "FACEIT", labels: "FACEIT"),
		A("minecraft", "Minecraft", "Майнкрафт", "майнкрафт|майн|minecraft|тлаунчер|tlauncher", Game, proc: "Minecraft.Windows|MinecraftLauncher|TLauncher|prismlauncher", labels: "Minecraft Launcher|Minecraft|TLauncher|Legacy Launcher*|Prism Launcher"),
		A("cs2", "Counter-Strike 2", "Counter-Strike 2", "кс|кс2|кс 2|кс два|кс го|ксго|контра|контр страйк|контер страйк|каунтер страйк|cs|cs2|cs 2|cs go|csgo|counter strike|counter strike 2", Game, proc: "cs2", labels: "Counter-Strike 2", launch: "steam://rungameid/730", protocol: "steam"),
		A("dota", "Dota 2", "Дота 2", "дота|дота 2|дота два|дотка|dota|dota 2", Game, proc: "dota2", labels: "Dota 2", launch: "steam://rungameid/570", protocol: "steam"),
		// Office, notes, creative and developer tools.
		A("word", "Word", "Word", "ворд|word|microsoft word|майкрософт ворд", AppTraits.None, proc: "WINWORD", labels: "Word", exes: "winword.exe"),
		A("excel", "Excel", "Excel", "эксель|иксель|ексель|эксел|excel|microsoft excel|майкрософт эксель", AppTraits.None, proc: "EXCEL", labels: "Excel", exes: "excel.exe"),
		A("powerpoint", "PowerPoint", "PowerPoint", "пауэрпоинт|пауэр поинт|павер поинт|паверпоинт|повер поинт|поверпоинт|пауэрпойнт|powerpoint|power point", AppTraits.None, proc: "POWERPNT", labels: "PowerPoint", exes: "powerpnt.exe"),
		A("onenote", "OneNote", "OneNote", "ван ноут|ваннот|ваннут|onenote|one note", AppTraits.None, proc: "ONENOTE", labels: "OneNote", exes: "onenote.exe"),
		A("visio", "Visio", "Visio", "визио|visio", AppTraits.None, proc: "VISIO", labels: "Visio", exes: "visio.exe"),
		A("notion", "Notion", "Notion", "ноушн|ношн|ноушен|notion", AppTraits.None, proc: "Notion", labels: "Notion", exes: @"%LOCALAPPDATA%\Programs\Notion\Notion.exe", launch: "notion://", protocol: "notion", web: "https://www.notion.so"),
		A("obsidian", "Obsidian", "Obsidian", "обсидиан|obsidian", AppTraits.None, proc: "Obsidian", labels: "Obsidian", exes: @"%LOCALAPPDATA%\Programs\Obsidian\Obsidian.exe", launch: "obsidian://", protocol: "obsidian"),
		A("vscode", "Visual Studio Code", "VS Code", "вс код|вскод|вэ эс код|ви эс код|визуал студио код|вижуал студио код|visual studio code|vs code|vscode", AppTraits.None, proc: "Code", labels: "Visual Studio Code", exes: @"%LOCALAPPDATA%\Programs\Microsoft VS Code\Code.exe|%ProgramFiles%\Microsoft VS Code\Code.exe|code.exe"),
		A("visualstudio", "Visual Studio", "Visual Studio", "визуал студио|вижуал студио|визуал студия|visual studio", AppTraits.None, proc: "devenv", labels: "Visual Studio*"),
		A("cursor", "Cursor", "Cursor", "курсор|cursor", NoBare, proc: "Cursor", labels: "Cursor", exes: @"%LOCALAPPDATA%\Programs\cursor\Cursor.exe"),
		A("zed", "Zed", "Zed", "зед|zed", NoBare, proc: "Zed", labels: "Zed", exes: @"%LOCALAPPDATA%\Programs\Zed\Zed.exe"),
		A("figma", "Figma", "Figma", "фигма|figma", AppTraits.None, proc: "Figma", labels: "Figma", exes: @"%LOCALAPPDATA%\Figma\Figma.exe", web: "https://www.figma.com"),
		A("photoshop", "Photoshop", "Photoshop", "фотошоп|фш|photoshop|adobe photoshop", AppTraits.None, proc: "Photoshop", labels: "Adobe Photoshop*|Photoshop", exes: @"photoshop.exe|%ProgramFiles%\Adobe\Adobe Photoshop*\Photoshop.exe"),
		A("premiere", "Premiere Pro", "Premiere Pro", "премьер|премьер про|премьера|premiere|premiere pro|adobe premiere", AppTraits.None, proc: "Adobe Premiere Pro", labels: "Adobe Premiere Pro*", exes: @"Adobe Premiere Pro.exe|%ProgramFiles%\Adobe\Adobe Premiere Pro*\Adobe Premiere Pro.exe"),
		A("aftereffects", "After Effects", "After Effects", "афтер эффектс|афтер эффект|афтерэффектс|after effects", AppTraits.None, proc: "AfterFX", labels: "Adobe After Effects*", exes: "AfterFX.exe"),
		A("illustrator", "Illustrator", "Illustrator", "иллюстратор|илюстратор|illustrator", AppTraits.None, proc: "Illustrator", labels: "Adobe Illustrator*", exes: "Illustrator.exe"),
		A("davinci", "DaVinci Resolve", "DaVinci Resolve", "давинчи|да винчи|давинчи резолв|davinci|davinci resolve", AppTraits.None, proc: "Resolve", labels: "DaVinci Resolve", exes: @"%ProgramFiles%\Blackmagic Design\DaVinci Resolve\Resolve.exe"),
		A("blender", "Blender", "Blender", "блендер|blender", AppTraits.None, proc: "blender", labels: "Blender*", exes: @"blender.exe|%ProgramFiles%\Blender Foundation\Blender*\blender.exe"),
		A("obs", "OBS Studio", "OBS", "обс|обс студио|обэс|о бэ эс|obs|obs studio", AppTraits.None, proc: "obs64|obs32", labels: "OBS Studio", exes: @"%ProgramFiles%\obs-studio\bin\64bit\obs64.exe"),
		A("paint", "Paint", "Paint", "паинт|пэинт|пейнт|рисовалка|ms paint|mspaint|paint", AppTraits.None, proc: "mspaint", labels: "Paint", exes: "mspaint.exe", aumid: "Microsoft.Paint_8wekyb3d8bbwe!App"),
		A("paintnet", "Paint.NET", "Paint.NET", "паинт нет|пейнт нет|paint net", AppTraits.None, proc: "paintdotnet", labels: "paint.net", exes: @"%ProgramFiles%\paint.net\paintdotnet.exe"),
		A("notepadpp", "Notepad++", "Notepad++", "нотпад плюс плюс|нотепад плюс плюс|блокнот плюс плюс|нотпад плюс|notepad plus plus", AppTraits.None, proc: "notepad++", labels: "Notepad++", exes: @"%ProgramFiles%\Notepad++\notepad++.exe|%ProgramFiles(x86)%\Notepad++\notepad++.exe"),
		A("terminal", "Terminal", "Терминал", "терминал|windows terminal|terminal|виндовс терминал", AppTraits.None, proc: "WindowsTerminal", labels: "Terminal|Windows Terminal|Терминал", exes: "wt.exe", aumid: "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App"),
		A("chatgpt", "ChatGPT", "ChatGPT", "чат гпт|чатгпт|чат джипити|чат gpt|chatgpt|chat gpt", AppTraits.None, proc: "ChatGPT", labels: "ChatGPT", aumid: "OpenAI.ChatGPT-Desktop_2p2nqsd0c76g0!ChatGPT", web: "https://chatgpt.com", titles: "ChatGPT"),
		A("claude", "Claude", "Claude", "клод|клауд|claude", AppTraits.None, proc: "claude", labels: "Claude", web: "https://claude.ai", titles: "Claude"),
		A("gemini", "Gemini", "Gemini", "джемини|гемини|джеминай|gemini", AppTraits.None, proc: "Gemini", labels: "Gemini", web: "https://gemini.google.com", titles: "Gemini"),
		A("ollama", "Ollama", "Ollama", "оллама|олама|ollama", Tray, proc: "ollama app", labels: "Ollama"),
		// Windows itself.
		A("notepad", "Notepad", "Блокнот", "блокнот|нотпад|нотепад|notepad", Sys, proc: "Notepad", labels: "Notepad|Блокнот", launch: "notepad.exe"),
		A("calculator", "Calculator", "Калькулятор", "калькулятор|калик|кальк|calculator|calc", Sys, proc: "CalculatorApp|Calculator", launch: "calc.exe"),
		A("explorer", "File Explorer", "Проводник", "проводник|эксплорер|explorer|file explorer|файловый менеджер", Sys, proc: "explorer", launch: "explorer.exe"),
		A("settings", "Settings", "Параметры", "параметры|настройки|настройки windows|настройки виндовс|параметры windows|параметры виндовс|настройки компьютера|settings|windows settings", Sys | NoBare, proc: "SystemSettings", launch: "ms-settings:"),
		A("taskmgr", "Task Manager", "Диспетчер задач", "диспетчер задач|диспетчер|таск менеджер|task manager|taskmgr", Sys, proc: "Taskmgr", launch: "taskmgr.exe"),
		A("controlpanel", "Control Panel", "Панель управления", "панель управления|control panel|контрол панель", Sys, launch: "control.exe"),
		A("regedit", "Registry Editor", "Редактор реестра", "редактор реестра|реестр|regedit", Sys | NoBare, proc: "regedit", launch: "regedit.exe"),
		A("cmd", "Command Prompt", "Командная строка", "командная строка|командную строку|cmd|цмд|консоль", Sys | NoBare, proc: "cmd", launch: "cmd.exe"),
		A("powershell", "PowerShell", "PowerShell", "пауэршелл|повершелл|павершелл|пауэр шелл|power shell|powershell", Sys, proc: "powershell|pwsh", launch: "powershell.exe"),
		A("snipping", "Snipping Tool", "Ножницы", "ножницы|snipping tool|снипинг тул", Sys, proc: "SnippingTool", exes: "SnippingTool.exe", aumid: "Microsoft.ScreenSketch_8wekyb3d8bbwe!App"),
		A("camera", "Camera", "Камера", "камера|camera", Sys | NoBare, proc: "WindowsCamera", launch: "microsoft.windows.camera:"),
		A("clock", "Clock", "Часы", "часы|будильники|приложение часы|clock", Sys | NoBare, proc: "Time", launch: "ms-clock:"),
		A("store", "Microsoft Store", "Microsoft Store", "магазин|майкрософт стор|microsoft store|магазин приложений|магазин майкрософт", Sys | NoBare, proc: "WinStore.App", launch: "ms-windows-store:"),
		A("calendar", "Calendar", "Календарь", "календарь|calendar", Sys | NoBare, launch: "outlookcal:"),
		A("recorder", "Sound Recorder", "Диктофон", "диктофон|звукозапись|запись голоса|sound recorder", Sys | NoBare, proc: "SoundRec", aumid: "Microsoft.WindowsSoundRecorder_8wekyb3d8bbwe!App"),
		A("stickynotes", "Sticky Notes", "Записки", "записки|стикеры|sticky notes", Sys | NoBare, proc: "Microsoft.Notes", aumid: "Microsoft.MicrosoftStickyNotes_8wekyb3d8bbwe!App"),
		// Utilities.
		A("qbittorrent", "qBittorrent", "qBittorrent", "кубит|кубиторрент|кьюбиторрент|кью битторрент|кбиторрент|qbittorrent|торрент|торрент клиент", Tray, proc: "qbittorrent", labels: "qBittorrent", exes: @"%ProgramFiles%\qBittorrent\qbittorrent.exe|%ProgramFiles(x86)%\qBittorrent\qbittorrent.exe"),
		A("utorrent", "uTorrent", "uTorrent", "ю торрент|юторрент|утторрент|utorrent|торрент", Tray, proc: "uTorrent", labels: "µTorrent|uTorrent", exes: @"%APPDATA%\uTorrent\uTorrent.exe"),
		A("winrar", "WinRAR", "WinRAR", "винрар|вин рар|рар|winrar|архиватор", AppTraits.None, proc: "WinRAR", labels: "WinRAR", exes: @"winrar.exe|%ProgramFiles%\WinRAR\WinRAR.exe|%ProgramFiles(x86)%\WinRAR\WinRAR.exe"),
		A("7zip", "7-Zip", "7-Zip", "семь зип|7 zip|севен зип|7zip|семизип|7 зип|архиватор", AppTraits.None, proc: "7zFM", labels: "7-Zip File Manager|7-Zip", exes: @"%ProgramFiles%\7-Zip\7zFM.exe|%ProgramFiles(x86)%\7-Zip\7zFM.exe"),
		A("anydesk", "AnyDesk", "AnyDesk", "энидеск|эни деск|anydesk|any desk", Tray, proc: "AnyDesk", labels: "AnyDesk", exes: @"%ProgramFiles(x86)%\AnyDesk\AnyDesk.exe|%ProgramFiles%\AnyDesk\AnyDesk.exe"),
		A("teamviewer", "TeamViewer", "TeamViewer", "тимвьюер|тим вьюер|тимвивер|teamviewer|team viewer", Tray, proc: "TeamViewer", labels: "TeamViewer", exes: @"%ProgramFiles%\TeamViewer\TeamViewer.exe|%ProgramFiles(x86)%\TeamViewer\TeamViewer.exe"),
		A("onedrive", "OneDrive", "OneDrive", "ван драйв|уан драйв|ондрайв|onedrive|one drive", Tray, proc: "OneDrive", labels: "OneDrive"),
		A("googledrive", "Google Drive", "Google Диск", "гугл диск|гугл драйв|google drive", Tray, proc: "GoogleDriveFS", labels: "Google Drive", web: "https://drive.google.com"),
		A("amnezia", "AmneziaVPN", "AmneziaVPN", "амнезия|амнезия впн|amnezia|amneziavpn|amnezia vpn", Tray, proc: "AmneziaVPN", labels: "AmneziaVPN"),
		A("razer", "Razer Synapse", "Razer Synapse", "разер синапс|рейзер синапс|синапс|razer synapse", Tray, proc: "RazerAppEngine|Razer Synapse 3", labels: "Razer Synapse"),
		A("calibre", "calibre", "calibre", "калибр|calibre", AppTraits.None, proc: "calibre", labels: "calibre 64bit*|calibre*", exes: "calibre.exe"),
		// Websites.
		A("vk", "VK", "ВКонтакте", "вк|вконтакте|в контакте|вэка|вэкашка|vk|vkontakte", Site, web: "https://vk.com", titles: "ВКонтакте|VK"),
		A("google", "Google", "Google", "гугл|гугол|google", Site, web: "https://www.google.com", titles: "Google"),
		A("gmail", "Gmail", "Gmail", "гмейл|гмаил|джимейл|gmail|гугл почта", Site, web: "https://mail.google.com", titles: "Gmail"),
		A("yandexmail", "Yandex Mail", "Яндекс Почта", "почта|яндекс почта|mail", Site, web: "https://mail.yandex.ru", titles: "Яндекс Почта|Почта"),
		A("translate", "Translator", "Переводчик", "переводчик|яндекс переводчик|translator", Site, web: "https://translate.yandex.ru", titles: "Переводчик"),
		A("googletranslate", "Google Translate", "Гугл Переводчик", "гугл переводчик|google translate", Site, web: "https://translate.google.com", titles: "Google Переводчик|Google Translate"),
		A("maps", "Yandex Maps", "Яндекс Карты", "карты|яндекс карты|карта", Site, web: "https://yandex.ru/maps", titles: "Яндекс Карты"),
		A("yandexdisk", "Yandex Disk", "Яндекс Диск", "яндекс диск|yandex disk", Site, web: "https://disk.yandex.ru", titles: "Яндекс Диск"),
		A("wikipedia", "Wikipedia", "Википедия", "википедия|вики|wikipedia", Site, web: "https://ru.wikipedia.org", webSearch: "https://ru.wikipedia.org/w/index.php?search={q}", titles: "Википедия|Wikipedia"),
		A("github", "GitHub", "GitHub", "гитхаб|гит хаб|github", Site, web: "https://github.com", titles: "GitHub"),
		A("deepseek", "DeepSeek", "DeepSeek", "дипсик|дип сик|deepseek", Site, web: "https://chat.deepseek.com", titles: "DeepSeek"),
		A("instagram", "Instagram", "Инстаграм", "инстаграм|инстаграмм|инста|instagram", Site, web: "https://www.instagram.com", titles: "Instagram"),
		A("tiktok", "TikTok", "ТикТок", "тикток|тик ток|tiktok", Site | Video, web: "https://www.tiktok.com", titles: "TikTok"),
		A("twitter", "X", "Твиттер", "твиттер|твитер|twitter", Site, web: "https://x.com", titles: "/ X|Twitter"),
		A("reddit", "Reddit", "Reddit", "реддит|редит|reddit", Site, web: "https://www.reddit.com", titles: "Reddit"),
		A("habr", "Habr", "Хабр", "хабр|habr", Site, web: "https://habr.com", titles: "Хабр|Habr"),
		A("dzen", "Dzen", "Дзен", "дзен|дзэн|dzen", Site, web: "https://dzen.ru", titles: "Дзен"),
		A("ok", "Odnoklassniki", "Одноклассники", "одноклассники|odnoklassniki", Site, web: "https://ok.ru", titles: "Одноклассники"),
		A("avito", "Avito", "Авито", "авито|avito", Site, web: "https://www.avito.ru", titles: "Авито"),
		A("ozon", "Ozon", "Озон", "озон|ozon", Site, web: "https://www.ozon.ru", titles: "OZON|Ozon"),
		A("wildberries", "Wildberries", "Вайлдберриз", "вайлдберриз|вайлдберис|валдберис|вайлдбериз|вб|wildberries", Site, web: "https://www.wildberries.ru", titles: "Wildberries"),
		A("gosuslugi", "Gosuslugi", "Госуслуги", "госуслуги|gosuslugi", Site, web: "https://www.gosuslugi.ru", titles: "Госуслуги")
	};

	// Built last: the index needs the arrays above (static fields initialise in textual order).
	private static readonly Dictionary<string, List<CatalogApp>> ByKey = Index();

	private static Dictionary<string, List<CatalogApp>> Index()
	{
		Dictionary<string, List<CatalogApp>> dictionary = new Dictionary<string, List<CatalogApp>>(StringComparer.Ordinal);
		foreach (CatalogApp app in All)
		{
			// «Notepad++» would normalise to «notepad»: names with symbols are matched by their aliases only.
			foreach (string alias in app.Aliases.Concat(new string[2] { app.Name, app.NameRu }.Where((string n) => !n.Contains('+'))))
			{
				string key = Key(alias);
				if (key.Length == 0)
				{
					continue;
				}
				if (!dictionary.TryGetValue(key, out List<CatalogApp>? list))
				{
					list = (dictionary[key] = new List<CatalogApp>());
				}
				if (!list.Contains(app))
				{
					list.Add(app);
				}
			}
		}
		return dictionary;
	}

	/// <summary>A Russian word without its case ending («телегу», «телеге» → «телег»); short and Latin words stay.</summary>
	internal static string Stem(string word)
	{
		if (word.Length < 4 || word[^1] < 'а' || word[^1] > 'я')
		{
			return word;
		}
		foreach (string ending in Endings)
		{
			if (word.EndsWith(ending, StringComparison.Ordinal) && word.Length - ending.Length >= 3)
			{
				return word.Substring(0, word.Length - ending.Length);
			}
		}
		return word;
	}

	/// <summary>The lookup key of a spoken name: normalised, «приложение»/«программу» dropped, every word stemmed.</summary>
	internal static string Key(string spoken)
	{
		string text = IntentParser.Normalize(spoken);
		bool changed = true;
		while (changed)
		{
			changed = false;
			foreach (string prefix in Prefixes)
			{
				if (text.StartsWith(prefix, StringComparison.Ordinal))
				{
					text = text.Substring(prefix.Length);
					changed = true;
				}
			}
		}
		if (text.Length == 0)
		{
			return "";
		}
		return string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Stem));
	}

	/// <summary>Every catalog app a spoken name can mean (several for «торрент» or «архиватор»), best first.</summary>
	public static IReadOnlyList<CatalogApp> Candidates(string spoken)
	{
		string key = Key(spoken);
		if (key.Length != 0 && ByKey.TryGetValue(key, out List<CatalogApp>? list))
		{
			return list;
		}
		return Array.Empty<CatalogApp>();
	}

	public static CatalogApp? Find(string spoken)
	{
		IReadOnlyList<CatalogApp> list = Candidates(spoken);
		if (list.Count <= 0)
		{
			return null;
		}
		return list[0];
	}

	/// <summary>The app a bare phrase names («телега», «спотифай»): only names of four letters or more, never a common word.</summary>
	public static CatalogApp? FindBare(string spoken)
	{
		string text = IntentParser.Normalize(spoken);
		if (text.Replace(" ", "").Length < 4)
		{
			return null;
		}
		CatalogApp? catalogApp = Find(text);
		if (catalogApp == null || catalogApp.Is(AppTraits.NoBare))
		{
			return null;
		}
		return catalogApp;
	}

	public static CatalogApp? ById(string id)
	{
		return All.FirstOrDefault((CatalogApp a) => a.Id == id);
	}

	/// <summary>Cyrillic words of every alias, so the command grammar can hear app names.</summary>
	public static IEnumerable<string> SpokenWords()
	{
		foreach (CatalogApp app in All)
		{
			foreach (string alias in app.Aliases)
			{
				foreach (Match item in Regex.Matches(alias, @"\p{IsCyrillic}+"))
				{
					yield return item.Value;
				}
			}
		}
	}

	/// <summary>«Яндекс Музыка» → «Яндекс Музыку», for «Открою …?».</summary>
	internal static string Accusative(string name)
	{
		if (name.EndsWith("а", StringComparison.Ordinal))
		{
			return name.Substring(0, name.Length - 1) + "у";
		}
		return name;
	}

	/// <summary>The catalog entry of the default web browser (from the https association), or null.</summary>
	public static CatalogApp? DefaultBrowser()
	{
		try
		{
			using RegistryKey? registryKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice");
			return BrowserForProgId(registryKey?.GetValue("ProgId") as string ?? "");
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: default browser unknown: " + ex.Message);
			return null;
		}
	}

	internal static CatalogApp? BrowserForProgId(string progId)
	{
		string text = progId.ToLowerInvariant();
		string? id = (text.StartsWith("chrome") ? "chrome" : (text.StartsWith("msedge") ? "edge" : (text.StartsWith("firefox") ? "firefox" : (text.StartsWith("operagx") ? "operagx" : (text.StartsWith("opera") ? "opera" : (text.StartsWith("yandex") ? "yandexbrowser" : (text.StartsWith("brave") ? "brave" : (text.StartsWith("vivaldi") ? "vivaldi" : null))))))));
		if (id == null)
		{
			return null;
		}
		return ById(id);
	}
}
