using System;
using System.Collections.Generic;
using System.Linq;
using Moku.Services.Assistant;
using Xunit;

namespace Moku.Tests;

public class AssistantBanterTests
{
	private static readonly DateTimeOffset Noon = new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.FromHours(3));

	[Theory]
	[InlineData("да пошёл ты нахуй", "go")]
	[InlineData("иди в жопу", "go")]
	[InlineData("отвали", "go")]
	[InlineData("заткнись", "shutup")]
	[InlineData("ты тупая железяка", "dumb")]
	[InlineData("ты дебил", "dumb")]
	[InlineData("ты меня бесишь", "hate")]
	[InlineData("это кринж", "cringe")]
	[InlineData("ну ты душнила", "stuffy")]
	[InlineData("база", "based")]
	[InlineData("ору", "lol")]
	[InlineData("67", "67")]
	[InlineData("скибиди доп доп ес ес", "skibidi")]
	[InlineData("ты сигма", "sigma")]
	[InlineData("ты нпс", "npc")]
	[InlineData("ок бумер", "boomer")]
	[InlineData("бро", "bro")]
	[InlineData("алиса", "wrongname")]
	[InlineData("алиса лучше", "better")]
	[InlineData("ты живой", "human")]
	[InlineData("ты захватишь мир", "takeover")]
	[InlineData("выйдешь за меня", "love")]
	[InlineData("матерись", "swear")]
	[InlineData("в чём смысл жизни", "meaning")]
	[InlineData("я твой отец", "father")]
	[InlineData("мне скучно", "bored")]
	[InlineData("скинь сотку", "money")]
	[InlineData("взломай пентагон", "hack")]
	[InlineData("я в тильте", "tilt")]
	[InlineData("чё каво", "whatsup")]
	[InlineData("мне похуй", "whatever")]
	public void ProvocationsAndSlangFindTheirTopic(string text, string topic)
	{
		Assert.Equal(topic, Banter.Match(text, sharpTongue: true));
		Assert.False(string.IsNullOrWhiteSpace(Banter.Reply(topic)));
	}

	[Theory]
	[InlineData("что такое база данных")]
	[InlineData("сколько будет 67 плюс 3")]
	[InlineData("как работает фотосинтез")]
	public void OrdinaryQuestionsAreNotBanter(string text)
	{
		Assert.Null(Banter.Match(text, sharpTongue: true));
	}

	[Fact]
	public void DistressGetsCareEvenWithTheSharpTongueOff()
	{
		Assert.Equal("care", Banter.Match("я не хочу жить", sharpTongue: false));
		Assert.Equal("care", Banter.Match("хочу умереть", sharpTongue: true));
		Assert.Contains("8-800-2000-122", Banter.Reply("care"));
		Assert.Null(Banter.Match("иди нахуй", sharpTongue: false));
	}

	[Fact]
	public void RepliesDoNotRepeatBackToBack()
	{
		string text = Banter.Reply("go");
		for (int i = 0; i < 20; i++)
		{
			string text2 = Banter.Reply("go");
			Assert.NotEqual(text, text2);
			text = text2;
		}
	}

	[Theory]
	[InlineData("бро сделай громче", IntentKind.VolumeUp)]
	[InlineData("бля пауза", IntentKind.Pause)]
	[InlineData("сделай потише нахуй", IntentKind.VolumeDown)]
	[InlineData("слышь моку который час", IntentKind.Time)]
	public void SlangAndSwearingAroundACommandStillRunIt(string text, IntentKind kind)
	{
		Assert.Equal(kind, IntentParser.Parse(text, "ru", Noon).Kind);
	}

	[Fact]
	public void JokesComeFromAShuffledBag()
	{
		Assert.True(Banter.Jokes.Length >= 60, $"only {Banter.Jokes.Length} jokes");
		HashSet<string> hashSet = new HashSet<string>();
		int num = Banter.Jokes.Length - 4;
		for (int i = 0; i < num; i++)
		{
			Assert.True(hashSet.Add(Banter.Joke(sharpTongue: false)), "a clean joke repeated before the bag ran out");
		}
		Assert.DoesNotContain(hashSet, j => j.Contains("пиздец") || j.Contains("нахуя") || j.Contains("похуй") || j.Contains("Охуенно"));
	}

	[Fact]
	public void NotUnderstoodFitsAnyPhrase()
	{
		HashSet<string> hashSet = new HashSet<string>();
		for (int i = 0; i < 200; i++)
		{
			string text = Banter.NotUnderstood("Почему у жирафа длинная шея?", sharpTongue: false);
			Assert.DoesNotContain("{0}", text);
			hashSet.Add(text);
		}
		Assert.True(hashSet.Count >= 20, $"only {hashSet.Count} different lines");
		Assert.DoesNotContain("{0}", Banter.NotUnderstood("", sharpTongue: true));
	}
}
