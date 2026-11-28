namespace Moku.Core.Taskbar;

public readonly record struct TaskbarAppAction(TaskbarAppActionKind Kind, nint Window);
