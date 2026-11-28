namespace Moku.Core.Rules;

public static class IslandOnTop
{
	public static bool Buries(bool topmost, bool rivalBarOverIsland, bool fullscreenAppOverIsland)
	{
		return !topmost || rivalBarOverIsland || fullscreenAppOverIsland;
	}

	public static int FullscreenAppToStayOver(bool fullscreenUnderIsland, bool exclusiveFullscreen, int fullscreenPid, int occludingPid)
	{
		if (!(!fullscreenUnderIsland || exclusiveFullscreen))
		{
			if (fullscreenPid == 0)
			{
				return occludingPid;
			}
			return fullscreenPid;
		}
		return 0;
	}
}
