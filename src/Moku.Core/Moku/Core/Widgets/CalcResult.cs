namespace Moku.Core.Widgets;

public readonly record struct CalcResult(bool Ok, double Value, string Text)
{
	public static CalcResult Fail(string why)
	{
		return new CalcResult(Ok: false, double.NaN, why);
	}
}
