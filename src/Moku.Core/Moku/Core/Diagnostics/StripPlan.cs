namespace Moku.Core.Diagnostics;

public readonly record struct StripPlan(OverlayItem Items, bool Bars, float Width)
{
	public static readonly StripPlan Empty = new StripPlan(OverlayItem.None, Bars: false, 0f);
}
