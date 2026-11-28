using System.Collections.Generic;

namespace Moku.Core.Taskbar;

public sealed record TaskbarArrangement(IReadOnlyList<PlacedSlot> Slots, float Width);
