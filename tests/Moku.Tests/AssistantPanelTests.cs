using Moku.Services.Assistant;
using Xunit;

namespace Moku.Tests;

/// <summary>The answer card's clock and the animation settings (moku-anim-spec.md §4–5).</summary>
public class AssistantPanelTests
{
	[Theory]
	[InlineData("pixels", "matrix")]
	[InlineData("drops", "satellite")]
	[InlineData("edge", "horizon")]
	[InlineData("ring", "ring")]
	[InlineData("string", "string")]
	[InlineData(null, "satellite")]
	public void OldLooksMapToTheNewOnes(string? saved, string expected)
	{
		Assert.Equal(expected, new AssistantSettings { Look = saved! }.Normalized().Look);
	}

	[Fact]
	public void DefaultsAreTheSpecs()
	{
		AssistantSettings s = new AssistantSettings().Normalized();
		Assert.Equal("satellite", s.Look);
		Assert.Equal("accent", s.LookColor);
		Assert.Equal("reading", s.AnswerMode);
		Assert.Equal(14, s.ReadingSpeed);
		Assert.True(s.KeepUnderCursor);
		Assert.Equal(6, s.AnswerLines);
		Assert.False(s.Banter);
		Assert.Equal(18, new AssistantSettings { ReadingSpeed = 25 }.Normalized().ReadingSpeed);
		Assert.Equal(4, new AssistantSettings { AnswerLines = 1 }.Normalized().AnswerLines);
	}

	[Theory]
	[InlineData("ru", "ru")]
	[InlineData("ru-RU", "ru")]
	[InlineData("en", "en")]
	[InlineData("de", "en")]
	public void MokuSpeaksTheUiLanguage(string ui, string expected)
	{
		Assert.Equal(expected, AssistantSettings.For(ui).Language);
	}

	[Fact]
	public void TheCardStaysLongEnoughToRead()
	{
		AssistantSettings s = new AssistantSettings();
		string shortText = "Громкость 30%.";
		string longText = new string('а', 700);
		// Not spoken: clamp(1.5 + n/14, 5, 30).
		Assert.Equal(5.0, AssistantController.HoldSeconds(shortText, error: false, spoken: false, s));
		Assert.Equal(30.0, AssistantController.HoldSeconds(longText, error: false, spoken: false, s));
		Assert.Equal(1.5 + 140.0 / 14.0, AssistantController.HoldSeconds(new string('а', 140), error: false, spoken: false, s), 3);
		// Spoken: the hold after the voice is clamp(0.6·T, 5, 15).
		Assert.Equal(5.0, AssistantController.HoldSeconds(shortText, error: false, spoken: true, s));
		Assert.Equal(15.0, AssistantController.HoldSeconds(longText, error: false, spoken: true, s));
		Assert.Equal(0.6 * (1.5 + 140.0 / 14.0), AssistantController.HoldSeconds(new string('а', 140), error: false, spoken: true, s), 3);
		// Errors: clamp(T, 6, 12).
		Assert.Equal(6.0, AssistantController.HoldSeconds(shortText, error: true, spoken: false, s));
		Assert.Equal(12.0, AssistantController.HoldSeconds(longText, error: true, spoken: false, s));
		// «Until I close it» and «Only while it speaks».
		Assert.True(double.IsPositiveInfinity(AssistantController.HoldSeconds(shortText, error: false, spoken: true, new AssistantSettings { AnswerMode = "pinned" })));
		Assert.Equal(1.2, AssistantController.HoldSeconds(longText, error: false, spoken: true, new AssistantSettings { AnswerMode = "speaking" }));
		// A slower reader gets more time.
		Assert.True(AssistantController.HoldSeconds(new string('а', 200), error: false, spoken: false, new AssistantSettings { ReadingSpeed = 10 }) > AssistantController.HoldSeconds(new string('а', 200), error: false, spoken: false, s));
	}
}
