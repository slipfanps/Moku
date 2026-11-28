namespace Moku.Core.Taskbar;

public sealed record TaskWindow(nint Handle, string AppKey, string Title, bool IsActive, bool IsMinimized, bool IsFlashing, TaskProgress Progress = default(TaskProgress));
