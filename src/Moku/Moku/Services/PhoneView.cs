using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Moku.Scene;

namespace Moku.Services;

internal sealed record PhoneView(PhoneShareState State, IReadOnlyList<ShelfItem> Shelf)
{
	public static readonly PhoneView Off = new PhoneView(PhoneShareState.Off, Array.Empty<ShelfItem>());

	[CompilerGenerated]
	private PhoneView(PhoneView original)
	{
		State = original.State;
		Shelf = original.Shelf;
	}
}
