using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Moku.Services.Assistant;

/// <summary>
/// Short offline dialogues for a Russian student (17–27): Moku asks something, reads the answer (positive,
/// negative, neutral, evasive, boastful, tired, a story, a yes or a no), reacts in kind and asks a follow-up,
/// several turns deep. A keyword in the answer (сессия, девушка, работа, игра…) switches the topic. The chain
/// forgets after 60 seconds of silence. Inside a chain an unknown answer gets a soft line and a new question,
/// never «не поняла» (unless an AI is connected: then it goes there, with the context).
/// </summary>
public static class TalkChain
{
	private sealed record Topic(string Key, Regex Start, Regex Hit, string[] Ask, string[] Pos, string[] Neg);

	private static readonly object Gate = new object();

	private static string _topic = "";

	private static int _depth;

	private static DateTime _at = DateTime.MinValue;

	public const double MemorySeconds = 60;

	private const int MaxDepth = 5;

	private static Regex R(string pattern)
	{
		return new Regex("(?<![\\p{L}\\d])(?:" + pattern + ")(?![\\p{L}\\d])", RegexOptions.CultureInvariant | RegexOptions.Compiled);
	}

	private static Regex Whole(string pattern)
	{
		return new Regex("^(?:" + pattern + ")$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
	}

	/// <summary>The topic Moku is in, or "" (for tests and the controller).</summary>
	public static string Current
	{
		get
		{
			lock (Gate)
			{
				return Alive(DateTime.Now) ? _topic : "";
			}
		}
	}

	private static bool Alive(DateTime now)
	{
		return _topic.Length > 0 && (now - _at).TotalSeconds <= MemorySeconds;
	}

	/// <summary>Moku just asked something (<paramref name="reply"/>) inside <paramref name="topic"/>.</summary>
	public static void Asked(string topic, string reply, DateTime now)
	{
		lock (Gate)
		{
			if (_topic != topic)
			{
				_depth = 0;
			}
			_topic = topic;
			_at = now;
		}
	}

	public static void Reset()
	{
		lock (Gate)
		{
			_topic = "";
			_depth = 0;
		}
	}

	// ───────────────────────────── reading the answer ─────────────────────────────

	public enum Mood { Unknown, Positive, Neutral, Negative, Tired, Evasive, Boast, Intrigue, Yes, No, AskBack, Story }

	private static readonly Regex AskBackRx = Whole("(а )?(ты|у тебя|ты как|у тебя как|а ты как|ты что|а ты что|сама как|а сама|ты сама|а у тебя что|а ты чем занималась|ты что делала|а ты что делала|а у тебя что нового|сама то как|а ты)");

	private static readonly Regex BoastRx = R("я (лучший|лучшая|красавчик|красавица|гений|король|королева|легенда|молодец|крут|крутой|крутая|машина|зверь)|изи|изично|легко|затащил\\w*|тащу|сдал\\w* на (отлично|пять|пятерку)|на автомате|автомат\\w*|закрыл\\w* (все|всё|сессию)|лучше всех|на изи|разнес\\w*|разъеб\\w*");

	private static readonly Regex IntrigueRx = R("есть одн(а|у)|есть один|есть кое кто|кое кто есть|нравится одн(а|у)|нравится один|влюбил\\w*|запал\\w* на|втрескал\\w*|краш\\w*|мутим|встречаюсь|встречаемся");

	private static readonly Regex TiredRx = R("устал\\w*|не выспал\\w*|спать хочу|хочу спать|сил нет|нет сил|вымотал\\w*|задолбал\\w*|выгорел\\w*|еле живой|еле живая|убитый|убитая|как овощ|никакущ\\w*");

	private static readonly Regex NegRx = R("плохо|хреново|херово|фигово|паршиво|ужасно|отстой|хуже некуда|так себе|не очень|грустно|печально|завалил\\w*|не сдал\\w*|пересдач\\w*|отчисл\\w*|поругал\\w*|расстал\\w*|бросил\\w*|бросила|кинул\\w*|бесит|достал\\w*|задрал\\w*|грущу|депрес\\w*|болею|заболел\\w*|уволили|нет денег|денег нет|на мели|пиздец|жопа|полный провал|провал|не получилось|облом\\w*|днище|кринж");

	private static readonly Regex PosRx = R("хорошо|отлично|супер|класс|классно|прекрасно|замечательно|здорово|кайф\\w*|шикарно|огонь|топ|збс|заебись|охуенно|ахуенно|круто|чудесно|великолепно|сдал\\w*|получилось|повезло|радуюсь|весело|кайфую|норм отлично|все отлично|всё отлично|лучше всех|счастлив\\w*|ура");

	private static readonly Regex NeutralRx = R("норм|нормально|нормас|нормуль|ничего|пойдет|сойдет|потихоньку|как обычно|по старому|живу|живой|средне|ровно|стабильно|ничего особенного|да так|так|терпимо|бывало и хуже|как всегда|ок|окей|в целом норм|да норм");

	private static readonly Regex EvasiveRx = R("не знаю|хз|без понятия|никак|неважно|не важно|не хочу (говорить|рассказывать|об этом)|не скажу|секрет|потом расскажу|потом|все сложно|всё сложно|сложно|отстань|не спрашивай|пофиг|похуй|какая разница|долгая история|забей|проехали|не твое дело|не твоё дело|ну такое");

	private static readonly Regex YesRx = Whole("да|ага|угу|ну да|конечно|канеш|конечно да|ес|йес|еще бы|ещё бы|естественно|а то|было дело|да было|ну было|да есть|есть");

	private static readonly Regex NoRx = Whole("нет|неа|не|не а|ноуп|не было|нету|ни разу|нифига|ничего подобного|вообще нет|не не|ну нет");

	/// <summary>How an answer sounds. Only the first rule that fits counts.</summary>
	public static Mood Classify(string heard)
	{
		string text = IntentParser.Normalize(heard);
		if (text.Length == 0)
		{
			return Mood.Unknown;
		}
		string bare = TalkPack.Strip(text, new string[] { "моку", "ну", "слушай", "короче", "вообще", "блин" });
		if (AskBackRx.IsMatch(bare) || AskBackRx.IsMatch(text))
		{
			return Mood.AskBack;
		}
		if (YesRx.IsMatch(bare))
		{
			return Mood.Yes;
		}
		if (NoRx.IsMatch(bare))
		{
			return Mood.No;
		}
		if (IntrigueRx.IsMatch(text))
		{
			return Mood.Intrigue;
		}
		if (BoastRx.IsMatch(text))
		{
			return Mood.Boast;
		}
		if (TiredRx.IsMatch(text))
		{
			return Mood.Tired;
		}
		if (EvasiveRx.IsMatch(text) && !NegRx.IsMatch(text.Replace("так себе", "")))
		{
			return Mood.Evasive;
		}
		if (NegRx.IsMatch(text) && !Regex.IsMatch(text, "не плохо|неплохо"))
		{
			return Mood.Negative;
		}
		if (PosRx.IsMatch(text) || Regex.IsMatch(text, "неплохо|не плохо"))
		{
			return Mood.Positive;
		}
		if (NeutralRx.IsMatch(text))
		{
			return Mood.Neutral;
		}
		if (text.Split(' ').Length >= 5)
		{
			return Mood.Story;
		}
		return Mood.Unknown;
	}

	// ───────────────────────────── topics ─────────────────────────────

	private static readonly Topic[] Topics = new Topic[]
	{
		new Topic("exams",
			R("у меня (сессия|экзамен\\w*|зач[её]т\\w*|долги|пересдач\\w*|контрольн\\w*)|сессия|сессию|экзамен\\w*|зач[её]т\\w*|завалил\\w*|пересдач\\w*|долг(и|ов) по|сдал\\w* (экзамен|зач[её]т|сессию|курсач)|курсач\\w*|диплом\\w*"),
			R("сесси\\w*|экзамен\\w*|зач[её]т\\w*|долг(и|ов)|пересдач\\w*|курсач\\w*|диплом\\w*|сдал\\w*|завалил\\w*|билет\\w*|коллоквиум\\w*"),
			new[] { "Сессия? Сколько ещё экзаменов осталось?", "Какой предмет самый страшный?", "Готовишься или надеешься на удачу?", "Долги есть или всё чисто?", "А препод там злой или нормальный?", "Билеты хоть все выучил или как всегда?" },
			new[] { "Сдал? Красава! Это надо отметить чаем.", "Вот это я понимаю, машина!", "Горжусь тобой, правда." },
			new[] { "Ох, сочувствую. Пересдача — это не конец света, честно.", "Бывает. Главное — не сдаваться. Ну, в смысле, сдавать.", "Отчислить тебя не дам. Морально поддержу." }),
		new Topic("crush",
			R("краш\\w*|есть одн(а|у)|нравится одн(а|у)|нравится один|влюбил\\w*|запал\\w* на|втрескал\\w*"),
			R("краш\\w*|нравится|влюбил\\w*|запал\\w*|симпати\\w*|красив\\w*|мила\\w*|мило|зовут"),
			new[] { "Ого! Как зовут?", "А она или он знает, что нравится тебе?", "Где познакомились?", "Писал уже первым или стесняешься?", "Красивая хоть? Или красивый?", "Ну и что дальше думаешь делать?" },
			new[] { "Ой, как мило! Я уже болею за вас.", "Вот это поворот. Я в восторге.", "Красота! Любовь — это лучше любого энергетика." },
			new[] { "Эх. Ничего, ещё встретишь кого-то лучше.", "Сердечко поболит и пройдёт. Я рядом.", "Её или его потеря, честно." }),
		new Topic("love",
			R("моя девушка|мой парень|с девушкой|с парнем|девушк\\w*|парн(ем|ю|я)|отношени\\w*|расстал\\w*|бросил\\w*|бросила|поругал\\w* с|свидани\\w*|на личном|личная жизнь|личной жизни"),
			R("девушк\\w*|парн(ем|ю|я|ень)|отношени\\w*|расстал\\w*|бросил\\w*|поругал\\w*|свидани\\w*|встречаемся|встречаюсь|любл\\w*|одна|один|свободн\\w*|личн\\w*"),
			new[] { "Что на личном?", "Давно вместе?", "Поругались или просто штиль?", "А свидание когда последнее было?", "Кто кого первым заметил?", "А ты сам счастлив в этом?" },
			new[] { "Ой, как хорошо! Берегите друг друга.", "Мило. Я прям за вас рада.", "Вот это я понимаю, личная жизнь в порядке." },
			new[] { "Ох. Помиритесь, если оно того стоит. А если нет — значит, к лучшему.", "Сочувствую. Хочешь, включу что-нибудь грустное, или наоборот?", "Отношения — сложная штука. Ты главное себя береги." }),
		new Topic("yesterday",
			R("вчера\\w*|на выходных был|вчера было"),
			R("вчера|тусил\\w*|гулял\\w*|сидел\\w*|играл\\w*|спал\\w*|смотрел\\w*|ходил\\w*|ездил\\w*"),
			new[] { "Что вчера делал?", "И как оно, было весело?", "С кем был?", "Во сколько вернулся, признавайся?", "А сегодня как после этого?" },
			new[] { "Звучит как отличный вечер!", "Вот это ты молодец, умеешь отдыхать.", "Завидую. Ну, по-доброму." },
			new[] { "Ну, вчера прошло, сегодня новый день.", "Бывают дни-неудачники. Вчерашний был из таких.", "Ничего, сегодня отыграемся." }),
		new Topic("party",
			R("вписк\\w*|туса\\w*|тусовк\\w*|тусил\\w*|вечеринк\\w*|днюх\\w*|клуб\\w*|отжигал\\w*"),
			R("вписк\\w*|тус\\w*|вечеринк\\w*|клуб\\w*|друз\\w*|народ\\w*|музык\\w*|танцевал\\w*"),
			new[] { "Вписка? Ну рассказывай, много народу было?", "И как, весело было?", "Кто самый отжигал?", "До утра сидели?", "Голова сегодня как?" },
			new[] { "Звучит как легендарная вписка!", "Вот это вы дали. Уважаю.", "Такие вечера запоминаются на годы." },
			new[] { "Скучная вписка — хуже пары по матану.", "Ну, не каждая туса огонь. Следующая будет лучше.", "Бывает. Главное, что дома и целый." }),
		new Topic("sleep",
			R("не выспал\\w*|спать хочу|хочу спать|не спал\\w*|спал весь день|весь день спал|проспал\\w*|бессонниц\\w*|лег в \\w+|лёг в \\w+|до утра не спал\\w*"),
			R("спал\\w*|сон|сна|выспал\\w*|проспал\\w*|бессонниц\\w*|кровать|подушк\\w*|лег|лёг|встал"),
			new[] { "Во сколько лёг вчера?", "Сколько часов поспал?", "Опять в телефоне до трёх сидел?", "А днём поспать получится?", "Сны хоть снились?" },
			new[] { "Выспался — это редкость и счастье.", "Спать весь день — это не лень, это восстановление.", "Сон — лучшая инвестиция, одобряю." },
			new[] { "Недосып — зло. Сегодня ляг пораньше, ладно?", "Ох. Двадцать минут дневного сна творят чудеса.", "Бессонница — гадость. Попробуй без экрана за час до сна." }),
		new Topic("classes",
			R("пар(ы|а|у)|на парах|с пар|прогулял\\w*|универ\\w*|лекци\\w*|семинар\\w*|практик\\w*|учеб\\w*|учусь"),
			R("пар(ы|а|у|ах)|лекци\\w*|семинар\\w*|универ\\w*|учеб\\w*|уч(усь|ился|илась|у)|прогулял\\w*|предмет\\w*|домашк\\w*|лаб\\w*"),
			new[] { "Сколько сегодня пар было?", "Прогулял хоть одну? Честно.", "Какой предмет самый скучный?", "Домашку много задали?", "А пары во сколько начинаются?" },
			new[] { "Отлично, учёба идёт!", "Молодец, ходишь. Уже лучше половины потока.", "Вот это прилежный студент." },
			new[] { "Скучные пары — это испытание на выживание.", "Ох, держись. Сессия всё окупит. Наверное.", "Прогулы бывают у всех, главное — не все подряд." }),
		new Topic("teachers",
			R("препод\\w*|преподаватель\\w*|преподша|лектор\\w*|куратор\\w*|декан\\w*"),
			R("препод\\w*|лектор\\w*|куратор\\w*|декан\\w*|валит|придирается|злой|злая|добрый|добрая"),
			new[] { "Препод опять зверствует?", "Что он сказал-то?", "А другие преподы нормальные?", "Он валит всех или только тебя?", "А ты что ему ответил?" },
			new[] { "Повезло с преподом, это редкость.", "Нормальный препод — это половина успеха.", "Вот бы все такие были." },
			new[] { "Классика. У каждого потока есть такой препод.", "Терпи, это всего лишь один семестр.", "Он просто сам не сдал свою сессию в своё время." }),
		new Topic("dorm",
			R("общаг\\w*|сосед\\w* по комнате|комендант\\w*|в общаге"),
			R("общаг\\w*|сосед\\w*|комнат\\w*|комендант\\w*|кухн\\w*|душ"),
			new[] { "Как в общаге, соседи нормальные?", "Кухню хоть не делите с тараканами?", "Соседи шумят по ночам?", "А комендант строгий?", "Кто у вас лучше всех готовит?" },
			new[] { "Повезло с соседями — это как джекпот.", "Общага — лучшие годы, все так говорят.", "Звучит уютно." },
			new[] { "Шумные соседи — испытание. Беруши спасают.", "Общага закаляет характер. Ты станешь сильнее.", "Держись. Это временно, а истории останутся." }),
		new Topic("job",
			R("подработк\\w*|на работе|на работу|работаю|работа|смен(а|у|ы)|начальник\\w*|босс\\w*|уволил\\w*|курьер\\w*|бариста|официант\\w*"),
			R("работ\\w*|смен\\w*|начальник\\w*|босс\\w*|уволил\\w*|зарплат\\w*|платят|график\\w*|клиент\\w*"),
			new[] { "Работаешь? Кем, если не секрет?", "Много платят хоть?", "Начальник нормальный?", "Как совмещаешь с учёбой?", "Сколько смен в неделю?" },
			new[] { "Работа нравится — это редкость. Супер!", "Молодец, сам себя обеспечиваешь.", "Вот это взрослый подход." },
			new[] { "Работа и учёба — это тяжело, я понимаю.", "Начальники бывают невыносимые. Держись.", "Найдёшь получше, я уверена." }),
		new Topic("money",
			R("стипух\\w*|стипенди\\w*|деньги|денег|бабки|бабок|на мели|зарплат\\w*|зп|в долг|долг\\w*"),
			R("деньг\\w*|денег|стипух\\w*|стипенди\\w*|бабк\\w*|бабок|зп|зарплат\\w*|потратил\\w*|копл\\w*|накопил\\w*"),
			new[] { "Стипуха пришла или опять задерживают?", "На что больше всего уходит?", "Копишь на что-то?", "До конца месяца дотянешь?", "А подработку искал?" },
			new[] { "Деньги есть — жизнь прекрасна!", "Красава, финансовый гений.", "Не трать всё на шаурму, хотя я пойму." },
			new[] { "Денег нет, но ты держишься. Классика.", "Доширак, гречка и вера в лучшее. Прорвёмся.", "Скоро стипуха, потерпи." }),
		new Topic("games",
			R("играю|игра(ю|л|ла)?|игр(у|ы|ах)|катк\\w*|дот\\w*|кс|контр\\w*|валорант\\w*|майнкрафт\\w*|геншин\\w*|стим\\w*|рейтинг\\w*|ммр|зарубил\\w*|рубил\\w*"),
			R("игр\\w*|катк\\w*|дот\\w*|кс|валорант\\w*|майнкрафт\\w*|геншин\\w*|рейтинг\\w*|ммр|ранг\\w*|тиммейт\\w*|слил\\w*|выиграл\\w*|проиграл\\w*"),
			new[] { "Во что сейчас рубишься?", "Ранг какой?", "Тиммейты нормальные попадаются?", "Сколько часов уже наиграл, страшно спросить?", "Выиграл хоть?" },
			new[] { "Красава, затащил!", "Вот это скилл. Уважаю.", "Победа — лучшее чувство после сданного экзамена." },
			new[] { "Тиммейты опять подвели? Классика.", "Слил — бывает. Попей воды и не тильтуй.", "Может, перерыв от игр? Тильт не лечится каткой." }),
		new Topic("series",
			R("сериал\\w*|смотрю|посмотрел\\w*|аниме|фильм\\w*|кино|сезон\\w*|серию|серии"),
			R("сериал\\w*|аниме|фильм\\w*|кино|сезон\\w*|сери(ю|я|и)|концовк\\w*|смотрел\\w*|смотрю"),
			new[] { "Что смотришь сейчас?", "Сколько сезонов уже?", "Концовка понравилась?", "Посоветуешь что-нибудь?", "За один вечер сколько серий осилил?" },
			new[] { "Звучит интересно, запомню.", "Хороший сериал — лучший вечер.", "Отличный выбор, у тебя вкус." },
			new[] { "Слили концовку? Бывает, сценаристы тоже люди.", "Скучный сериал — бросай без сожалений.", "Не зашло — ищем следующий." }),
		new Topic("gym",
			R("качалк\\w*|спортзал\\w*|зал(е|а)?|трениров\\w*|тренировк\\w*|спорт\\w*|бегаю|бег|пробежк\\w*|жму|качаюсь|фитнес\\w*"),
			R("качалк\\w*|зал\\w*|трениров\\w*|спорт\\w*|бег\\w*|пробежк\\w*|жм\\w*|кача\\w*|присед\\w*|кило|вес"),
			new[] { "Сколько раз в неделю ходишь?", "Что сегодня качал?", "Сколько жмёшь, признавайся?", "Тренер есть или сам?", "Мышцы болят после вчерашнего?" },
			new[] { "Красава! Спорт — это сила.", "Вот это дисциплина. Уважаю.", "Скоро будешь как скала." },
			new[] { "Пропустил — не страшно, главное — вернуться.", "Мышцы болят — значит, работают.", "Начни с малого, хотя бы десять отжиманий." }),
		new Topic("food",
			R("голодн\\w*|есть хочу|хочу есть|жрать хочу|поел\\w*|не ел\\w*|ужин\\w*|завтрак\\w*|обед\\w*|готовил\\w*|приготовил\\w*|доставк\\w*"),
			R("ел\\w*|еда|еду|поел\\w*|ужин\\w*|завтрак\\w*|обед\\w*|готов\\w*|доставк\\w*|пицц\\w*|шаурм\\w*|доширак\\w*|пельмен\\w*|макарон\\w*"),
			new[] { "Что ел сегодня?", "Сам готовишь или доставка?", "Какое твоё фирменное блюдо?", "Завтракал хоть?", "Что на ужин планируешь?" },
			new[] { "Вкусно звучит! Я бы попробовала, если б могла.", "Молодец, что ешь нормально.", "Шеф-повар растёт." },
			new[] { "Не ел? Это срочно надо исправить.", "Доширак — не еда, а крик о помощи. Шучу. Почти.", "Поешь нормально, мозгу нужно топливо." }),
		new Topic("parents",
			R("родител\\w*|мам(а|ой|е|у)|пап(а|ой|е|у)|предки|предков|родаки|бабушк\\w*|дедушк\\w*"),
			R("родител\\w*|мам\\w*|пап\\w*|предк\\w*|родак\\w*|бабушк\\w*|дедушк\\w*|семь\\w*|домой"),
			new[] { "Давно с родителями говорил?", "Ругаются или поддерживают?", "Домой часто ездишь?", "Мама знает, что ты не спишь по ночам?", "Скучаешь по дому?" },
			new[] { "Классно, когда семья поддерживает.", "Это ценно, береги это.", "Повезло тебе с родными." },
			new[] { "С родителями сложно бывает. Они просто переживают по-своему.", "Позвони маме, даже если поругались. Станет легче.", "Время всё сгладит, правда." }),
		new Topic("weekend",
			R("выходн\\w*|на выходных|в субботу|в воскресенье|планы на|какие планы"),
			R("выходн\\w*|суббот\\w*|воскресень\\w*|план\\w*|поеду|пойду|собираюсь|гулять|отдыхать"),
			new[] { "Какие планы на выходные?", "Будешь отдыхать или учиться?", "Куда-нибудь пойдёшь?", "С друзьями или один?", "Выспаться планируешь?" },
			new[] { "Классные планы! Я бы с тобой.", "Вот это выходные, завидую.", "Отдыхай как следует." },
			new[] { "Учёба на выходных — это больно. Держись.", "Ничего, отдых тоже можно запланировать.", "Тогда хотя бы один вечер — только для себя." }),
		new Topic("bored",
			R("скучно|мне скучно|скукота|скука|нечего делать|чем заняться|делать нечего"),
			R("скучно|скук\\w*|нечего|делать нечего|заняться"),
			new[] { "Скучно? Давай я спрошу: чем обычно спасаешься?", "Может, сериал, игра или прогулка?", "Что бы ты делал, если б было время и деньги?", "Когда последний раз было по-настоящему весело?" },
			new[] { "Вот, уже не скучно!", "Отличная идея, действуй.", "Видишь, со мной не соскучишься." },
			new[] { "Ну, скука — признак, что мозгу нужно новое.", "Скука — это отдых, просто непризнанный.", "Давай тогда загадку или анекдот? Скажи «расскажи анекдот»." }),
		new Topic("tired",
			R("я устал\\w*|устал\\w*|задолбал\\w*ся|вымотал\\w*|сил нет|нет сил|выгорел\\w*"),
			R("устал\\w*|вымотал\\w*|сил|выгорел\\w*|задолбал\\w*|отдохн\\w*"),
			new[] { "Устал? От учёбы или от людей?", "Когда последний раз нормально отдыхал?", "Может, перерыв? Скажи «перерыв», я засеку.", "Что больше всего вымотало?" },
			new[] { "Вот, правильно, отдыхать тоже надо.", "Отлично, береги себя.", "Ты заслужил отдых." },
			new[] { "Ох. Отдохни, мир подождёт.", "Это нормально — уставать. Ты не робот, в отличие от меня.", "Чай, тишина, двадцать минут без экрана. Попробуй." }),
		new Topic("annoyed",
			R("бесит|меня бесит|все бесит|всё бесит|раздражает|достало|задолбало|выбесил\\w*|злюсь|зол"),
			R("бесит|раздража\\w*|достал\\w*|задолбал\\w*|выбесил\\w*|зл\\w*"),
			new[] { "Что бесит? Рассказывай, я выслушаю.", "Кто тебя довёл?", "Это давно копится или сегодня прилетело?", "Хочешь, просто поною вместе с тобой?" },
			new[] { "Вот, выговорился — уже легче.", "Отлично, отпустило.", "Красава, держишься." },
			new[] { "Понимаю. Подыши, посчитай до десяти, а потом можно и поругаться.", "Бесит — это нормально. Главное, не держи в себе.", "Сочувствую. Хочешь, включу что-нибудь спокойное?" }),
	};

	/// <summary>Moku's own small talk for «а ты?», «а у тебя?».</summary>
	private static readonly string[] AboutMe = new string[]
	{
		"У меня всё хорошо, вишу, болтаю с тобой.",
		"Я? Сегодня считала пиксели и ждала тебя.",
		"У меня стабильно: громкость, таймеры, ты.",
		"Я в порядке. Мне главное, чтобы у тебя всё было хорошо.",
		"У меня на личном — Wi-Fi. Отношения стабильные.",
		"Я вчера весь вечер слушала, как гудит твой кулер. Романтика.",
		"У меня сессий нет, зато обновления бывают. Тоже стресс.",
	};

	private static readonly Dictionary<Mood, string[]> Universal = new Dictionary<Mood, string[]>
	{
		[Mood.Positive] = new[] { "Супер!", "Класс, рада за тебя!", "Вот это я понимаю!", "Отлично, так держать!", "Ура! Это надо запомнить.", "Огонь!", "Красота!" },
		[Mood.Neutral] = new[] { "Норм — это уже неплохо.", "Ну, стабильность — тоже признак мастерства.", "Понятно. Ровно, без драмы.", "Ничего — это тоже что-то.", "Принято. Тихий день — хороший день.", "Ясно. Бывает и так." },
		[Mood.Negative] = new[] { "Ох. Сочувствую.", "Эх, бывает. Я рядом.", "Обидно. Но это пройдёт.", "Блин. Держись, правда.", "Так себе новости. Обнимаю.", "Понимаю. Хочешь, поговорим?" },
		[Mood.Tired] = new[] { "Ох, ты бедный. Отдохни обязательно.", "Устал — значит, много сделал.", "Понимаю. Тебе бы поспать и чаю.", "Береги себя, ладно?", "Сил тебе. Ну, и сна." },
		[Mood.Evasive] = new[] { "Ладно, не хочешь — не говори.", "Всё сложно — самый честный статус.", "Понимаю, тайна. Уважаю.", "Окей, не буду допытываться.", "Хз — тоже ответ. Философский.", "Принято. Без подробностей." },
		[Mood.Boast] = new[] { "Ну ты красава, конечно!", "Скромность — не твоё, но заслужил.", "Ого, легенда!", "Вот это уровень. Горжусь.", "Король, без вопросов.", "Хвастун. Но милый." },
		[Mood.Intrigue] = new[] { "Ого! Интрига!", "Так-так-так, а вот с этого места подробнее.", "Ой, как интересно!", "Вот это поворот!" },
		[Mood.Yes] = new[] { "Ого! Рассказывай.", "Я так и знала.", "Ну вот, отлично.", "Ага, понятно." },
		[Mood.No] = new[] { "Понятно.", "Ну и ладно.", "Окей, значит, нет.", "Ясно, бывает." },
		[Mood.Story] = new[] { "Ничего себе.", "Вот это история.", "Интересно!", "Ого, понимаю.", "Вот как." },
		[Mood.Unknown] = new[] { "Понятно.", "Интересно.", "Ага, принято.", "Вот как.", "Запомню.", "Звучит любопытно." },
	};

	/// <summary>After «а у тебя как?»: an answer in kind and one more line that keeps it going.</summary>
	private static readonly Dictionary<Mood, string[]> MoodReply = new Dictionary<Mood, string[]>
	{
		[Mood.Positive] = new[] { "Супер! Что хорошего случилось?", "Отлично! Рассказывай, что порадовало?", "Класс! Чем займёшься дальше?", "Ура! Так и держать. Какие планы на вечер?" },
		[Mood.Neutral] = new[] { "Норм — это уже хорошо. Что сегодня делал?", "Стабильно, понятно. Что на личном?", "Ну, нормально — лучше, чем никак. Что нового?", "Ровно, без драм. А что на выходные?" },
		[Mood.Negative] = new[] { "Ох. Что случилось?", "Блин, сочувствую. Хочешь рассказать?", "Так себе — это плохо. Кто обидел?", "Эх. Что пошло не так?" },
		[Mood.Tired] = new[] { "Устал? Не выспался или загрузили?", "Ох. Тебе бы отдохнуть. Что вымотало?", "Понимаю. Когда последний раз нормально спал?" },
		[Mood.Evasive] = new[] { "Загадочно. Ну ладно, а что вчера делал?", "Понятно, не хочешь — не надо. Как учёба?", "Окей. Тогда скажи, что на выходные?" },
		[Mood.Boast] = new[] { "Ну ты звезда! Что такого сделал?", "Ого, король! Чем похвастаешься?" },
	};

	private static readonly string[] ReAsk = new string[] { "В смысле?", "И чем кончилось?", "А ты что?", "Да ладно. Рассказывай подробнее.", "И что дальше было?", "Погоди, а как так вышло?" };

	private static readonly string[] Closers = new string[]
	{
		"Ладно, не буду грузить вопросами. Если что — я тут.",
		"Хорошо поболтали. Зови, если что.",
		"Спасибо, что рассказал. Я рядом, если понадоблюсь.",
		"Всё, поняла. Ты молодец, держись.",
	};

	/// <summary>The questions Moku opens a new topic with when the old one ran dry.</summary>
	private static readonly string[] Openers = Topics.Where(t => t.Key is not ("bored" or "tired" or "annoyed")).Select(t => t.Ask[0]).ToArray();

	private static Topic? Find(string key)
	{
		return Topics.FirstOrDefault(t => t.Key == key);
	}

	/// <summary>A topic named in the phrase: the broad keywords inside a chain, a clear statement outside one.</summary>
	private static Topic? HitIn(string text, string except, bool inChain = true)
	{
		foreach (Topic t in Topics)
		{
			if (t.Key != except && (inChain ? t.Hit.IsMatch(text) : t.Start.IsMatch(text)))
			{
				return t;
			}
		}
		return null;
	}

	private static readonly Regex NotStatement = new Regex("^(посоветуй|расскажи|скажи|дай|покажи|включи|выключи|найди|открой|поставь|что|как|какой|какая|какое|какие|сколько|где|почему|зачем|ты|кто|когда|сделай|можешь|напомни|скинь|займи|одолжи|подкинь)( |$)", RegexOptions.CultureInvariant | RegexOptions.Compiled);

	private static readonly Regex AboutMeWords = new Regex("(^| )(я|у меня|меня|мне|мой|моя|мое|мои|сегодня|вчера|опять|снова)( |$)", RegexOptions.CultureInvariant | RegexOptions.Compiled);

	/// <summary>«у меня сессия», «завалил матан», «скучно»: something about the user, not a question or a command.</summary>
	private static bool Statement(string text)
	{
		return !NotStatement.IsMatch(text) && (AboutMeWords.IsMatch(text) || text.Split(' ').Length <= 3);
	}

	private static string Question(Topic t)
	{
		return TalkPick.FromBag("chain-ask-" + t.Key, t.Ask);
	}

	private static string NewQuestion(string except)
	{
		string[] pool = Openers.Where(q => Find(except)?.Ask.Contains(q) != true).ToArray();
		return TalkPick.FromBag("chain-open-" + except, pool.Length > 0 ? pool : Openers);
	}

	private static string Reaction(Mood mood, Topic? topic)
	{
		if (topic != null && TalkPick.Chance(0.6))
		{
			if (mood is Mood.Positive or Mood.Boast)
			{
				return TalkPick.FromBag("chain-pos-" + topic.Key, topic.Pos);
			}
			if (mood is Mood.Negative or Mood.Tired)
			{
				return TalkPick.FromBag("chain-neg-" + topic.Key, topic.Neg);
			}
		}
		return TalkPick.FromBag("chain-u-" + mood, Universal[mood]);
	}

	/// <summary>
	/// The next line of a dialogue, or null. Inside a live chain it always answers (unless
	/// <paramref name="softUnknown"/> is false and the answer is not understood — then null, for the AI);
	/// outside one it starts a chain only on a student keyword statement («у меня сессия», «бесит препод»).
	/// </summary>
	public static string? Respond(string heard, DateTime now, bool sharpTongue, bool softUnknown = true)
	{
		string text = IntentParser.Normalize(heard);
		if (text.Length == 0)
		{
			return null;
		}
		lock (Gate)
		{
			bool alive = Alive(now);
			if (!alive)
			{
				_topic = "";
				_depth = 0;
				Topic? start = Statement(text) ? HitIn(text, "", inChain: false) : null;
				if (start == null)
				{
					return null;
				}
				Mood m0 = Classify(text);
				string lead = m0 is Mood.Unknown or Mood.Story or Mood.Neutral ? "" : Reaction(m0, start) + " ";
				_topic = start.Key;
				_depth = 1;
				_at = now;
				return lead + Question(start);
			}
			Mood mood = Classify(text);
			Topic? current = Find(_topic);
			Topic? hit = HitIn(text, _topic) ?? (mood == Mood.Intrigue ? Find("crush") : null);
			_depth++;
			_at = now;
			if (mood == Mood.AskBack)
			{
				return TalkPick.FromBag("chain-me", AboutMe) + " " + (current != null ? Question(current) : NewQuestion(_topic));
			}
			if (mood == Mood.Unknown && hit == null && !softUnknown)
			{
				return null;
			}
			if (_topic == "mood" && hit == null && MoodReply.TryGetValue(mood, out string[]? kind))
			{
				_topic = "open";
				return TalkPick.FromBag("chain-mood-" + mood, kind);
			}
			if (hit != null)
			{
				_topic = hit.Key;
				_depth = Math.Min(_depth, MaxDepth - 2);
				return Reaction(mood, hit) + " " + Question(hit);
			}
			if (mood is Mood.Story or Mood.Unknown && text.Split(' ').Length >= 4 && TalkPick.Chance(0.35))
			{
				return TalkPick.FromBag("chain-reask", ReAsk);
			}
			if (_depth >= MaxDepth)
			{
				_topic = "";
				_depth = 0;
				return Reaction(mood, current) + " " + TalkPick.FromBag("chain-close", Closers);
			}
			if (current != null && mood is not (Mood.Evasive or Mood.No) && TalkPick.Chance(0.6))
			{
				return Reaction(mood, current) + " " + Question(current);
			}
			string next = NewQuestion(_topic);
			Topic? nextTopic = Topics.FirstOrDefault(t => t.Ask.Contains(next));
			if (nextTopic != null)
			{
				_topic = nextTopic.Key;
			}
			return Reaction(mood, current) + " " + next;
		}
	}
}

/// <summary>
/// The last few minutes of local talk (what the user said and what Moku answered offline), handed to the AI
/// when a phrase goes there, so it continues the same conversation instead of starting from zero.
/// </summary>
public static class TalkMemory
{
	public sealed record Line(DateTime At, bool User, string Text);

	private static readonly List<Line> Lines = new List<Line>();

	public const double KeepMinutes = 5;

	public static void Add(string heard, string reply, DateTime now)
	{
		lock (Lines)
		{
			Lines.Add(new Line(now, true, heard));
			Lines.Add(new Line(now, false, reply));
			Lines.RemoveAll(l => (now - l.At).TotalMinutes > KeepMinutes);
			while (Lines.Count > 16)
			{
				Lines.RemoveAt(0);
			}
		}
	}

	/// <summary>The recent lines, oldest first, and forgets them (they now live in the AI history).</summary>
	public static IReadOnlyList<Line> Drain(DateTime now)
	{
		lock (Lines)
		{
			Line[] recent = Lines.Where(l => (now - l.At).TotalMinutes <= KeepMinutes).ToArray();
			Lines.Clear();
			return recent;
		}
	}

	/// <summary>True when the recent talk or the new phrase has mat in it.</summary>
	public static bool Profane(string question, DateTime now)
	{
		if (Comebacks.HasMat(question))
		{
			return true;
		}
		lock (Lines)
		{
			return Lines.Any(l => (now - l.At).TotalMinutes <= KeepMinutes && Comebacks.HasMat(l.Text));
		}
	}

	public static void Clear()
	{
		lock (Lines)
		{
			Lines.Clear();
		}
	}
}
