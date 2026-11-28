using System.IO;

namespace Moku.Core.Deck;

public sealed class DeckInputBlockedException : IOException
{
	public DeckInputBlockedException()
		: base("An admin window is in front")
	{
	}
}
