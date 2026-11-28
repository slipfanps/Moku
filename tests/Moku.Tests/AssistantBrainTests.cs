using System;
using System.Linq;
using Moku.Services.Assistant;
using Xunit;

namespace Moku.Tests;

public class AssistantBrainTests
{
	[Theory]
	[InlineData("лабубу", "labubu")]
	[InlineData("хочу дубайский шоколад", "dubai")]
	[InlineData("огурцы дороже ананасов", "cucumbers")]
	[InlineData("возьми телефон детка", "toxis")]
	[InlineData("тралалело тралала", "brainrot")]
	[InlineData("тапай хомяка", "hamster")]
	[InlineData("купил биткоин", "crypto")]
	[InlineData("ретроградный меркурий", "astro")]
	[InlineData("джун сломал прод", "it")]
	[InlineData("опять понедельник", "monday")]
	[InlineData("у меня завтра экзамен", "exam")]
	[InlineData("бывшая написала", "ex")]
	[InlineData("он оставил меня на прочитанном", "ignore")]
	[InlineData("голосовое на пять минут", "voice-msg")]
	[InlineData("зашёл в рилсы", "tiktok")]
	[InlineData("я устал", "tired")]
	[InlineData("мне лень", "lazy")]
	[InlineData("замотивируй меня", "motivate")]
	[InlineData("я твой хозяин", "master")]
	[InlineData("ты холоп", "master")]
	[InlineData("хой", "hoy")]
	[InlineData("прожарь меня", "roast")]
	[InlineData("подбрось монетку", "coin")]
	[InlineData("брось кубик", "dice")]
	[InlineData("расскажи интересный факт", "fact")]
	[InlineData("загадай загадку", "riddle")]
	[InlineData("сделай комплимент", "compliment")]
	[InlineData("расскажи сказку", "tale")]
	[InlineData("ты следишь за мной", "privacy")]
	[InlineData("что думаешь про выборы", "politics")]
	public void PackTopicsAnswer(string text, string topic)
	{
		Assert.Equal(topic, Banter.Match(text, sharpTongue: true));
		string? text2 = Banter.Answer(text, sharpTongue: true);
		Assert.False(string.IsNullOrWhiteSpace(text2));
		Assert.DoesNotContain("{", text2);
	}

	[Theory]
	[InlineData("сколько будет два плюс два", "4")]
	[InlineData("сколько будет два плюс два умножить на три", "8")]
	[InlineData("посчитай сто разделить на четыре", "25")]
	[InlineData("сколько будет 7 на 8", "56")]
	[InlineData("сколько будет десять минус двадцать пять", "-15")]
	public void SpokenArithmetic(string text, string result)
	{
		string? text2 = Banter.Arithmetic(IntentParser.Normalize(text));
		Assert.NotNull(text2);
		Assert.Contains(result, text2);
	}

	[Fact]
	public void DivisionByZeroIsAJoke()
	{
		Assert.Contains("ноль", Banter.Arithmetic("сколько будет пять разделить на ноль"));
		Assert.Null(Banter.Arithmetic("сколько тебе лет"));
	}

	[Fact]
	public void ChoicesHaveAStableOpinion()
	{
		string? text = Banter.Answer("кофе или чай", sharpTongue: true);
		Assert.Contains("Кофе", text);
		string? a = Banter.Answer("что лучше пиво или квас", sharpTongue: true);
		string? b = Banter.Answer("что лучше пиво или квас", sharpTongue: true);
		Assert.NotNull(a);
		string winner = a!.Contains("Пиво") ? "Пиво" : "Квас";
		Assert.Contains(winner, b);
		Assert.Contains("Айфон", Banter.Answer("айфон или андроид", sharpTongue: true));
	}

	[Fact]
	public void YesNoAndOpinionsReadThePhrase()
	{
		Assert.False(string.IsNullOrWhiteSpace(Banter.Answer("стоит ли мне писать бывшей", sharpTongue: true)));
		Assert.False(string.IsNullOrWhiteSpace(Banter.Answer("сдам ли я сессию", sharpTongue: true)));
		Assert.Contains("свитер", Banter.Answer("как тебе мой новый свитер", sharpTongue: true));
		Assert.Contains("пиццу", Banter.Answer("ты любишь пиццу", sharpTongue: true));
		Assert.Null(Banter.Answer("как тебе вайбкодинг", sharpTongue: true, dynamicRules: false) is string s && s.Contains("{0}") ? s : null);
	}

	[Fact]
	public void FollowUpsKeepTheLastTopic()
	{
		Banter.Answer("опять понедельник", sharpTongue: true);
		string? text = Banter.Answer("почему", sharpTongue: true);
		Assert.False(string.IsNullOrWhiteSpace(text));
	}

	[Fact]
	public void SafeModeKeepsTheHarmlessBits()
	{
		Assert.Null(Banter.Answer("иди нахуй", sharpTongue: false));
		Assert.NotNull(Banter.Answer("подбрось монетку", sharpTongue: false));
		Assert.NotNull(Banter.Answer("сколько будет два плюс два", sharpTongue: false));
		Assert.Contains("8-800-2000-122", Banter.Answer("я не хочу жить", sharpTongue: false));
	}

	[Fact]
	public void TheBrainKnowsTwoHundredSituations()
	{
		int count = typeof(Banter).GetField("PackTopics", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null) is Array array ? array.Length : 0;
		int count2 = Banter.TopicKeys.Count();
		Assert.True(count + count2 >= 190, $"only {count + count2} topics");
	}
}
