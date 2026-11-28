using System.Collections.Generic;
using Moku.Core.Integrations;
using Moku.Scene;
using SkiaSharp;

namespace Moku.Services;

public sealed record NotificationItem(uint Id, string AppName, string AppUserModelId, string Title, string Body, SKImage? Icon, NoticeGlyph Glyph = NoticeGlyph.None, IReadOnlyList<string>? Lines = null, string PackageFamilyName = "")
{
	public IReadOnlyList<string> BodyLines => Lines ?? NoticeText.SplitLines(Body);

	public NoticeLaunch Launch => NoticeLaunch.For(AppUserModelId, PackageFamilyName);
}
