namespace Moku.Core.Widgets;

public readonly record struct WidgetBox(float X, float Y, float Width, float Height)
{
	public float Right => X + Width;

	public float Bottom => Y + Height;
}
