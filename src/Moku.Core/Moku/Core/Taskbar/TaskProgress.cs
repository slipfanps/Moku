using System;
using System.Collections.Generic;

namespace Moku.Core.Taskbar;

public readonly record struct TaskProgress(TaskProgressKind Kind, float Fraction)
{
	public static readonly TaskProgress None;

	public const int Full = 65534;

	private const int Indeterminate = 1;

	private const int Normal = 2;

	private const int Error = 4;

	private const int Paused = 8;

	public static TaskProgress From(int flags, int value)
	{
		float fraction = (float)(int)MathF.Round((float)Math.Clamp(value, 0, 65534) * 100f / 65534f) / 100f;
		if ((flags & 4) != 0)
		{
			return new TaskProgress(TaskProgressKind.Failed, fraction);
		}
		if ((flags & 8) != 0)
		{
			return new TaskProgress(TaskProgressKind.Paused, fraction);
		}
		if ((flags & 2) != 0)
		{
			return new TaskProgress(TaskProgressKind.Running, fraction);
		}
		if ((flags & 1) != 0)
		{
			return new TaskProgress(TaskProgressKind.Busy, 0f);
		}
		if (value <= 0)
		{
			return None;
		}
		return new TaskProgress(TaskProgressKind.Running, fraction);
	}

	public static TaskProgress Of(IReadOnlyList<TaskWindow> windows)
	{
		TaskProgress result = None;
		foreach (TaskWindow window in windows)
		{
			TaskProgress progress = window.Progress;
			if (progress.Kind > result.Kind || (progress.Kind == result.Kind && progress.Fraction < result.Fraction))
			{
				result = progress;
			}
		}
		return result;
	}
}
