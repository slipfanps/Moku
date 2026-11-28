namespace Moku.Core.Motion;

public static class AnimationPace
{
	public const string Relaxed = "relaxed";

	public const string Normal = "normal";

	public const string Quick = "quick";

	public static float TimeScale(string? pace)
	{
		if (!(pace == "quick"))
		{
			if (pace == "relaxed")
			{
				return 0.75f;
			}
			return 1f;
		}
		return 1.45f;
	}
}
