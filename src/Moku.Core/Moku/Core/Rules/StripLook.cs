namespace Moku.Core.Rules;

public static class StripLook
{
	public const string BlackKey = "black";

	public const string GlassKey = "glass";

	public const string NoneKey = "none";

	public static StripBackground Parse(string? key)
	{
		string text = key?.Trim().ToLowerInvariant();
		if (!(text == "glass"))
		{
			if (text == "none")
			{
				return StripBackground.None;
			}
			return StripBackground.Black;
		}
		return StripBackground.Glass;
	}

	public static string KeyOf(StripBackground look)
	{
		return look switch
		{
			StripBackground.Glass => "glass", 
			StripBackground.None => "none", 
			_ => "black", 
		};
	}

	public static IslandSurface Surface(StripBackground look, bool glassTheme, bool strip, bool stripResting, bool overGame)
	{
		if (strip && stripResting && look == StripBackground.None)
		{
			return IslandSurface.Clear;
		}
		if (glassTheme && (strip || overGame) && look != StripBackground.Glass)
		{
			return IslandSurface.Black;
		}
		return IslandSurface.Theme;
	}

	public static bool ReadsScreen(StripBackground look, bool strip, bool overGame)
	{
		if (strip || overGame)
		{
			return look == StripBackground.Glass;
		}
		return true;
	}
}
