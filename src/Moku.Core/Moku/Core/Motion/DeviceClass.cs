namespace Moku.Core.Motion;

public static class DeviceClass
{
	private const long LowMemoryBytes = 8589934592L;

	public static bool IsLowEnd(int logicalProcessors, long memoryBytes)
	{
		if (logicalProcessors > 4)
		{
			if (memoryBytes > 0)
			{
				return memoryBytes <= 9126805504L;
			}
			return false;
		}
		return true;
	}
}
