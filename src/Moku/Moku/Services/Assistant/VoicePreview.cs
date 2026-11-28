namespace Moku.Services.Assistant;

/// <summary>Why «Listen» cannot play the chosen voice right now.</summary>
internal enum PreviewBlock
{
	None,
	/// <summary>The voice's files are not on this PC yet: Listen starts the download and plays when it ends.</summary>
	Download,
	/// <summary>A cloud voice without its key.</summary>
	Key
}

/// <summary>
/// The settings page's «Listen». It must play the voice that is selected right now or say why it cannot:
/// before this, a voice that was not downloaded silently fell back to the Windows voice, so every pick
/// sounded the same.
/// </summary>
internal static class VoicePreview
{
	/// <summary>No wake word in the sample: the microphone hears the speaker and would cut the preview off.</summary>
	public const string SampleRu = "Привет! Вот так звучит мой голос. Громкость тридцать процентов, фокус на двадцать пять минут.";

	public const string SampleEn = "Hi! This is how I sound. The volume is at thirty percent.";

	public static PreviewBlock Blocker(VoiceOption voice, AssistantSettings settings)
	{
		if (VoiceCatalog.NeedsFiles(voice) && !VoiceStore.IsReady(voice))
		{
			return PreviewBlock.Download;
		}
		if (voice.Group == VoiceGroup.Cloud && settings.StoredKey(voice.Engine).Length == 0)
		{
			return PreviewBlock.Key;
		}
		return PreviewBlock.None;
	}
}
