using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Moku.Core.Activities;

public static class SensorApps
{
	public static readonly TimeSpan RecentWindow = TimeSpan.FromDays(30);

	public static string FromConsentKey(string keyName)
	{
		return keyName.Replace('#', '\\');
	}

	public static string Key(string id)
	{
		string text = id.Trim();
		int num = text.LastIndexOfAny(new char[3] { '\\', '/', '#' });
		if (num >= 0)
		{
			text = text.Substring(num + 1);
		}
		text = text.ToLowerInvariant();
		if (!text.EndsWith(".exe", StringComparison.Ordinal))
		{
			return text;
		}
		string text2 = text;
		return text2.Substring(0, text2.Length - 4);
	}

	public static bool IsIgnored(IReadOnlyCollection<string> ignored, string id)
	{
		if (ignored.Count == 0)
		{
			return false;
		}
		string key = Key(id);
		if (key.Length > 0)
		{
			return ignored.Any((string i) => Key(i) == key);
		}
		return false;
	}

	public static IReadOnlyList<SensorUse> Heeded(IReadOnlyList<SensorUse> uses, IReadOnlyCollection<string> ignored)
	{
		if (ignored.Count != 0)
		{
			return uses.Where((SensorUse u) => !IsIgnored(ignored, u.Id)).ToArray();
		}
		return uses;
	}

	public static int FirstHeeded(IReadOnlyList<string> recording, IReadOnlyCollection<string> ignored)
	{
		for (int i = 0; i < recording.Count; i++)
		{
			if (!IsIgnored(ignored, recording[i]))
			{
				return i;
			}
		}
		return -1;
	}

	public static PrivacySnapshot Snapshot(IReadOnlyList<SensorUse> heeded)
	{
		return new PrivacySnapshot(heeded.Any((SensorUse u) => u.Sensor == Sensor.Microphone), heeded.Any((SensorUse u) => u.Sensor == Sensor.Camera), heeded.Any((SensorUse u) => u.Sensor == Sensor.Screen));
	}

	public static IReadOnlyList<(Sensor Sensor, IReadOnlyList<string> Apps)> BySensor(IReadOnlyList<SensorUse> uses, Func<string, string> nameOf)
	{
		List<(Sensor, IReadOnlyList<string>)> list = new List<(Sensor, IReadOnlyList<string>)>();
		Sensor[] array = new Sensor[3]
		{
			Sensor.Screen,
			Sensor.Camera,
			Sensor.Microphone
		};
		foreach (Sensor sensor in array)
		{
			string[] array2 = Distinct(from u in uses
				where u.Sensor == sensor
				select u.Id).Select(delegate(string id)
			{
				string text = nameOf(id);
				return (text == null || text.Length <= 0) ? GuessName(id) : text;
			}).Distinct<string>(StringComparer.CurrentCultureIgnoreCase).ToArray();
			if (array2.Length != 0)
			{
				list.Add((sensor, array2));
			}
		}
		return list;
	}

	public static IReadOnlyList<string> Distinct(IEnumerable<string> ids)
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		List<string> list = new List<string>();
		foreach (string id in ids)
		{
			string text = Key(id);
			if (text.Length > 0 && hashSet.Add(text))
			{
				list.Add(id);
			}
		}
		return list;
	}

	public static bool IsRecent(long lastStop, DateTimeOffset now)
	{
		if (lastStop == 0L)
		{
			return true;
		}
		if (lastStop < 0 || lastStop > DateTime.MaxValue.ToFileTime())
		{
			return false;
		}
		DateTimeOffset dateTimeOffset = DateTimeOffset.FromFileTime(lastStop);
		if (dateTimeOffset <= now)
		{
			return now - dateTimeOffset <= RecentWindow;
		}
		return false;
	}

	public static string GuessName(string id)
	{
		string text = id.Trim();
		int num = text.LastIndexOfAny(new char[3] { '\\', '/', '#' });
		if (num >= 0)
		{
			text = text.Substring(num + 1);
		}
		if (text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
		{
			string text2 = text;
			return Capitalize(text2.Substring(0, text2.Length - 4));
		}
		if (num >= 0 || !text.Contains('_'))
		{
			return Capitalize(text);
		}
		string text3 = text.Split('_')[0];
		int num2 = text3.LastIndexOf('.');
		return Words((num2 >= 0 && num2 < text3.Length - 1) ? text3.Substring(num2 + 1) : text3);
	}

	private static string Words(string name)
	{
		StringBuilder stringBuilder = new StringBuilder(name.Length + 4);
		for (int i = 0; i < name.Length; i++)
		{
			if (i > 0 && char.IsUpper(name[i]) && char.IsLower(name[i - 1]))
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append(name[i]);
		}
		return Capitalize(stringBuilder.ToString());
	}

	private static string Capitalize(string name)
	{
		if (name.Length != 0)
		{
			return char.ToUpperInvariant(name[0]) + name.Substring(1);
		}
		return name;
	}
}
