using Moku.Services.Assistant;
using Xunit;

namespace Moku.Tests;

public class AssistantHearingTests
{
	[Theory]
	[InlineData("моку сделай потише", false, "сделай потише")]
	[InlineData("мокко яркость пятьдесят", false, "яркость пятьдесят")]
	[InlineData("ноку яркость на пятьдесят", true, "яркость на пятьдесят")]
	[InlineData("ноко яркость на пятьдесят", true, "яркость на пятьдесят")]
	[InlineData("мог стоп", true, "стоп")]
	[InlineData("муку сделай погромче", true, "сделай погромче")]
	[InlineData("мокунахуй пошла", true, "нахуй пошла")]
	[InlineData("ноку", true, "")]
	[InlineData("но ка выключи звук", true, "выключи звук")]
	[InlineData("мако повтори", true, "повтори")]
	[InlineData("но как это сделать", true, "но как это сделать")]
	[InlineData("ноги болят", false, "ноги болят")]
	[InlineData("мог бы ты помочь", false, "мог бы ты помочь")]
	[InlineData("какая погода", true, "какая погода")]
	public void StripsTheNameAsItIsMisheard(string heard, bool startedWithWake, string expected)
	{
		Assert.Equal(expected, SpeechEngine.StripWake(heard, startedWithWake));
	}

	[Fact]
	public void OnlyMatchingLiveGuessesSkipTheWholePhraseModel()
	{
		AssistantIntent grammar = IntentParser.Parse("громкость пятьдесят", "ru");
		Assert.True(AssistantController.Agree(grammar, IntentParser.Parse("громкость на пятьдесят", "ru")));
		Assert.False(AssistantController.Agree(grammar, IntentParser.Parse("громкость на пятнадцать", "ru")));
		Assert.False(AssistantController.Agree(IntentParser.Parse("час", "ru"), IntentParser.Parse("чо с ебалом", "ru")));
		Assert.False(AssistantController.Agree(AssistantIntent.None, AssistantIntent.None));
	}

	[Fact]
	public void QuietPhrasesAreLiftedButNoiseIsNotBlownUp()
	{
		float[] quiet = new float[1000];
		quiet[10] = 0.05f;
		Assert.Equal(0.4f, SpeechEngine.Louder(quiet)[10], 3);
		float[] loud = new float[1000];
		loud[10] = 0.6f;
		Assert.Same(loud, SpeechEngine.Louder(loud));
		float[] tiny = new float[1000];
		tiny[10] = 0.01f;
		Assert.Equal(0.08f, SpeechEngine.Louder(tiny)[10], 3);
	}
}
