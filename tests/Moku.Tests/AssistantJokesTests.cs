using System.Collections.Generic;
using System.Linq;
using Moku.Services.Assistant;
using Xunit;

namespace Moku.Tests;

/// <summary>Dark jokes (clean and 18+) and the comebacks to insults thrown at Moku.</summary>
public class AssistantJokesTests
{
	[Fact]
	public void DarkJokePoolsAreBigAndUnique()
	{
		Assert.True(DarkJokes.Salty.Length >= 150, $"Salty has {DarkJokes.Salty.Length}");
		Assert.True(DarkJokes.Clean.Length >= 15, $"Clean has {DarkJokes.Clean.Length}");
		Assert.Equal(DarkJokes.All.Count, DarkJokes.All.Distinct().Count());
		Assert.All(DarkJokes.All, j => Assert.False(string.IsNullOrWhiteSpace(j)));
		Assert.All(DarkJokes.All, j => Assert.True(DarkJokes.IsDark(j)));
	}

	[Fact]
	public void CleanJokesHaveNoMat()
	{
		Assert.All(DarkJokes.Clean, j => Assert.False(Comebacks.HasMat(j), j));
	}

	[Fact]
	public void SaltyJokesMostlySwear()
	{
		int swearing = DarkJokes.Salty.Count(Comebacks.HasMat);
		Assert.True(swearing >= DarkJokes.Salty.Length * 9 / 10, $"{swearing} of {DarkJokes.Salty.Length} have mat");
	}

	[Fact]
	public void SharpTongueDrawsMostlySalty()
	{
		HashSet<string> salty = new HashSet<string>(DarkJokes.Salty);
		int hits = 0;
		string? last = null;
		for (int i = 0; i < 200; i++)
		{
			string joke = DarkJokes.Next(true);
			if (salty.Contains(joke))
			{
				hits++;
			}
			last = joke;
		}
		Assert.NotNull(last);
		Assert.True(hits >= 160, $"{hits} of 200 were salty");
	}

	[Fact]
	public void SoftTongueDrawsOnlyClean()
	{
		HashSet<string> clean = new HashSet<string>(DarkJokes.Clean);
		for (int i = 0; i < 60; i++)
		{
			Assert.Contains(DarkJokes.Next(false), clean);
		}
		for (int i = 0; i < 60; i++)
		{
			Assert.False(Comebacks.HasMat(TalkJokes.Joke(false)));
		}
	}

	[Fact]
	public void ComebacksKnowManyPhrases()
	{
		Assert.True(Comebacks.PhraseCount >= 300, $"{Comebacks.PhraseCount} phrases");
		Assert.Equal(Comebacks.PhraseCount, Comebacks.Phrases.Distinct().Count());
	}

	[Theory]
	[InlineData("Да пошла ты нахуй!", Comebacks.Go)]
	[InlineData("пошла ты нахуй", Comebacks.Go)]
	[InlineData("Моку, иди в жопу", Comebacks.Go)]
	[InlineData("ты шоко-моко", Comebacks.Nickname)]
	[InlineData("Ты коко", Comebacks.Nickname)]
	[InlineData("ты, моку, коко", Comebacks.Nickname)]
	[InlineData("заткнись", Comebacks.ShutUp)]
	[InlineData("Заткнись уже, Моку!", Comebacks.ShutUp)]
	[InlineData("ты ебланка", Comebacks.Dumb)]
	[InlineData("тупая", Comebacks.Dumb)]
	[InlineData("сосни", Comebacks.Sexual)]
	[InlineData("ты тварь ёбаная", Comebacks.Rude)]
	public void MatchesInsults(string heard, string group)
	{
		Assert.Equal(group, Comebacks.Match(heard));
	}

	[Theory]
	[InlineData("поставь таймер на пять минут")]
	[InlineData("расскажи анекдот")]
	[InlineData("")]
	public void IgnoresOrdinaryPhrases(string heard)
	{
		Assert.Null(Comebacks.Match(heard));
	}

	[Fact]
	public void SoftRepliesHaveNoMat()
	{
		foreach (string group in Comebacks.Groups)
		{
			for (int i = 0; i < 30; i++)
			{
				string reply = Comebacks.Reply(group, false);
				Assert.False(string.IsNullOrWhiteSpace(reply));
				Assert.False(Comebacks.HasMat(reply), reply);
			}
		}
	}

	[Fact]
	public void SharpRepliesAreVariedAndNeverRepeatBackToBack()
	{
		foreach (string group in Comebacks.Groups)
		{
			List<string> replies = Enumerable.Range(0, 120).Select(_ => Comebacks.Reply(group, true)).ToList();
			Assert.True(replies.Distinct().Count() >= 15, $"{group}: {replies.Distinct().Count()} distinct");
			for (int i = 1; i < replies.Count; i++)
			{
				Assert.NotEqual(replies[i - 1], replies[i]);
			}
		}
	}
}
