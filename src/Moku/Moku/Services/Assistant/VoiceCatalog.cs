using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Moku.Services.Assistant;

public enum VoiceGroup
{
	System,
	Local,
	Cloud
}

/// <summary>
/// One voice Moku can speak with. <see cref="License"/> is shown in the picker and must be revisited before
/// any public release: several local voices are non-commercial or pull in GPL code, which the user
/// accepted for this private build only.
/// </summary>
public sealed record VoiceOption(string Engine, string Id, string Name, string NameRu, VoiceGroup Group, string License, string LicenseRu, long Bytes = 0L, int Sid = 0)
{
	public string Key => Engine + ":" + Id;

	public string Label(bool russian)
	{
		if (!russian)
		{
			return Name;
		}
		return NameRu;
	}
}

public static class VoiceCatalog
{
	public const string OneCore = "onecore";

	public const string Piper = "piper";

	public const string Supertonic = "supertonic";

	public const string Silero = "silero";

	public const string Yandex = "yandex";

	public const string OpenAi = "openai";

	public const string ElevenLabs = "elevenlabs";

	/// <summary>TeraTTS: Piper-style VITS voices in ONNX with their own Russian G2P (<see cref="TeraVoice"/>).</summary>
	public const string Tera = "teratts";

	/// <summary>TeraTTSv2 (11.2026): Supertonic-based flow-matching voices with Russian stress (<see cref="Tera2Voice"/>).</summary>
	public const string Tera2 = "teratts2";

	public static readonly string[] Engines = new string[9] { OneCore, Piper, Supertonic, Silero, Tera, Tera2, Yandex, OpenAi, ElevenLabs };

	// TeraTTSv2: OpenRAIL-M with an attribution condition for commercial use (credit "TeraTTSv2 by TeraSpace"),
	// built on Supertonic, with RUAccent (MIT) for the stress. Fine for this private build; credit it if Moku ships.
	private const string Tera2License = "TeraTTSv2 by TeraSpace, OpenRAIL-M (commercial use needs a public credit); stress by RUAccent, MIT.";

	private const string Tera2LicenseRu = "TeraTTSv2 от TeraSpace, OpenRAIL-M (в коммерческом продукте нужно упомянуть авторов); ударения RUAccent, MIT.";

	/// <summary>Text encoder, duration predictor, distilled sampler and vocoder (387 MB) + the stress dictionaries (22 MB); one download for all four voices.</summary>
	public const long Tera2Bytes = 410_000_000L;

	private static VoiceOption[] Tera2Voices() => new VoiceOption[4]
	{
		new VoiceOption(Tera2, "ru_f1", "TeraTTS 2: female 1 ★", "TeraTTS 2: женский 1 ★", VoiceGroup.Local, Tera2License, Tera2LicenseRu, Tera2Bytes),
		new VoiceOption(Tera2, "ru_m5", "TeraTTS 2: male 5 ★", "TeraTTS 2: мужской 5 ★", VoiceGroup.Local, Tera2License, Tera2LicenseRu, Tera2Bytes),
		new VoiceOption(Tera2, "ru_f2", "TeraTTS 2: female 2", "TeraTTS 2: женский 2", VoiceGroup.Local, Tera2License, Tera2LicenseRu, Tera2Bytes),
		new VoiceOption(Tera2, "ru_m1", "TeraTTS 2: male 1", "TeraTTS 2: мужской 1", VoiceGroup.Local, Tera2License, Tera2LicenseRu, Tera2Bytes)
	};

	// TeraTTS (huggingface.co/TeraTTS) publishes no licence for its models, and GLaDOS imitates the voice of
	// a game character as dubbed in Russian. Private use only.
	private const string TeraLicense = "TeraTTS voice (huggingface.co/TeraTTS): the models carry no licence. Private use only.";

	private const string TeraGladosLicense = "TeraTTS voice (huggingface.co/TeraTTS): imitates the Russian dub of a game character; the models carry no licence. Private use only.";

	private const string TeraLicenseRu = "Голос TeraTTS (huggingface.co/TeraTTS): у моделей нет лицензии. Только для личного использования.";

	private const string TeraGladosLicenseRu = "Голос TeraTTS (huggingface.co/TeraTTS): подражает русской озвучке персонажа игры; у моделей нет лицензии. Только для личного использования.";

	/// <summary>One model 122 MB; the shared pronunciation dictionary (95 MB) downloads with the first of them.</summary>
	public const long TeraBytes = 122_455_264L + 95_216_388L;

	private static VoiceOption[] TeraVoices() => new VoiceOption[4]
	{
		new VoiceOption(Tera, "glados2", "GLaDOS (TeraTTS, Russian)", "GLaDOS (TeraTTS, русская озвучка)", VoiceGroup.Local, TeraGladosLicense, TeraGladosLicenseRu, TeraBytes),
		new VoiceOption(Tera, "glados", "GLaDOS, first version (TeraTTS)", "GLaDOS, первая версия (TeraTTS)", VoiceGroup.Local, TeraGladosLicense, TeraGladosLicenseRu, TeraBytes),
		new VoiceOption(Tera, "natasha", "Natasha (TeraTTS, female)", "Наташа (TeraTTS, жен.)", VoiceGroup.Local, TeraLicense, TeraLicenseRu, TeraBytes),
		new VoiceOption(Tera, "girl_nice", "Nice girl (TeraTTS, female)", "Милая девушка (TeraTTS, жен.)", VoiceGroup.Local, TeraLicense, TeraLicenseRu, TeraBytes)
	};

	// Piper voices run in-process through sherpa-onnx; their phonemes come from espeak-ng via
	// piper-phonemize (GPL-3.0-or-later). Dataset licences differ per voice (rhasspy/piper-voices
	// MODEL_CARDs): ruslan CC BY-NC-SA 4.0; irina unknown (RHVoice); dmitri and denis are fine-tuned
	// from lessac (research-only licence). Private build only.
	private const string PiperLicense = "Piper voice; dataset licence varies (ruslan CC BY-NC-SA 4.0, irina unknown, dmitri/denis from lessac: research only). Phonemes by espeak-ng, GPL-3.0. Private use only.";

	private const string PiperLicenseRu = "Голос Piper; лицензия данных разная (ruslan CC BY-NC-SA 4.0, irina неизвестна, dmitri/denis на основе lessac — только для исследований). Фонемы espeak-ng, GPL-3.0. Только для личного использования.";

	// Supertonic 3 (Supertone): OpenRAIL-M — commercial use allowed, with use restrictions that a
	// public release must pass on in its EULA. Upstream repo archived 09.2026; weights mirrored.
	private const string SupertonicLicense = "Supertonic 3, OpenRAIL-M: commercial use allowed with use restrictions.";

	private const string SupertonicLicenseRu = "Supertonic 3, OpenRAIL-M: коммерческое использование разрешено с ограничениями по применению.";

	// Silero TTS v5_ru: CC BY-NC 4.0 (snakers4/silero-models). Non-commercial only. The MIT-licensed
	// v5_cis_base model ("ru_" speakers) is the candidate for a public release.
	private const string SileroLicense = "Silero v5_ru, CC BY-NC 4.0: non-commercial use only. Runs in a local Python helper with PyTorch (CPU).";

	private const string SileroLicenseRu = "Silero v5_ru, CC BY-NC 4.0: только некоммерческое использование. Работает в локальном помощнике Python с PyTorch (CPU).";

	/// <summary>The Silero model that speaks a voice: "ru_" speakers live in v5_cis_base, the rest in v5_ru.</summary>
	public const string SileroRu = "v5_ru";

	public const string SileroCis = "v5_cis_base";

	private const string CloudLicense = "Cloud voice: the text of each answer is sent to the service with your key and billed by it.";

	private const string CloudLicenseRu = "Облачный голос: текст ответа уходит в сервис с вашим ключом и оплачивается по его тарифу.";

	/// <summary>Piper, Supertonic and Silero voices; the Silero CIS speakers (<see cref="CisVoices"/>) come last.</summary>
	public static readonly IReadOnlyList<VoiceOption> Local = BaseLocal().Concat(Tera2Voices()).Concat(TeraVoices()).Concat(CisVoices()).ToArray();

	private static VoiceOption[] BaseLocal() => new VoiceOption[19]
	{
		new VoiceOption(Piper, "dmitri", "Dmitri (Piper, male)", "Дмитрий (Piper, муж.)", VoiceGroup.Local, PiperLicense, PiperLicenseRu, 21129441L),
		new VoiceOption(Piper, "denis", "Denis (Piper, male)", "Денис (Piper, муж.)", VoiceGroup.Local, PiperLicense, PiperLicenseRu, 21058905L),
		new VoiceOption(Piper, "irina", "Irina (Piper, female)", "Ирина (Piper, жен.)", VoiceGroup.Local, PiperLicense, PiperLicenseRu, 21149417L),
		new VoiceOption(Piper, "ruslan", "Ruslan (Piper, male)", "Руслан (Piper, муж.)", VoiceGroup.Local, PiperLicense, PiperLicenseRu, 21127907L),
		new VoiceOption(Supertonic, "F1", "Supertonic F1 (female)", "Supertonic F1 (жен.)", VoiceGroup.Local, SupertonicLicense, SupertonicLicenseRu, 128774318L),
		new VoiceOption(Supertonic, "F2", "Supertonic F2 (female)", "Supertonic F2 (жен.)", VoiceGroup.Local, SupertonicLicense, SupertonicLicenseRu, 128774318L, 1),
		new VoiceOption(Supertonic, "F3", "Supertonic F3 (female)", "Supertonic F3 (жен.)", VoiceGroup.Local, SupertonicLicense, SupertonicLicenseRu, 128774318L, 2),
		new VoiceOption(Supertonic, "F4", "Supertonic F4 (female)", "Supertonic F4 (жен.)", VoiceGroup.Local, SupertonicLicense, SupertonicLicenseRu, 128774318L, 3),
		new VoiceOption(Supertonic, "F5", "Supertonic F5 (female)", "Supertonic F5 (жен.)", VoiceGroup.Local, SupertonicLicense, SupertonicLicenseRu, 128774318L, 4),
		new VoiceOption(Supertonic, "M1", "Supertonic M1 (male)", "Supertonic M1 (муж.)", VoiceGroup.Local, SupertonicLicense, SupertonicLicenseRu, 128774318L, 5),
		new VoiceOption(Supertonic, "M2", "Supertonic M2 (male)", "Supertonic M2 (муж.)", VoiceGroup.Local, SupertonicLicense, SupertonicLicenseRu, 128774318L, 6),
		new VoiceOption(Supertonic, "M3", "Supertonic M3 (male)", "Supertonic M3 (муж.)", VoiceGroup.Local, SupertonicLicense, SupertonicLicenseRu, 128774318L, 7),
		new VoiceOption(Supertonic, "M4", "Supertonic M4 (male)", "Supertonic M4 (муж.)", VoiceGroup.Local, SupertonicLicense, SupertonicLicenseRu, 128774318L, 8),
		new VoiceOption(Supertonic, "M5", "Supertonic M5 (male)", "Supertonic M5 (муж.)", VoiceGroup.Local, SupertonicLicense, SupertonicLicenseRu, 128774318L, 9),
		new VoiceOption(Silero, "xenia", "Xenia (Silero, female)", "Ксения (Silero, жен.)", VoiceGroup.Local, SileroLicense, SileroLicenseRu, SileroBytes),
		new VoiceOption(Silero, "kseniya", "Kseniya (Silero, female)", "Ксения 2 (Silero, жен.)", VoiceGroup.Local, SileroLicense, SileroLicenseRu, SileroBytes),
		new VoiceOption(Silero, "baya", "Baya (Silero, female)", "Бая (Silero, жен.)", VoiceGroup.Local, SileroLicense, SileroLicenseRu, SileroBytes),
		new VoiceOption(Silero, "aidar", "Aidar (Silero, male)", "Айдар (Silero, муж.)", VoiceGroup.Local, SileroLicense, SileroLicenseRu, SileroBytes),
		new VoiceOption(Silero, "eugene", "Eugene (Silero, male)", "Евгений (Silero, муж.)", VoiceGroup.Local, SileroLicense, SileroLicenseRu, SileroBytes)
	};

	/// <summary>Python 14 MB + PyTorch CPU and numpy about 130 MB + the v5_ru model 139 MB.</summary>
	public const long SileroBytes = 300_000_000L;

	/// <summary>Python + PyTorch as for v5_ru, silero-stress 39 MB and the v5_cis_base model 92 MB.</summary>
	public const long SileroCisBytes = 275_000_000L;

	/// <summary>
	/// The 29 Russian speakers of Silero v5_cis_base (MIT), as the model itself lists them ("ru_" + a speaker
	/// recorded in another CIS language, so each reads Russian with that accent). The model has no auto-stress;
	/// silero-stress puts the stress marks in.
	/// </summary>
	private static IEnumerable<VoiceOption> CisVoices()
	{
		(string Id, string Name, string NameRu, string Accent, string AccentRu)[] obj = new(string, string, string, string, string)[29]
		{
			("aigul", "Aigul", "Айгуль", "Bashkir", "башкирский"),
			("alfia", "Alfia", "Альфия", "Bashkir", "башкирский"),
			("alfia2", "Alfia 2", "Альфия 2", "Bashkir", "башкирский"),
			("miyau", "Miyau", "Мияу", "Bashkir", "башкирский"),
			("ramilia", "Ramilia", "Рамиля", "Bashkir", "башкирский"),
			("albina", "Albina", "Альбина", "Tatar", "татарский"),
			("marat", "Marat", "Марат", "Tatar", "татарский"),
			("dmitriy", "Dmitriy", "Дмитрий", "Belarusian", "белорусский"),
			("igor", "Igor", "Игорь", "Ukrainian", "украинский"),
			("roman", "Roman", "Роман", "Ukrainian", "украинский"),
			("zhadyra", "Zhadyra", "Жадыра", "Kazakh", "казахский"),
			("zhazira", "Zhazira", "Жазира", "Kazakh", "казахский"),
			("kejilgan", "Kejilgan", "Кежилган", "Kalmyk", "калмыцкий"),
			("kermen", "Kermen", "Кермен", "Kalmyk", "калмыцкий"),
			("karina", "Karina", "Карина", "Khakas", "хакасский"),
			("sibday", "Sibday", "Сибдай", "Khakas", "хакасский"),
			("saida", "Saida", "Саида", "Uzbek", "узбекский"),
			("onaoy", "Onaoy", "Онаой", "Tajik", "таджикский"),
			("safarhuja", "Safarhuja", "Сафархуджа", "Tajik", "таджикский"),
			("zara", "Zara", "Зара", "Armenian", "армянский"),
			("vika", "Vika", "Вика", "Georgian", "грузинский"),
			("gamat", "Gamat", "Гамат", "Azerbaijani", "азербайджанский"),
			("eduard", "Eduard", "Эдуард", "Kabardian", "кабардинский"),
			("nurgul", "Nurgul", "Нургуль", "Kyrgyz", "киргизский"),
			("oksana", "Oksana", "Оксана", "Moksha", "мокшанский"),
			("alexandr", "Alexandr", "Александр", "Erzya", "эрзянский"),
			("bogdan", "Bogdan", "Богдан", "Udmurt", "удмуртский"),
			("ekaterina", "Ekaterina", "Екатерина", "Chuvash", "чувашский"),
			("zinaida", "Zinaida", "Зинаида", "Yakut", "якутский")
		};
		return obj.Select(v => Cis("ru_" + v.Id, v.Name + " (Silero CIS, " + v.Accent + " accent)", v.NameRu + " (Silero СНГ, " + v.AccentRu + " акцент)", v.Accent, v.AccentRu));
	}

	private static VoiceOption Cis(string id, string name, string nameRu, string accent, string accentRu)
	{
		return new VoiceOption(Silero, id, name, nameRu, VoiceGroup.Local, "Silero v5_cis_base, MIT. Russian read by a speaker recorded in " + accent + ", so it carries that accent. Stress marks by silero-stress (MIT). Local Python helper with PyTorch (CPU). Checked for intelligibility by speech recognition, not by ear.", "Silero v5_cis_base, MIT. Русский читает диктор, записанный на другом языке, поэтому с акцентом (" + accentRu + "). Ударения ставит silero-stress (MIT). Работает в локальном помощнике Python с PyTorch (CPU). Разборчивость проверена распознаванием речи, на слух не проверено.", SileroCisBytes);
	}

	/// <summary>Which Silero model file speaks <paramref name="voice"/>.</summary>
	public static string SileroModelOf(VoiceOption voice)
	{
		if (!voice.Id.StartsWith("ru_", StringComparison.Ordinal))
		{
			return SileroRu;
		}
		return SileroCis;
	}

	/// <summary>True when the model has no auto-stress and silero-stress must mark the text first.</summary>
	public static bool NeedsStress(VoiceOption voice)
	{
		if (voice.Engine == Silero)
		{
			return SileroModelOf(voice) == SileroCis;
		}
		return false;
	}

	/// <summary>
	/// The local voices as the installed models really have them: once a Silero model has been opened and its
	/// speakers listed (<paramref name="speakersOf"/>, null before that), its voices the model lacks are dropped
	/// and unknown Russian speakers it has are added, with "random" as «Случайный».
	/// </summary>
	internal static IReadOnlyList<VoiceOption> MergeSilero(IReadOnlyList<VoiceOption> local, Func<string, IReadOnlyList<string>?> speakersOf)
	{
		IReadOnlyList<string>? ru = speakersOf(SileroRu);
		IReadOnlyList<string>? cis = speakersOf(SileroCis);
		if (ru == null && cis == null)
		{
			return local;
		}
		List<VoiceOption> list = new List<VoiceOption>();
		foreach (VoiceOption item in local)
		{
			IReadOnlyList<string>? found = ((item.Engine != Silero) ? null : ((SileroModelOf(item) == SileroCis) ? cis : ru));
			if (found == null || found.Contains(item.Id))
			{
				list.Add(item);
			}
		}
		VoiceOption template = local.First(v => v.Engine == Silero && SileroModelOf(v) == SileroRu);
		foreach (string item2 in ru ?? Array.Empty<string>())
		{
			if (item2 == "random")
			{
				list.Add(template with { Id = "random", Name = "Random (Silero)", NameRu = "Случайный (Silero)" });
			}
			else if (!local.Any(v => v.Engine == Silero && v.Id == item2) && Regex.IsMatch(item2, "^[a-z][a-z0-9_]{1,30}$"))
			{
				list.Add(template with { Id = item2, Name = Title(item2) + " (Silero)", NameRu = Title(item2) + " (Silero)" });
			}
		}
		foreach (string item3 in cis ?? Array.Empty<string>())
		{
			if (item3.StartsWith("ru_", StringComparison.Ordinal) && !local.Any(v => v.Engine == Silero && v.Id == item3) && Regex.IsMatch(item3, "^ru_[a-z0-9_]{1,30}$"))
			{
				list.Add(Cis(item3, Title(item3.Substring(3)) + " (Silero CIS)", Title(item3.Substring(3)) + " (Silero СНГ)", "another language", "другой язык"));
			}
		}
		return list;
	}

	private static string Title(string id)
	{
		return char.ToUpperInvariant(id[0]) + id.Substring(1).Replace('_', ' ');
	}

	/// <summary><see cref="Local"/> merged with the speakers the installed Silero models list.</summary>
	public static IReadOnlyList<VoiceOption> LocalNow()
	{
		return MergeSilero(Local, VoiceStore.SileroSpeakers);
	}

	/// <summary>Any voice by its <see cref="VoiceOption.Key"/>, or null.</summary>
	public static VoiceOption? Find(string key, string language)
	{
		return LocalNow().Concat(Cloud).Concat(System(language)).FirstOrDefault((VoiceOption o) => o.Key == key);
	}

	public static readonly IReadOnlyList<VoiceOption> Cloud = new VoiceOption[24]
	{
		new VoiceOption(Yandex, "alena", "Alena (Yandex)", "Алёна (Яндекс)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(Yandex, "jane", "Jane (Yandex)", "Джейн (Яндекс)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(Yandex, "omazh", "Omazh (Yandex)", "Омаж (Яндекс)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(Yandex, "dasha", "Dasha (Yandex)", "Даша (Яндекс)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(Yandex, "julia", "Julia (Yandex)", "Юлия (Яндекс)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(Yandex, "marina", "Marina (Yandex)", "Марина (Яндекс)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(Yandex, "filipp", "Filipp (Yandex)", "Филипп (Яндекс)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(Yandex, "ermil", "Ermil (Yandex)", "Ермил (Яндекс)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(Yandex, "zahar", "Zahar (Yandex)", "Захар (Яндекс)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(Yandex, "alexander", "Alexander (Yandex)", "Александр (Яндекс)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(Yandex, "kirill", "Kirill (Yandex)", "Кирилл (Яндекс)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(OpenAi, "coral", "Coral (OpenAI)", "Coral (OpenAI)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(OpenAi, "nova", "Nova (OpenAI)", "Nova (OpenAI)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(OpenAi, "shimmer", "Shimmer (OpenAI)", "Shimmer (OpenAI)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(OpenAi, "sage", "Sage (OpenAI)", "Sage (OpenAI)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(OpenAi, "alloy", "Alloy (OpenAI)", "Alloy (OpenAI)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(OpenAi, "ash", "Ash (OpenAI)", "Ash (OpenAI)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(OpenAi, "onyx", "Onyx (OpenAI)", "Onyx (OpenAI)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(ElevenLabs, "21m00Tcm4TlvDq8ikWAM", "Rachel (ElevenLabs)", "Rachel (ElevenLabs)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(ElevenLabs, "EXAVITQu4vr4xnSDxMaL", "Bella (ElevenLabs)", "Bella (ElevenLabs)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(ElevenLabs, "MF3mGyEYCl7XYWbV9V6O", "Elli (ElevenLabs)", "Elli (ElevenLabs)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(ElevenLabs, "pNInz6obpgDQGcFmaJgB", "Adam (ElevenLabs)", "Adam (ElevenLabs)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(ElevenLabs, "ErXwobaYiN019PkySvjV", "Antoni (ElevenLabs)", "Antoni (ElevenLabs)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu),
		new VoiceOption(ElevenLabs, "TxGEqnHWrfWFTfGW9XjX", "Josh (ElevenLabs)", "Josh (ElevenLabs)", VoiceGroup.Cloud, CloudLicense, CloudLicenseRu)
	};

	/// <summary>Windows OneCore voices installed for the language; "" picks the first one.</summary>
	public static IReadOnlyList<VoiceOption> System(string language)
	{
		string prefix = ((language == "en") ? "en" : "ru");
		List<VoiceOption> list = new List<VoiceOption>
		{
			new VoiceOption(OneCore, "", "Automatic (Windows)", "Автоматически (Windows)", VoiceGroup.System, "Windows voice.", "Голос Windows.")
		};
		foreach (var (text, text2) in Speaker.Voices())
		{
			if (text2.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				string text3 = text.Replace("Microsoft ", "");
				list.Add(new VoiceOption(OneCore, text, text3 + " (Windows)", text3 + " (Windows)", VoiceGroup.System, "Windows voice.", "Голос Windows."));
			}
		}
		return list;
	}

	public static IReadOnlyList<VoiceOption> InGroup(VoiceGroup group, string language)
	{
		return group switch
		{
			VoiceGroup.System => System(language),
			VoiceGroup.Local => LocalNow(),
			_ => Cloud,
		};
	}

	public static VoiceGroup GroupOf(string engine)
	{
		switch (engine)
		{
		case Piper:
		case Supertonic:
		case Silero:
		case Tera:
		case Tera2:
			return VoiceGroup.Local;
		case Yandex:
		case OpenAi:
		case ElevenLabs:
			return VoiceGroup.Cloud;
		default:
			return VoiceGroup.System;
		}
	}

	/// <summary>The voice the settings name, or the Windows default when it is unknown.</summary>
	public static VoiceOption Resolve(string engine, string id, string language)
	{
		VoiceOption voiceOption = LocalNow().Concat(Cloud).FirstOrDefault((VoiceOption v) => v.Engine == engine && v.Id == id);
		if ((object)voiceOption != null)
		{
			return voiceOption;
		}
		return new VoiceOption(OneCore, (engine == OneCore) ? id : "", "Windows", "Windows", VoiceGroup.System, "Windows voice.", "Голос Windows.");
	}

	/// <summary>True for voices that need a download before they can speak.</summary>
	public static bool NeedsFiles(VoiceOption v)
	{
		if (!(v.Engine == Piper) && !(v.Engine == Supertonic) && !(v.Engine == Tera) && !(v.Engine == Tera2))
		{
			return v.Engine == Silero;
		}
		return true;
	}
}
