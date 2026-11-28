namespace Moku.Core.Activities;

public readonly record struct DownloadProgress(string Name, long Bytes, double BytesPerSecond)
{
	public bool IsStalled => BytesPerSecond <= 0.0;
}
