namespace Moku.Core.Taskbar;

public readonly record struct TaskbarSlot(TaskbarSlotKind Kind, float Width, int Index = -1);
