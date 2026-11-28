namespace Moku.Core.Taskbar;

public static class GameFocus
{
	public static bool IsActive(bool foregroundIsGame, int foregroundPid, int occludingPid, int fullscreenPid)
	{
		if (!foregroundIsGame)
		{
			if (foregroundPid != 0)
			{
				if (foregroundPid != occludingPid)
				{
					return foregroundPid == fullscreenPid;
				}
				return true;
			}
			return false;
		}
		return true;
	}
}
