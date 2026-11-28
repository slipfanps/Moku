namespace Moku.Core.Integrations;

public static class NetworkRate
{
	public static string Format(double bytesPerSecond, bool inBits)
	{
		if (!inBits)
		{
			if (!(bytesPerSecond >= 1048576.0))
			{
				if (bytesPerSecond >= 1024.0)
				{
					return $"{bytesPerSecond / 1024.0:0} KB/s";
				}
				return $"{bytesPerSecond:0} B/s";
			}
			return $"{bytesPerSecond / 1048576.0:0.0} MB/s";
		}
		double num = bytesPerSecond * 8.0;
		if (!(num >= 1000000.0))
		{
			if (num >= 1000.0)
			{
				return $"{num / 1000.0:0} Kbps";
			}
			return $"{num:0} bps";
		}
		return $"{num / 1000000.0:0.0} Mbps";
	}
}
