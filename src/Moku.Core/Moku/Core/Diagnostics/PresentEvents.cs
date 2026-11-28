using System;

namespace Moku.Core.Diagnostics;

public static class PresentEvents
{
	public static readonly Guid Dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");

	public static readonly Guid D3D9 = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");

	public const ushort DxgiPresentStart = 42;

	public const ushort D3D9PresentStart = 1;

	public static bool IsPresentStart(Guid provider, ushort eventId)
	{
		if (eventId != 42 || !(provider == Dxgi))
		{
			if (eventId == 1)
			{
				return provider == D3D9;
			}
			return false;
		}
		return true;
	}
}
