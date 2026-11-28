namespace Moku.Platform;

internal struct RECT
{
	public int Left;

	public int Top;

	public int Right;

	public int Bottom;

	public readonly int Width => Right - Left;

	public readonly int Height => Bottom - Top;

	public readonly bool Contains(int x, int y)
	{
		if (x >= Left && x < Right && y >= Top)
		{
			return y < Bottom;
		}
		return false;
	}
}
