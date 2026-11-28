using Moku.Core.Taskbar;
using SkiaSharp;

namespace Moku.Taskbar;

internal readonly record struct TaskbarPress(TaskbarSlot Slot, TaskbarButton Button, bool Down, SKRectI SlotOnScreen);
