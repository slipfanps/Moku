using System;
using System.Linq;
using Moku.Services.Assistant;
using Xunit;

namespace Moku.Tests;

/// <summary>Moku's everyday offline talk, the «по одной?» family, dialogue chains and the 18+ switch.</summary>
[Collection("AssistantTalk")]
public class AssistantTalkPackTests
{
	private static readonly DateTime Evening = new DateTime(2026, 11, 22, 20, 0, 0);

	[Theory]
	[InlineData("thanks")]
	[InlineData("please")]
	[InlineData("night")]
	[InlineData("morning")]
	[InlineData("howareyou")]
	[InlineData("howru")]
	[InlineData("hello")]
	[InlineData("bye")]
	[InlineData("praise")]
	[InlineData("sorry")]
	[InlineData("allo")]
	[InlineData("doing")]
	[InlineData("cool")]
	[InlineData("like")]
	public void Every_everyday_case_has_about_fifty_distinct_short_lines(string key)
	{
		var lines = TalkPack.Lines(key);
		Assert.True(lines.Distinct().Count() >= 45, $"{key}: only {lines.Distinct().Count()} lines");
		Assert.All(lines, l => Assert.True(l.Length <= 160, $"too long: {l}"));
		Assert.All(lines, l => Assert.False(Comebacks.HasMat(l), $"mat in an everyday line: {l}"));
	}

	[Theory]
	[InlineData("кд", "howareyou")]
	[InlineData("Моку, как дела?", "howareyou")]
	[InlineData("чд", "doing")]
	[InlineData("чё делаешь", "doing")]
	[InlineData("алло", "allo")]
	[InlineData("моку, чё, по одной?", "pood")]
	[InlineData("по чайку", "pood")]
	[InlineData("покурим", "pood")]
	[InlineData("сгоняем за шавой", "pood")]
	[InlineData("ты клёвая", "cool")]
	[InlineData("ты мне нравишься", "like")]
	[InlineData("спс", "thanks")]
	[InlineData("споки", "night")]
	[InlineData("утречко", "morning")]
	[InlineData("привет", "hello")]
	[InlineData("извини", "sorry")]
	[InlineData("молодец", "praise")]
	public void Everyday_phrases_are_recognised(string text, string key)
	{
		Assert.Equal(key, TalkPack.Case(text));
		Assert.False(string.IsNullOrWhiteSpace(TalkPack.Answer(text, russian: true, Evening, sharpTongue: true)));
	}

	[Theory]
	[InlineData("перерыв")]
	[InlineData("отдохнём")]
	[InlineData("залипнем")]
	[InlineData("посмотрим что-нибудь")]
	[InlineData("включи музыку")]
	public void Break_commands_are_not_talk(string text)
	{
		Assert.Null(TalkPack.Case(text));
	}

	[Fact]
	public void Lines_do_not_repeat_back_to_back()
	{
		string last = "";
		for (int i = 0; i < 120; i++)
		{
			string line = TalkPack.Answer("спасибо", russian: true, Evening, sharpTongue: false)!;
			Assert.NotEqual(last, line);
			last = line;
		}
	}

	[Fact]
	public void Good_morning_in_the_afternoon_gets_a_joke()
	{
		string reply = TalkPack.Answer("доброе утро", russian: true, new DateTime(2026, 11, 22, 15, 0, 0), sharpTongue: false)!;
		Assert.DoesNotContain(reply, TalkPack.Lines("morning"));
	}

	[Fact]
	public void English_is_left_to_the_old_answers()
	{
		Assert.Null(TalkPack.Answer("thanks", russian: false, Evening, sharpTongue: false));
		Assert.False(string.IsNullOrWhiteSpace(SmallTalk.Answer("thanks", russian: false, Evening)));
	}

	[Theory]
	[InlineData("норм")]
	[InlineData("хорошо")]
	[InlineData("так себе")]
	[InlineData("устал")]
	public void How_are_you_then_an_answer_gets_a_reply_and_a_question(string answer)
	{
		TalkChain.Reset();
		DateTime now = DateTime.Now;
		Assert.NotNull(TalkPack.Answer("как дела", russian: true, now, sharpTongue: true));
		Assert.Equal("mood", TalkChain.Current);
		string? reply = TalkChain.Respond(answer, now.AddSeconds(5), sharpTongue: true);
		Assert.NotNull(reply);
		Assert.Contains("?", reply);
		TalkChain.Reset();
	}

	[Fact]
	public void A_keyword_starts_a_follow_up()
	{
		TalkChain.Reset();
		DateTime now = DateTime.Now;
		string? reply = TalkChain.Respond("у меня сессия", now, sharpTongue: true);
		Assert.NotNull(reply);
		Assert.Contains("?", reply);
		Assert.Equal("exams", TalkChain.Current);
		string? next = TalkChain.Respond("завалил матан", now.AddSeconds(10), sharpTongue: true);
		Assert.False(string.IsNullOrWhiteSpace(next));
		TalkChain.Reset();
	}

	[Fact]
	public void An_unknown_answer_inside_a_chain_never_gets_not_understood()
	{
		TalkChain.Reset();
		DateTime now = DateTime.Now;
		TalkChain.Respond("у меня сессия", now, sharpTongue: false);
		string? reply = TalkChain.Respond("фиолетовый жираф", now.AddSeconds(3), sharpTongue: false);
		Assert.NotNull(reply);
		Assert.DoesNotContain("не понял", reply);
		Assert.Null(TalkChain.Respond("фиолетовый жираф", now.AddSeconds(200), sharpTongue: false));
		TalkChain.Reset();
	}

	[Theory]
	[InlineData("да норм", TalkChain.Mood.Neutral)]
	[InlineData("никак", TalkChain.Mood.Evasive)]
	[InlineData("всё сложно", TalkChain.Mood.Evasive)]
	[InlineData("есть одна", TalkChain.Mood.Intrigue)]
	[InlineData("завалил", TalkChain.Mood.Negative)]
	[InlineData("сдал", TalkChain.Mood.Positive)]
	[InlineData("закрыл всё на автомате", TalkChain.Mood.Boast)]
	[InlineData("а у тебя", TalkChain.Mood.AskBack)]
	public void Student_answers_are_classified(string text, TalkChain.Mood mood)
	{
		Assert.Equal(mood, TalkChain.Classify(text));
	}

	[Fact]
	public void Pending_confirm_still_resolves_first()
	{
		PendingConfirm.Clear();
		PendingConfirm.Ask(new AssistantIntent(IntentKind.Shutdown), "Выключаем компьютер?", 100);
		Assert.True(PendingConfirm.TryResolve("да", 101, out AssistantIntent? run, out _));
		Assert.Equal(IntentKind.Shutdown, run!.Kind);
		PendingConfirm.Clear();
	}

	[Fact]
	public void Sharp_tongue_off_means_no_mat()
	{
		foreach (string group in Comebacks.Groups)
		{
			for (int i = 0; i < 20; i++)
			{
				Assert.False(Comebacks.HasMat(Comebacks.Reply(group, sharpTongue: false)));
			}
		}
		for (int i = 0; i < 60; i++)
		{
			Assert.False(Comebacks.HasMat(TalkPack.Answer("по пивку", russian: true, Evening, sharpTongue: false)!));
			Assert.False(Comebacks.HasMat(TalkJokes.Joke(sharpTongue: false)));
		}
		var off = new AssistantSettings { Banter = false };
		Assert.DoesNotContain("18+", Personas.SystemPrompt(off, profane: true));
		var on = new AssistantSettings { Banter = true };
		Assert.Contains("18+", Personas.SystemPrompt(on, profane: true));
		Assert.DoesNotContain("18+", Personas.SystemPrompt(on, profane: false));
	}

	[Fact]
	public void Distress_still_gets_the_caring_answer()
	{
		Assert.Equal("care", Banter.Match("я не хочу жить", sharpTongue: false));
		Assert.Contains("8-800-2000-122", Banter.Reply("care"));
		// Not taken by everyday talk or a chain first.
		Assert.Null(TalkPack.Case("я не хочу жить"));
	}

	[Fact]
	public void Local_talk_is_remembered_for_the_ai_and_mat_is_noticed()
	{
		TalkMemory.Clear();
		DateTime now = DateTime.Now;
		TalkMemory.Add("кд", "Норм, а у тебя?", now);
		Assert.False(TalkMemory.Profane("всё хорошо", now));
		TalkMemory.Add("да заебало всё", "Понимаю.", now);
		Assert.True(TalkMemory.Profane("и что", now));
		var lines = TalkMemory.Drain(now);
		Assert.Equal(4, lines.Count);
		Assert.True(lines[0].User);
		Assert.Empty(TalkMemory.Drain(now));
	}
}
