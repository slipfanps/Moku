namespace Moku.Core.Media;

public static class IslandArt
{
	public static float Alpha(bool restsOnFace, bool onMusicTab, bool showsMusic, float expand, float compactContent, float hud)
	{
		return ((!restsOnFace) ? (showsMusic ? 1f : compactContent) : (onMusicTab ? expand : 0f)) * (1f - hud);
	}
}
