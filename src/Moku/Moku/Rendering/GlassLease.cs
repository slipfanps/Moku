using System;

namespace Moku.Rendering;

internal readonly struct GlassLease(DesktopBackdrop? owner, GlassBackdrop? picture) : IDisposable
{
	public GlassBackdrop? Picture { get; } = picture;

	public void Dispose()
	{
		owner?.Release(Picture);
	}
}
