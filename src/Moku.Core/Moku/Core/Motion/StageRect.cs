namespace Moku.Core.Motion;

public readonly record struct StageRect(float Left, float Top, float Right, float Bottom)
{
	public bool Contains(float x, float y)
	{
		if (x >= Left && x <= Right && y >= Top)
		{
			return y <= Bottom;
		}
		return false;
	}

	public StageRect Inflate(float by)
	{
		return new StageRect(Left - by, Top - by, Right + by, Bottom + by);
	}
}
