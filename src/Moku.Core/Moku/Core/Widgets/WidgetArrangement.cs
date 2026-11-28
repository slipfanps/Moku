using System.Collections.Generic;

namespace Moku.Core.Widgets;

public sealed record WidgetArrangement(IReadOnlyList<WidgetSlot> Slots, float DialX, float DialY, int Rows);
