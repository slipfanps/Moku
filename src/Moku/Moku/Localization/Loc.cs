using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace Moku.Localization;

internal static class Loc
{
	public sealed record Language(string Code, string Name, bool Shaped = false, bool RightToLeft = false);

	public static readonly IReadOnlyList<Language> Languages = new global::_003C_003Ez__ReadOnlyArray<Language>(new Language[21]
	{
		new Language("en", "English"),
		new Language("de", "Deutsch"),
		new Language("fr", "Français"),
		new Language("es", "Español"),
		new Language("pt-BR", "Português (Brasil)"),
		new Language("it", "Italiano"),
		new Language("nl", "Nederlands"),
		new Language("pl", "Polski"),
		new Language("cs", "Čeština"),
		new Language("uk", "Українська"),
		new Language("ru", "Русский"),
		new Language("tr", "Türkçe"),
		new Language("id", "Bahasa Indonesia"),
		new Language("vi", "Tiếng Việt"),
		new Language("th", "ไทย", Shaped: true),
		new Language("hi", "ह\u093fन\u094dद\u0940", Shaped: true),
		new Language("ar", "العربية", Shaped: true, RightToLeft: true),
		new Language("ja", "日本語"),
		new Language("ko", "한국어"),
		new Language("zh-Hans", "简体中文"),
		new Language("zh-Hant", "繁體中文")
	});

	private static Dictionary<string, string> _strings = new Dictionary<string, string>(StringComparer.Ordinal);

	private static bool _applied;

	public static Language Current { get; private set; } = Languages[0];

	public static int SampleCodepoint
	{
		get
		{
			switch (Current.Code)
			{
			case "ja":
				return 12354;
			case "ko":
				return 44032;
			case "zh-Hans":
				return 20013;
			case "zh-Hant":
				return 32321;
			case "th":
				return 3585;
			case "hi":
				return 2325;
			case "ar":
				return 1593;
			case "ru":
			case "uk":
				return 1046;
			case "vi":
				return 7840;
			default:
				return 65;
			}
		}
	}

	public static event Action? Changed;

	public static void Apply(string setting)
	{
		string code = ((string.IsNullOrWhiteSpace(setting) || setting == "auto") ? Detect() : setting);
		Language language = Languages.FirstOrDefault((Language l) => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase)) ?? Languages[0];
		if (!_applied || !(language.Code == Current.Code))
		{
			_applied = true;
			_strings = ((language.Code == "en") ? new Dictionary<string, string>(StringComparer.Ordinal) : Load(language.Code));
			Current = language;
			Loc.Changed?.Invoke();
		}
	}

	public static string T(string english)
	{
		if (!_strings.TryGetValue(english, out string value) || value.Length <= 0)
		{
			return english;
		}
		return value;
	}

	public static string T(string english, params object[] args)
	{
		try
		{
			return string.Format(CultureInfo.CurrentCulture, T(english), args);
		}
		catch (FormatException)
		{
			return string.Format(CultureInfo.CurrentCulture, english, args);
		}
	}

	// A count with its noun. English keys: `one` for exactly 1 ("1 file", or "{0} file"), `other` for every
	// other count ("{0} files"). A translation of `other` may list the language's CLDR forms joined by "|":
	// Russian and Ukrainian one|few|many («{0} файл|{0} файла|{0} файлов»: 1, 21 → файл; 2–4, 22 → файла;
	// 5–20, 11–14 → файлов), Polish one|few|many, Czech one|few|other, others one|other. A translation
	// without "|" (a count-free «Файлов: {0}») serves every count, and a translated `one` still serves 1.
	public static string Plural(int count, string one, string other)
	{
		if (_strings.Count == 0)
		{
			return T((count == 1) ? one : other, count);
		}
		string forms = T(other);
		if (forms.Contains('|'))
		{
			string[] parts = forms.Split('|');
			string form = parts[Math.Min(PluralForm(Current.Code, count), parts.Length - 1)];
			try
			{
				return string.Format(CultureInfo.CurrentCulture, form, count);
			}
			catch (FormatException)
			{
				return string.Format(CultureInfo.CurrentCulture, (count == 1) ? one : other, count);
			}
		}
		if (count == 1 && _strings.TryGetValue(one, out string? single) && single.Length > 0)
		{
			return T(one, count);
		}
		return T(other, count);
	}

	// The index of the CLDR plural form for a whole number: 0 one, 1 few (or other), 2 many.
	internal static int PluralForm(string language, int count)
	{
		int n = Math.Abs(count);
		int tens = n % 10;
		int hundreds = n % 100;
		bool fewEnding = tens >= 2 && tens <= 4 && (hundreds < 12 || hundreds > 14);
		switch (language)
		{
		case "ru":
		case "uk":
			if (tens == 1 && hundreds != 11)
			{
				return 0;
			}
			return fewEnding ? 1 : 2;
		case "pl":
			if (n == 1)
			{
				return 0;
			}
			return fewEnding ? 1 : 2;
		case "cs":
			if (n == 1)
			{
				return 0;
			}
			return (n >= 2 && n <= 4) ? 1 : 2;
		case "ja":
		case "ko":
		case "zh-Hans":
		case "zh-Hant":
		case "th":
		case "vi":
		case "id":
			return 0;
		default:
			return (n != 1) ? 1 : 0;
		}
	}

	private static string Detect()
	{
		CultureInfo currentUICulture = CultureInfo.CurrentUICulture;
		string name = currentUICulture.Name;
		if (name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
		{
			if (!name.Contains("Hant", StringComparison.OrdinalIgnoreCase) && !name.EndsWith("TW") && !name.EndsWith("HK") && !name.EndsWith("MO"))
			{
				return "zh-Hans";
			}
			return "zh-Hant";
		}
		if (name.StartsWith("pt", StringComparison.OrdinalIgnoreCase))
		{
			return "pt-BR";
		}
		string two = currentUICulture.TwoLetterISOLanguageName;
		if (!Languages.Any((Language l) => l.Code == two))
		{
			return "en";
		}
		return two;
	}

	private static Dictionary<string, string> Load(string code)
	{
		string name = "Moku.Localization.strings." + code + ".json";
		try
		{
			using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
			if (stream == null)
			{
				Log.Write("Language file missing: " + code);
				return new Dictionary<string, string>(StringComparer.Ordinal);
			}
			Dictionary<string, string> dictionary = JsonSerializer.Deserialize(stream, LocJsonContext.Default.DictionaryStringString);
			return (dictionary == null) ? new Dictionary<string, string>(StringComparer.Ordinal) : new Dictionary<string, string>(dictionary, StringComparer.Ordinal);
		}
		catch (Exception ex)
		{
			Log.Write("Language file unreadable (" + code + "): " + ex.Message);
			return new Dictionary<string, string>(StringComparer.Ordinal);
		}
	}
}
