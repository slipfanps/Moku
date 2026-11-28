using System;

namespace Moku.Core.Integrations;

public sealed record CaptureItem(string Path, CaptureKind Kind, DateTime Taken)
{
	public bool IsVideo => Kind == CaptureKind.Recording;
}
