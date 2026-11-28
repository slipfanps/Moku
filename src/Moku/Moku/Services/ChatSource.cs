using Moku.Core.Integrations;

namespace Moku.Services;

public readonly record struct ChatSource(ChatPlatform Platform, string Channel, ChatStatus Status, string Detail = "")
{
	public static ChatSource Off(ChatPlatform platform)
	{
		return new ChatSource(platform, "", ChatStatus.Off);
	}
}
