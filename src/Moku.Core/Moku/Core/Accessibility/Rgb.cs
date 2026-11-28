namespace Moku.Core.Accessibility;

public readonly record struct Rgb(byte R, byte G, byte B)
{
	public override string ToString()
	{
		return $"#{R:X2}{G:X2}{B:X2}";
	}
}
