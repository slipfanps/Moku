using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Integrations;

public static class NetworkTraffic
{
	public const double MaxGapSeconds = 5.0;

	private const uint Loopback = 24u;

	private const uint Tunnel = 131u;

	public static IReadOnlyList<InterfaceCounters> Counted(IReadOnlyList<InterfaceCounters> all)
	{
		List<InterfaceCounters> list = all.Where((InterfaceCounters i) => i.IsUp && i.IsHardware && !i.IsFilter).ToList();
		if (list.Count > 0)
		{
			return list;
		}
		return all.Where(delegate(InterfaceCounters i)
		{
			bool flag = i.IsUp && !i.IsFilter;
			if (flag)
			{
				uint type = i.Type;
				bool flag2 = ((type == 24 || type == 131) ? true : false);
				flag = !flag2;
			}
			return flag;
		}).ToList();
	}

	public static (double Down, double Up) Rate(IReadOnlyList<InterfaceCounters> previous, IReadOnlyList<InterfaceCounters> current, double elapsedSeconds)
	{
		if (!(elapsedSeconds > 0.0) || elapsedSeconds > 5.0)
		{
			return (Down: 0.0, Up: 0.0);
		}
		ulong num = 0uL;
		ulong num2 = 0uL;
		foreach (InterfaceCounters item in current)
		{
			foreach (InterfaceCounters previou in previous)
			{
				if (previou.Luid == item.Luid)
				{
					if (item.Received >= previou.Received)
					{
						num += item.Received - previou.Received;
					}
					if (item.Sent >= previou.Sent)
					{
						num2 += item.Sent - previou.Sent;
					}
					break;
				}
			}
		}
		return (Down: (double)num / elapsedSeconds, Up: (double)num2 / elapsedSeconds);
	}
}
