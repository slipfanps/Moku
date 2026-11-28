using System.Linq;
using Moku.Services.Assistant;
using Xunit;

namespace Moku.Tests;

/// <summary>
/// A voice picked on the settings page must be the voice the speaker resolves: the page stores
/// (engine, id) and the speaker turns it back into a voice with Resolve. A miss there falls back to Windows
/// and every pick sounds the same.
/// </summary>
public class AssistantVoicePickTests
{
	[Theory]
	[InlineData(VoiceGroup.Local)]
	[InlineData(VoiceGroup.Cloud)]
	[InlineData(VoiceGroup.System)]
	public void EveryListedVoiceResolvesToItself(VoiceGroup group)
	{
		foreach (VoiceOption item in VoiceCatalog.InGroup(group, "ru"))
		{
			VoiceOption? voiceOption = VoiceCatalog.Find(item.Key, "ru");
			Assert.NotNull(voiceOption);
			Assert.Equal(item.Key, VoiceCatalog.Resolve(voiceOption!.Engine, voiceOption.Id, "ru").Key);
		}
	}

	[Fact]
	public void ListenSaysWhyAVoiceCannotPlay()
	{
		AssistantSettings settings = AssistantSettings.Default;
		VoiceOption voice = VoiceCatalog.Cloud.First(v => v.Engine == VoiceCatalog.OpenAi);
		Assert.Equal(PreviewBlock.Key, VoicePreview.Blocker(voice, settings));
		Assert.Equal(PreviewBlock.None, VoicePreview.Blocker(voice, settings.WithStoredKey("openai", "protected-key")));
		Assert.Equal(PreviewBlock.None, VoicePreview.Blocker(VoiceCatalog.Resolve(VoiceCatalog.OneCore, "", "ru"), settings));
		Assert.DoesNotContain("Моку", VoicePreview.SampleRu);
	}
}
