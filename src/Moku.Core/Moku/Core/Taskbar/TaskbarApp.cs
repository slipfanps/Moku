using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Taskbar;

public sealed record TaskbarApp(string AppKey, string Name, string? LaunchPath, IReadOnlyList<TaskWindow> Windows, bool IsPinned)
{
	public bool IsRunning => Windows.Count > 0;

	public bool IsActive => Windows.Any((TaskWindow w) => w.IsActive);

	public bool IsFlashing => Windows.Any((TaskWindow w) => w.IsFlashing);

	public TaskProgress Progress => TaskProgress.Of(Windows);
}
