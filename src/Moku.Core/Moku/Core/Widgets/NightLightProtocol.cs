using System;

namespace Moku.Core.Widgets;

public static class NightLightProtocol
{
	public const string Read = "read";

	public const string Toggle = "toggle";

	public const string Quit = "quit";

	public static string State(bool available, bool on)
	{
		return $"state {available} {on}";
	}

	public static (bool Available, bool On)? ParseState(string? line)
	{
		string[] array = line?.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (array != null && array.Length == 3 && array[0] == "state")
		{
			string text = array[1];
			string text2 = array[2];
			bool flag = ((text == "0" || text == "1") ? true : false);
			bool flag2 = flag;
			if (flag2)
			{
				bool flag3 = ((text2 == "0" || text2 == "1") ? true : false);
				flag2 = flag3;
			}
			if (!flag2)
			{
				return null;
			}
			return (text == "1", text2 == "1");
		}
		return null;
	}
}
