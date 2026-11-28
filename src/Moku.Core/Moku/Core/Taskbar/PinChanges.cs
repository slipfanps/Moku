using System.Collections.Generic;

namespace Moku.Core.Taskbar;

public sealed record PinChanges(IReadOnlyList<string> Added, IReadOnlyList<string> Removed, IReadOnlyList<string> Seen)
{
	public bool Any
	{
		get
		{
			if (Added.Count <= 0)
			{
				return Removed.Count > 0;
			}
			return true;
		}
	}
}
