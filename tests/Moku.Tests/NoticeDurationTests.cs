using Moku.Core.Accessibility;
using Moku.Core.Integrations;
using Xunit;

namespace Moku.Tests;

/// <summary>How long a notice stays on the island: reading time, the Notification time floor, the cap.</summary>
public class NoticeDurationTests
{
	[Fact]
	public void ShortText_HoldsForTheNotificationTime()
	{
		// "Copied" is 6 characters: 1.5 + 0.36 s to read, so the 7 s setting decides.
		Assert.Equal(7f, NoticeDuration.ForText("Copied", "", 7f), 3);
		Assert.Equal(NoticeDuration.DefaultSeconds, NoticeDuration.ForChars(0, NoticeDuration.DefaultSeconds), 3);
	}

	[Fact]
	public void LongerText_HoldsForItsReadingTime()
	{
		// 1.5 s + 0.06 s a character.
		Assert.Equal(1.5f + 0.06f * 100, NoticeDuration.ForChars(100, 5f), 3);
		Assert.Equal(1.5f + 0.06f * 150, NoticeDuration.ForChars(150, 7f), 3);
	}

	[Fact]
	public void ReadingTime_StopsAtFifteenSeconds()
	{
		Assert.Equal(15f, NoticeDuration.ForChars(225, 7f), 3);
		Assert.Equal(15f, NoticeDuration.ForChars(5000, 7f), 3);
		Assert.Equal(15f, NoticeDuration.ForChars(5000, 2f), 3);
	}

	[Fact]
	public void Floor_AboveTheCap_Wins()
	{
		// A notice that asks for longer (a script's 30 s) is never cut to 15 s.
		Assert.Equal(30f, NoticeDuration.ForChars(10, 30f), 3);
	}

	[Fact]
	public void Floor_NotANumber_FallsBackToTheDefault()
	{
		Assert.Equal(NoticeDuration.DefaultSeconds, NoticeDuration.ForChars(0, float.NaN), 3);
		Assert.Equal(1.5f + 0.06f * 10, NoticeDuration.ForChars(10, -4f), 3);
	}

	[Fact]
	public void ForText_CountsTitleAndBody()
	{
		string title = new string('a', 40);
		string body = new string('b', 110);
		Assert.Equal(1.5f + 0.06f * 150, NoticeDuration.ForText(title, body, 2f), 3);
		Assert.Equal(NoticeDuration.ForChars(0, 4f), NoticeDuration.ForText(null, null, 4f), 3);
	}

	[Theory]
	[InlineData(null, 0)]
	[InlineData("", 0)]
	[InlineData("   ", 0)]
	[InlineData("Hi", 2)]
	[InlineData("  Hi  ", 2)]
	[InlineData("a b", 3)]
	[InlineData("a  \r\n  b", 3)]
	[InlineData("Встреча в 7", 11)]
	public void ReadableLength_CountsEachGapOnce(string? text, int expected)
	{
		Assert.Equal(expected, NoticeDuration.ReadableLength(text));
	}

	[Fact]
	public void KeepNoticesLonger_DoublesTheWholeHold()
	{
		float hold = NoticeDuration.ForChars(150, 7f);
		Assert.Equal(hold * 2f, AccessibilityPrefs.NoticeSeconds(hold, longer: true), 3);
		Assert.Equal(30f, AccessibilityPrefs.NoticeSeconds(NoticeDuration.ForChars(5000, 7f), longer: true), 3);
		Assert.Equal(hold, AccessibilityPrefs.NoticeSeconds(hold, longer: false), 3);
	}

	[Theory]
	[InlineData(5, 0, 7)]   // an older file's untouched default moves to the new one
	[InlineData(5, 1, 5)]   // a 5 chosen after the change stays
	[InlineData(9, 0, 9)]   // any other choice stays
	[InlineData(40, 0, 15)] // still clamped
	[InlineData(1, 1, 2)]
	public void Migrate_MovesOnlyTheOldDefault(int saved, int rule, int expected)
	{
		Assert.Equal(expected, NoticeDuration.Migrate(saved, rule));
	}

	[Fact]
	public void Settings_DefaultIsSevenSeconds_AndOldFilesMoveOnce()
	{
		Assert.Equal(7, new Settings().NotificationSeconds);
		Settings old = new Settings { NotificationSeconds = 5 }.Normalized();
		Assert.Equal(7, old.NotificationSeconds);
		Assert.Equal(NoticeDuration.Rule, old.NotificationTimeRule);
		// Once moved, a later 5 is the user's choice.
		Assert.Equal(5, (old with { NotificationSeconds = 5 }).Normalized().NotificationSeconds);
		Assert.Equal(12, new Settings { NotificationSeconds = 12 }.Normalized().NotificationSeconds);
	}
}
