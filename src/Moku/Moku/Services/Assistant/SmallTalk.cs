using System;

namespace Moku.Services.Assistant;

/// <summary>
/// Offline answers for greetings, "who are you", "what can you do" and "how do I…". Help and how-to answers
/// are always local (an AI model would not know Moku's commands); greetings and chatter go to the chosen AI
/// when there is one, so they sound natural, and come from here when there is none.
/// </summary>
public static class SmallTalk
{
	private static readonly string[] JokesRu = new string[5] { "Программист ставит на тумбочку два стакана: с водой — если захочет пить, и пустой — если не захочет.", "Купил умную колонку. Теперь в доме два умных существа, и одно из них постоянно меня перебивает.", "— Моку, сделай потише. — Готово. — Я про соседей…", "Оптимист верит, что живёт в лучшем из миров. Пессимист боится, что так и есть. А я просто ставлю таймер на двадцать пять минут.", "Почему компьютер не голодает? Потому что у него всегда есть байты." };

	private static readonly string[] JokesEn = new string[3] { "I told my computer I needed a break. It started a five-minute timer.", "Why do programmers prefer dark mode? Because light attracts bugs.", "I'd tell you a UDP joke, but you might not get it." };

	/// <summary>True for topics answered here even when an AI is connected.</summary>
	public static bool AlwaysLocal(string topic)
	{
		if (!(topic == "help"))
		{
			return topic.StartsWith("howto:", StringComparison.Ordinal);
		}
		return true;
	}

	public static string Answer(string topic, bool russian, DateTime now)
	{
		if (!russian)
		{
			return topic switch
			{
				"greet" => "Hi! I'm Moku. What can I do for you?",
				"who" => "I'm Moku, the voice assistant in the brow above your screen. I handle sound, brightness, music, timers and reminders, and with an AI connected I answer questions too.",
				"howareyou" => "All good, ready when you are.",
				"thanks" => "You're welcome!",
				"bye" => "See you!",
				"here" => "Yes, I'm here.",
				"joke" => JokesEn[now.Second % JokesEn.Length],
				"creator" => "I was made for this app, to live in its brow.",
				"help" => "Try: \"quieter\", \"volume 30\", \"focus for 25 minutes\", \"remind me in an hour to call\", \"what's the weather\", \"open Telegram\". Connect an AI in settings and I'll answer questions too.",
				_ => "Ask me, for example: \"set the volume to 40\" or \"start a focus timer\".",
			};
		}
		string text = ((now.Hour < 5) ? "Доброй ночи" : ((now.Hour < 12) ? "Доброе утро" : ((now.Hour < 18) ? "Добрый день" : "Добрый вечер")));
		return topic switch
		{
			"greet" => text + "! Я Моку. Чем помочь?",
			"who" => "Я Моку — голосовой помощник в брови над экраном. Управляю звуком, яркостью, музыкой, таймером и напоминаниями, а с подключённой нейросетью отвечаю и на вопросы.",
			"howareyou" => "Всё отлично, жду команды. А у вас как?",
			"thanks" => "Всегда пожалуйста!",
			"bye" => "До встречи!",
			"here" => "Да, я здесь. Слушаю.",
			"joke" => JokesRu[now.Second % JokesRu.Length],
			"creator" => "Меня сделали для этого приложения, чтобы жить в его брови.",
			"help" => "Например: «тише», «чуть громче», «громкость тридцать», «фокус на двадцать пять минут», «сколько осталось», «напомни через час позвонить маме», «какая погода», «курс доллара», «открой телеграм», «сделай скриншот», «выключи экран». Можно и вместе: «потише и поставь фокус на час». С нейросетью отвечу на любые вопросы.",
			"howto:volume" => "Скажите «тише», «чуть громче», «намного громче» или точно: «громкость сорок», «убавь до двадцати».",
			"howto:brightness" => "Скажите «ярче», «чуть темнее» или «яркость семьдесят». На внешнем мониторе яркость меняется, если он поддерживает DDC/CI.",
			"howto:timer" => "Скажите «фокус на двадцать пять минут», «засеки десять минут» или «перерыв». Спросите «сколько осталось», а «стоп таймер» его остановит.",
			"howto:reminder" => "Скажите «напомни через двадцать минут позвонить маме», «напомни завтра в девять про встречу» или «поставь будильник на семь утра».",
			"howto:ai" => "Откройте настройки → Ассистент → «Нейросеть для вопросов». Ollama работает прямо на компьютере без ключа, YandexGPT и GigaChat — по ключу.",
			"howto:voice" => "Настройки → Ассистент → «Голос»: системные голоса Windows, голоса на компьютере (Piper, Supertonic, Silero) или облачные.",
			"howto:off" => "Чтобы прервать ответ, скажите «стоп», нажмите Esc или кликните по брови. Совсем выключить — главный переключатель в настройках ассистента.",
			"howto:app" => "Скажите «открой» и название: «открой телеграм», «открой загрузки», «открой ютуб».",
			"howto:screenshot" => "Скажите «сделай скриншот» — снимок всех мониторов попадёт в «Изображения» и на полку.",
			"howto:music" => "Скажите «пауза», «продолжи», «дальше», «назад» или «что играет».",
			"howto:nightlight" => "Скажите «включи ночной свет» или «выключи ночной свет»; для уведомлений — «не беспокоить».",
			"howto:wake" => "Скажите «Моку» и сразу команду, или нажмите горячую клавишу из настроек.",
			"howto:search" => "Скажите «найди» и что искать, например «найди рецепт борща». Где открывать результаты — в настройках ассистента.",
			_ => "Спросите, например: «громкость сорок» или «поставь фокус».",
		};
	}
}
