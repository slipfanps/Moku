using System.Collections.Generic;

namespace Moku.Core.Rules;

public sealed class HiddenPointer
{
	public const double FreeShare = 0.9;

	public const int MaxRemembered = 32;

	private readonly HashSet<int> _holdsInPlay = new HashSet<int>();

	private readonly Queue<int> _order = new Queue<int>();

	public static bool Confined(int clipWidth, int clipHeight, int screenWidth, int screenHeight)
	{
		if (!((double)clipWidth < (double)screenWidth * 0.9))
		{
			return (double)clipHeight < (double)screenHeight * 0.9;
		}
		return true;
	}

	public bool IsPersons(int gamePid, bool confined)
	{
		if (gamePid == 0)
		{
			return false;
		}
		if (!confined)
		{
			return _holdsInPlay.Contains(gamePid);
		}
		if (_holdsInPlay.Add(gamePid))
		{
			_order.Enqueue(gamePid);
			if (_order.Count > 32)
			{
				_holdsInPlay.Remove(_order.Dequeue());
			}
		}
		return false;
	}
}
