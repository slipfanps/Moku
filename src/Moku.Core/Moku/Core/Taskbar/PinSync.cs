using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Taskbar;

public static class PinSync
{
	public static PinChanges Changes(IReadOnlyCollection<string>? seen, IReadOnlyList<string> windowsNow, IReadOnlyCollection<string> onBar)
	{
		HashSet<string> before = new HashSet<string>((IEnumerable<string>)(((object)seen) ?? ((object)Array.Empty<string>())), StringComparer.OrdinalIgnoreCase);
		HashSet<string> now = new HashSet<string>(windowsNow, StringComparer.OrdinalIgnoreCase);
		HashSet<string> bar = new HashSet<string>(onBar, StringComparer.OrdinalIgnoreCase);
		string[] added = windowsNow.Where((string p) => !before.Contains(p) && !bar.Contains(p)).ToArray();
		string[] removed = before.Where((string p) => !now.Contains(p) && bar.Contains(p)).ToArray();
		return new PinChanges(added, removed, new _003C_003Ez__ReadOnlyArray<string>(windowsNow.ToArray()));
	}
}
