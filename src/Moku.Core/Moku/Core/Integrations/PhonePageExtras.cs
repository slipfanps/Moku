using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Moku.Core.Integrations;

public sealed record PhonePageExtras(string PcName = "", string AccentHex = "", IReadOnlyList<string>? Clips = null)
{
	public static readonly PhonePageExtras None = new PhonePageExtras();

	[CompilerGenerated]
	private PhonePageExtras(PhonePageExtras original)
	{
		PcName = original.PcName;
		AccentHex = original.AccentHex;
		Clips = original.Clips;
	}
}
