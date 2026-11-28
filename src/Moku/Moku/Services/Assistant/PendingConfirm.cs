using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Services.Assistant;

/// <summary>
/// One question Moku asked and waits a yes or no for: «Выключаем компьютер?», «Открою Яндекс Музыку?».
/// The parser stays stateless; the host asks (<see cref="Ask"/>) and the controller offers every next phrase
/// to <see cref="TryResolve"/> before its usual routing. A reply that is neither yes nor no drops the question
/// and goes on as a normal command. After a confirmed shutdown a short grace window turns «отмена», «стоп»
/// or «не выключай» into the abort. Thread-safe.
/// </summary>
internal static class PendingConfirm
{
	internal enum Answer
	{
		Other,
		Yes,
		No
	}

	private sealed record Pending(AssistantIntent Action, string Question, double Until, bool Russian);

	private static readonly object Gate = new object();

	private static Pending? _pending;

	private static (AssistantIntent Abort, double Until)? _grace;

	/// <summary>Whether a preferred app named in a yes («да, только Spotify») is on this PC. Tests swap it.</summary>
	internal static Func<CatalogApp, bool> Installed { get; set; } = AppFinder.Installed;

	private static readonly HashSet<string> Fillers = new HashSet<string>(StringComparer.Ordinal)
	{
		"моку", "мока", "мокко", "мокку", "маку", "мокка", "пожалуйста", "плиз", "пж", "плз", "ну", "же", "уже", "блин", "бро", "братан", "короче", "слушай", "так", "вот",
		"please", "hey", "moku", "well", "just"
	};

	private static readonly HashSet<string> YesWords = new HashSet<string>(StringComparer.Ordinal)
	{
		"да", "ага", "угу", "ок", "окей", "окэй", "оке", "окей", "ok", "okay", "okey", "yes", "yeah", "yep", "yup", "sure", "еп", "ес", "есс", "йес", "йеп", "давай",
		"давайте", "делай", "сделай", "газ", "го", "гоу", "погнали", "поехали", "валяй", "жги", "конечно", "конешно", "канешно", "конечна", "естественно",
		"разумеется", "можно", "хочу", "хотим", "включай", "включи", "открывай", "открой", "врубай", "вруби", "запускай", "запусти", "выключай",
		"выключи", "вырубай", "хорошо", "ладно", "лады", "точно", "верно", "именно", "абсолютно", "несомненно", "безусловно", "обязательно", "вперед",
		"агась", "угусь", "of", "course", "absolutely", "definitely", "go", "do", "it"
	};

	private static readonly HashSet<string> NoWords = new HashSet<string>(StringComparer.Ordinal)
	{
		"нет", "неа", "нее", "не", "ноу", "no", "nope", "nah", "отмена", "отмени", "отменяй", "отбой", "стоп", "потом", "позже", "забей", "проехали", "нафиг",
		"нафик", "нахер", "никак", "отстань", "неохота", "неинтересно", "передумал", "передумала", "хватит", "cancel", "later", "never", "stop", "отказ"
	};

	private static readonly string[] YesPhrases = new string[]
	{
		"почему бы и нет", "почему бы нет", "а то", "еще бы", "а как же", "не против", "я не против", "не вопрос", "без проблем", "не откажусь",
		"само собой", "конечно да", "да конечно", "ну конечно", "of course", "go ahead", "do it", "why not", "sounds good", "yes please"
	};

	private static readonly string[] NoPhrases = new string[]
	{
		"не надо", "не хочу", "не сейчас", "не нужно", "не стоит", "ну нафиг", "в другой раз", "как нибудь потом", "не выключай", "не выключать",
		"не надо выключать", "не открывай", "не включай", "да нет", "не не", "no thanks", "not now", "don't", "do not"
	};

	/// <summary>Words between the yes and a preferred app: «да, только Spotify», «давай лучше в хроме».</summary>
	private static readonly HashSet<string> Connectors = new HashSet<string>(StringComparer.Ordinal)
	{
		"только", "лучше", "но", "а", "в", "во", "на", "через", "пусть", "хотя", "давай", "можно", "и", "там", "с", "из", "only", "but", "in", "on", "with", "rather"
	};

	/// <summary>Moku asked <paramref name="question"/>; a yes within <paramref name="ttlSeconds"/> runs <paramref name="action"/>.</summary>
	public static void Ask(AssistantIntent action, string question, double now, double ttlSeconds = 20)
	{
		bool russian = question.Any((char c) => (c >= 'а' && c <= 'я') || (c >= 'А' && c <= 'Я'));
		lock (Gate)
		{
			_pending = new Pending(action, question, now + ttlSeconds, russian);
		}
	}

	/// <summary>
	/// The answer to the pending question. True with <paramref name="run"/> set on a yes (run it and say its reply;
	/// <paramref name="reply"/> is empty), true with <paramref name="run"/> null and a short <paramref name="reply"/>
	/// on a no. False when nothing is pending, it expired, or the phrase is neither (the question is dropped then).
	/// </summary>
	public static bool TryResolve(string heard, double now, out AssistantIntent? run, out string reply)
	{
		run = null;
		reply = "";
		lock (Gate)
		{
			Pending? pending = _pending;
			if (pending != null && now > pending.Until)
			{
				_pending = null;
				pending = null;
			}
			if (pending == null)
			{
				// Right after a confirmed shutdown: «отмена», «стоп», «не выключай» stop it.
				if (_grace.HasValue && now <= _grace.Value.Until && Classify(heard, out _) == Answer.No)
				{
					run = _grace.Value.Abort;
					_grace = null;
					return true;
				}
				if (_grace.HasValue && now > _grace.Value.Until)
				{
					_grace = null;
				}
				return false;
			}
			_pending = null;
			string rest;
			switch (Classify(heard, out rest))
			{
			case Answer.Yes:
				run = Prefer(pending.Action, rest);
				return true;
			case Answer.No:
				reply = NoReply(pending.Action.Kind, pending.Russian);
				return true;
			default:
				return false;
			}
		}
	}

	/// <summary>After a shutdown was scheduled: for <paramref name="seconds"/> a «no» word runs <paramref name="abort"/>.</summary>
	internal static void Grace(AssistantIntent abort, double now, double seconds)
	{
		lock (Gate)
		{
			_grace = (abort, now + seconds);
		}
	}

	internal static bool IsPending(double now)
	{
		lock (Gate)
		{
			return _pending != null && now <= _pending.Until;
		}
	}

	internal static void Clear()
	{
		lock (Gate)
		{
			_pending = null;
			_grace = null;
		}
	}

	/// <summary>
	/// Yes, no or neither, after normalising (case, ё, punctuation, «моку», «да да да»). <paramref name="rest"/> is
	/// what follows the yes («только spotify»), for a preferred app. A yes followed by an unrelated request
	/// («да, кстати, какая погода») is neither, so a shutdown can never ride on it.
	/// </summary>
	internal static Answer Classify(string heard, out string rest)
	{
		rest = "";
		List<string> list = new List<string>();
		foreach (string item in IntentParser.Normalize(heard).Split(' ', StringSplitOptions.RemoveEmptyEntries))
		{
			if (!Fillers.Contains(item) && (list.Count == 0 || list[^1] != item))
			{
				list.Add(item);
			}
		}
		if (list.Count == 0)
		{
			return Answer.Other;
		}
		string text = string.Join(' ', list);
		string? text2 = YesPhrases.FirstOrDefault((string p) => text == p || text.StartsWith(p + " ", StringComparison.Ordinal));
		if (text2 != null)
		{
			return YesWithRest(list.Skip(text2.Split(' ').Length).ToList(), out rest);
		}
		if (NoPhrases.Any((string p) => text == p || text.StartsWith(p + " ", StringComparison.Ordinal)))
		{
			return Answer.No;
		}
		if (NoWords.Contains(list[0]))
		{
			if (list.Count > 4)
			{
				return Answer.Other;
			}
			return Answer.No;
		}
		if (YesWords.Contains(list[0]))
		{
			if (list.Contains("нет") || text.Contains(" не надо", StringComparison.Ordinal) || text.Contains(" не хочу", StringComparison.Ordinal) || text.Contains(" не сейчас", StringComparison.Ordinal))
			{
				return Answer.No;
			}
			int num = 0;
			while (num < list.Count && YesWords.Contains(list[num]))
			{
				num++;
			}
			return YesWithRest(list.Skip(num).ToList(), out rest);
		}
		return Answer.Other;
	}

	/// <summary>A yes may carry only more yes words, or a preferred app («только spotify»); anything else is neither.</summary>
	private static Answer YesWithRest(List<string> words, out string rest)
	{
		rest = "";
		int i = 0;
		while (i < words.Count && (Connectors.Contains(words[i]) || YesWords.Contains(words[i])))
		{
			i++;
		}
		if (i >= words.Count)
		{
			return Answer.Yes;
		}
		string text = string.Join(' ', words.Skip(i));
		if (AppCatalog.Find(text) != null)
		{
			rest = text;
			return Answer.Yes;
		}
		return Answer.Other;
	}

	/// <summary>«да, только Spotify»: the offered action with the named app instead, when it fits and is installed.</summary>
	private static AssistantIntent Prefer(AssistantIntent action, string rest)
	{
		if (rest.Length == 0)
		{
			return action;
		}
		CatalogApp? catalogApp = AppCatalog.Find(rest);
		if (catalogApp == null)
		{
			return action;
		}
		bool flag;
		try
		{
			flag = catalogApp.Is(AppTraits.Site) || Installed(catalogApp);
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: preferred app check failed: " + ex.Message);
			flag = false;
		}
		if (!flag)
		{
			return action;
		}
		if (action.Kind == IntentKind.PlayInApp && catalogApp.PlaysMedia)
		{
			return action with
			{
				Text = catalogApp.Id
			};
		}
		if (action.Kind == IntentKind.OpenApp)
		{
			if (catalogApp.Is(AppTraits.Browser) && catalogApp.Id != "browser")
			{
				return action with
				{
					Query = catalogApp.Id
				};
			}
			if (catalogApp.Is(AppTraits.Video) || catalogApp.Is(AppTraits.Site))
			{
				return action with
				{
					Text = catalogApp.Id
				};
			}
		}
		return action;
	}

	private static string NoReply(IntentKind kind, bool russian)
	{
		return kind switch
		{
			IntentKind.Shutdown => russian ? "Ок, не выключаю." : "OK, I won't shut down.",
			IntentKind.PlayInApp or IntentKind.OpenApp => russian ? "Ладно, в другой раз." : "OK, maybe later.",
			_ => russian ? "Хорошо, не буду." : "OK, I won't.",
		};
	}
}
