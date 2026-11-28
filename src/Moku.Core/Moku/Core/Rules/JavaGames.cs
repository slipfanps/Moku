using System;

namespace Moku.Core.Rules;

public static class JavaGames
{
	public static bool IsJavaProcess(string? processName)
	{
		if (processName != null)
		{
			if (!processName.Equals("javaw", StringComparison.OrdinalIgnoreCase))
			{
				return processName.Equals("java", StringComparison.OrdinalIgnoreCase);
			}
			return true;
		}
		return false;
	}

	public static bool IsGameWindow(string? windowClass, string? title)
	{
		if ((!(windowClass == "GLFW30") && !(windowClass == "LWJGL")) || 1 == 0)
		{
			return title?.StartsWith("Minecraft", StringComparison.OrdinalIgnoreCase) ?? false;
		}
		return true;
	}
}
