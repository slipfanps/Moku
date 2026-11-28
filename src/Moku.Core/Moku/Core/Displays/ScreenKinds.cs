namespace Moku.Core.Displays;

public static class ScreenKinds
{
	private const uint Lvds = 6u;

	private const uint DisplayPortEmbedded = 11u;

	private const uint UdiEmbedded = 13u;

	private const uint Internal = 2147483648u;

	public static bool IsBuiltIn(uint outputTechnology)
	{
		switch (outputTechnology)
		{
		case 2147483648u:
		case 6u:
		case 11u:
		case 13u:
			return true;
		default:
			return false;
		}
	}
}
