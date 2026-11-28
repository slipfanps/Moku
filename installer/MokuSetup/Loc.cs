using System.Globalization;

namespace MokuSetup;

/// <summary>The installer speaks Russian first and English on request. Every string is written as T(ru, en).</summary>
internal static class Loc
{
	public static bool Russian { get; set; } = true;

	public static event Action? Changed;

	public static CultureInfo Culture => Russian ? CultureInfo.GetCultureInfo("ru-RU") : CultureInfo.GetCultureInfo("en-US");

	public static string T(string ru, string en) => Russian ? ru : en;

	public static void Set(bool russian)
	{
		if (Russian != russian)
		{
			Russian = russian;
			Changed?.Invoke();
		}
	}

	/// <summary>"238 МБ", "1,4 ГБ", "820 КБ".</summary>
	public static string Size(long bytes)
	{
		double b = Math.Max(0, bytes);
		if (b >= 1e9)
		{
			return (b / 1e9).ToString(b >= 1e10 ? "0" : "0.0", Culture) + T(" ГБ", " GB");
		}
		if (b >= 1e6)
		{
			return (b / 1e6).ToString(b >= 1e7 ? "0" : "0.0", Culture) + T(" МБ", " MB");
		}
		return Math.Max(1, Math.Round(b / 1e3)).ToString("0", Culture) + T(" КБ", " KB");
	}

	/// <summary>"45,2 из 238 МБ".</summary>
	public static string Of(long done, long total)
	{
		double unit = total >= 1e9 ? 1e9 : (total >= 1e6 ? 1e6 : 1e3);
		double d = Math.Clamp(done, 0, Math.Max(done, total)) / unit;
		return d.ToString(d >= 10 || unit == 1e3 ? "0" : "0.0", Culture) + T(" из ", " of ") + Size(total);
	}

	public static string Speed(double bytesPerSecond)
	{
		return Size((long)bytesPerSecond) + T("/с", "/s");
	}

	public static string Remaining(TimeSpan left)
	{
		if (left.TotalSeconds < 60)
		{
			return T("меньше минуты", "less than a minute");
		}
		int minutes = (int)Math.Ceiling(left.TotalMinutes);
		if (minutes < 60)
		{
			return Russian ? minutes + " мин" : minutes + " min";
		}
		return Russian ? $"{minutes / 60} ч {minutes % 60} мин" : $"{minutes / 60} h {minutes % 60} min";
	}
}
