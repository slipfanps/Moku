using System;
using System.Linq;

namespace Moku.Services.Assistant;

/// <summary>
/// Everything the Moku voice assistant remembers. Off by default; nothing listens until
/// <see cref="Enabled"/> is on and the models are on disk. API keys are stored DPAPI-protected
/// (<c>dpapi:…</c>, see <c>Configuration/Secret.cs</c>), never in clear text.
/// </summary>
public sealed record AssistantSettings
{
	public bool Enabled { get; set; }

	/// <summary>"hotkey", "word" or "both".</summary>
	public string Activation { get; set; } = "hotkey";

	/// <summary>Capture endpoint id; empty means the Windows default microphone.</summary>
	public string Microphone { get; set; } = "";

	/// <summary>"ru" or "en"; recognition and the spoken voice follow it.</summary>
	public string Language { get; set; } = "ru";

	/// <summary>Key from <see cref="LlmProviders.All"/>, or "none" for system commands only.</summary>
	public string Provider { get; set; } = "none";

	public string Model { get; set; } = "";

	/// <summary>Only for providers that need it (Yandex folder id, custom base URL for OpenAI-compatible).</summary>
	public string ProviderExtra { get; set; } = "";

	public string KeyOpenAi { get; set; } = "";

	public string KeyAnthropic { get; set; } = "";

	public string KeyGemini { get; set; } = "";

	/// <summary>Google Cloud (Gemini Enterprise Agent Platform) API key, DPAPI-protected like the others.</summary>
	public string KeyVertex { get; set; } = "";

	public string KeyOpenRouter { get; set; } = "";

	public string KeyYandex { get; set; } = "";

	public string KeyGigaChat { get; set; } = "";

	/// <summary>Persona preset key from <see cref="Personas.All"/>; "custom" uses <see cref="PersonaPrompt"/>.</summary>
	public string Persona { get; set; } = "moku";

	public string PersonaPrompt { get; set; } = "";

	/// <summary>One of <see cref="VoiceCatalog.Engines"/>; <see cref="Voice"/> is the voice id inside it.</summary>
	public string VoiceEngine { get; set; } = "onecore";

	/// <summary>ElevenLabs key (DPAPI). Yandex and OpenAI voices use the keys of the answer providers.</summary>
	public string KeyElevenLabs { get; set; } = "";

	/// <summary>OpenAI voice instructions ("warm, playful") or the Yandex emotion ("good", "neutral").</summary>
	public string VoiceStyle { get; set; } = "";

	/// <summary>A fantasy effect from <see cref="VoiceEffects.All"/>, or "none".</summary>
	public string VoiceEffect { get; set; } = "none";

	/// <summary>How strong the effect is, 0–100.</summary>
	public int VoiceEffectStrength { get; set; } = 70;

	/// <summary>The user's own RVC voice (<see cref="RvcVoices"/> id, a path under the voices folder), "" for none.</summary>
	public string RvcVoice { get; set; } = "";

	/// <summary>Semitones the RVC model shifts the voice by, −12…12 (a male TTS voice into a female model needs about +12).</summary>
	public int RvcPitch { get; set; }

	/// <summary>"auto" (GPU when PyTorch sees one) or "cpu".</summary>
	public string RvcDevice { get; set; } = "auto";

	/// <summary>The Applio folder RVC runs in, chosen by the user; "" means RVC is not set up.</summary>
	public string RvcApplio { get; set; } = "";

	/// <summary>SHA-256 of models the user allowed to load without the safe check, ';'-separated.</summary>
	public string RvcUnsafe { get; set; } = "";

	/// <summary>Speaking rate, 50–200 (% of normal).</summary>
	public int VoiceRate { get; set; } = 100;

	/// <summary>Pitch, 50–150 (% of normal).</summary>
	public int VoicePitch { get; set; } = 100;

	public bool SpeakAnswers { get; set; } = true;

	/// <summary>
	/// "Sharp tongue" (18+): snarky answers to provocations and slang, salty jokes, some swearing. Off by
	/// default: it is opt-in (a saved true stays true).
	/// </summary>
	public bool Banter { get; set; }

	/// <summary>OneCore voice display name ("Microsoft Irina"); empty picks the first voice of <see cref="Language"/>.</summary>
	public string Voice { get; set; } = "";

	/// <summary>"answer" (short spoken answer), "browser" (open results), "ask" (answer, then offer to open).</summary>
	public string SearchMode { get; set; } = "browser";

	/// <summary>"none", "tavily", "brave", "searxng".</summary>
	public string SearchProvider { get; set; } = "none";

	public string SearchKey { get; set; } = "";

	/// <summary>SearXNG base URL, e.g. http://localhost:8888.</summary>
	public string SearchUrl { get; set; } = "";

	/// <summary>"default", "chrome", "edge", "firefox", "yandex", "brave".</summary>
	public string Browser { get; set; } = "default";

	/// <summary>Chromium profile folder name for --profile-directory ("Default", "Profile 1").</summary>
	public string BrowserProfile { get; set; } = "";

	public bool BrowserNewWindow { get; set; }

	/// <summary>The animation: "satellite" (the logo pixel splits off the island), "matrix", "ring", "horizon", "string".</summary>
	public string Look { get; set; } = "satellite";

	/// <summary>Moku's colour in the animation: "accent" (theme accent; the logo blue when the accent is white), "provider" (the AI's tint) or "white".</summary>
	public string LookColor { get; set; } = "accent";

	/// <summary>How long an answer stays: "reading" (reading-speed timer), "pinned" (until closed) or "speaking" (only while it is read aloud).</summary>
	public string AnswerMode { get; set; } = "reading";

	/// <summary>Characters per second for the reading timer: 10, 14 or 18 (IReST mean ≈ 14.4).</summary>
	public int ReadingSpeed { get; set; } = 14;

	/// <summary>The answer does not close while the pointer is over it.</summary>
	public bool KeepUnderCursor { get; set; } = true;

	/// <summary>Lines shown before «More»: 4, 6 or 10.</summary>
	public int AnswerLines { get; set; } = 6;

	/// <summary>Keep the last exchanges in memory for follow-ups. Nothing is written to disk either way.</summary>
	public bool KeepHistory { get; set; }

	public bool FollowUp { get; set; } = true;

	public static readonly AssistantSettings Default = new AssistantSettings();

	/// <summary>
	/// The defaults with Moku's language taken from the UI language ("auto" means the language the UI
	/// actually shows). Moku speaks Russian and English; every other UI language gets English.
	/// </summary>
	public static AssistantSettings For(string? uiLanguage)
	{
		string text = ((string.IsNullOrEmpty(uiLanguage) || uiLanguage == "auto") ? Moku.Localization.Loc.Current.Code : uiLanguage);
		bool russian = text.StartsWith("ru", StringComparison.OrdinalIgnoreCase);
		AssistantSettings settings = new AssistantSettings
		{
			Language = (russian ? "ru" : "en"),
			VoiceDefaultRule = VoiceRule
		};
		if (!russian)
		{
			return settings;
		}
		return settings with
		{
			VoiceEngine = DefaultRuEngine,
			Voice = DefaultRuVoice
		};
	}

	/// <summary>Moku's Russian voice by default: TeraTTS «Наташа», lively and quick (the owner's pick, 22.11.2026).</summary>
	public const string DefaultRuEngine = VoiceCatalog.Tera;

	public const string DefaultRuVoice = "natasha";

	/// <summary><see cref="VoiceDefaultRule"/> once the Russian voice has moved to <see cref="DefaultRuVoice"/>.</summary>
	public const int VoiceRule = 1;

	/// <summary>
	/// 0 in settings saved before «Наташа» became the default: <see cref="Normalized"/> moves a Russian Moku to her
	/// once. Any voice picked after that is kept.
	/// </summary>
	public int VoiceDefaultRule { get; set; }

	public static readonly string[] Activations = new string[3] { "hotkey", "word", "both" };

	public static readonly string[] Looks = new string[5] { "satellite", "matrix", "ring", "horizon", "string" };

	public static readonly string[] LookColors = new string[3] { "accent", "provider", "white" };

	public static readonly string[] AnswerModes = new string[3] { "reading", "pinned", "speaking" };

	/// <summary>The first looks' ids, kept readable in old settings files.</summary>
	internal static string MapLook(string? look)
	{
		return look switch
		{
			"pixels" => "matrix",
			"drops" => "satellite",
			"edge" => "horizon",
			_ => look ?? "",
		};
	}

	public static readonly string[] SearchModes = new string[3] { "answer", "browser", "ask" };

	public static readonly string[] SearchProviders = new string[4] { "none", "tavily", "brave", "searxng" };

	public static readonly string[] Browsers = new string[6] { "default", "chrome", "edge", "firefox", "yandex", "brave" };

	public bool ListensForWord
	{
		get
		{
			if (Enabled)
			{
				if (!(Activation == "word"))
				{
					return Activation == "both";
				}
				return true;
			}
			return false;
		}
	}

	public bool UsesHotkey
	{
		get
		{
			if (Enabled)
			{
				if (!(Activation == "hotkey"))
				{
					return Activation == "both";
				}
				return true;
			}
			return false;
		}
	}

	public AssistantSettings Normalized()
	{
		AssistantSettings source = this;
		if (VoiceDefaultRule < VoiceRule)
		{
			source = ((Language == "en") ? this : (this with
			{
				VoiceEngine = DefaultRuEngine,
				Voice = DefaultRuVoice
			})) with
			{
				VoiceDefaultRule = VoiceRule
			};
		}
		return source.Core();
	}

	private AssistantSettings Core()
	{
		return this with
		{
			Activation = Pick(Activation, Activations),
			Microphone = Microphone ?? "",
			Language = ((Language == "en") ? "en" : "ru"),
			Provider = ((Provider != null && (Provider == "none" || LlmProviders.Find(Provider) != null)) ? Provider : "none"),
			Model = Model ?? "",
			ProviderExtra = ProviderExtra ?? "",
			KeyOpenAi = KeyOpenAi ?? "",
			KeyAnthropic = KeyAnthropic ?? "",
			KeyGemini = KeyGemini ?? "",
			KeyVertex = KeyVertex ?? "",
			KeyOpenRouter = KeyOpenRouter ?? "",
			KeyYandex = KeyYandex ?? "",
			KeyGigaChat = KeyGigaChat ?? "",
			Voice = Voice ?? "",
			Persona = ((Persona != null && Personas.Find(Persona) != null) ? Persona : "moku"),
			PersonaPrompt = PersonaPrompt ?? "",
			VoiceEngine = ((VoiceEngine != null && VoiceCatalog.Engines.Contains<string>(VoiceEngine, StringComparer.Ordinal)) ? VoiceEngine : VoiceCatalog.OneCore),
			KeyElevenLabs = KeyElevenLabs ?? "",
			VoiceStyle = VoiceStyle ?? "",
			VoiceEffect = ((VoiceEffect != null && VoiceEffects.Find(VoiceEffect) != null) ? VoiceEffect : "none"),
			VoiceEffectStrength = Math.Clamp(VoiceEffectStrength, 0, 100),
			RvcVoice = (RvcVoice ?? "").Trim(),
			RvcPitch = Math.Clamp(RvcPitch, -12, 12),
			RvcDevice = ((RvcDevice == "cpu") ? "cpu" : "auto"),
			RvcApplio = (RvcApplio ?? "").Trim(),
			RvcUnsafe = string.Join(";", (from h in (RvcUnsafe ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
				where h.Length == 64 && h.All(Uri.IsHexDigit)
				select h.ToLowerInvariant()).Distinct()),
			VoiceRate = Math.Clamp(VoiceRate, 50, 200),
			VoicePitch = Math.Clamp(VoicePitch, 50, 150),
			SearchMode = Pick(SearchMode, SearchModes),
			SearchProvider = Pick(SearchProvider, SearchProviders),
			SearchKey = SearchKey ?? "",
			SearchUrl = SearchUrl ?? "",
			Browser = Pick(Browser, Browsers),
			BrowserProfile = BrowserProfile ?? "",
			Look = Pick(MapLook(Look), Looks),
			LookColor = Pick(LookColor, LookColors),
			AnswerMode = Pick(AnswerMode, AnswerModes),
			ReadingSpeed = ((ReadingSpeed <= 11) ? 10 : ((ReadingSpeed >= 17) ? 18 : 14)),
			AnswerLines = ((AnswerLines <= 5) ? 4 : ((AnswerLines >= 8) ? 10 : 6))
		};
	}

	/// <summary>The stored (protected) key for a provider.</summary>
	public string StoredKey(string provider)
	{
		return provider switch
		{
			"openai" => KeyOpenAi,
			"anthropic" => KeyAnthropic,
			"gemini" => KeyGemini,
			"vertex" => KeyVertex,
			"openrouter" => KeyOpenRouter,
			"yandex" => KeyYandex,
			"gigachat" => KeyGigaChat,
			"elevenlabs" => KeyElevenLabs,
			_ => "",
		};
	}

	public AssistantSettings WithStoredKey(string provider, string stored)
	{
		return provider switch
		{
			"openai" => this with { KeyOpenAi = stored },
			"anthropic" => this with { KeyAnthropic = stored },
			"gemini" => this with { KeyGemini = stored },
			"vertex" => this with { KeyVertex = stored },
			"openrouter" => this with { KeyOpenRouter = stored },
			"yandex" => this with { KeyYandex = stored },
			"gigachat" => this with { KeyGigaChat = stored },
			"elevenlabs" => this with { KeyElevenLabs = stored },
			_ => this,
		};
	}

	private static string Pick(string? value, string[] allowed)
	{
		if (value != null && allowed.Contains<string>(value, StringComparer.Ordinal))
		{
			return value;
		}
		return allowed[0];
	}
}
