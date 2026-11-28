using System.Linq;

namespace Moku.Services;

public sealed record WeatherPlace(string Name, string Region, string Country, double Latitude, double Longitude)
{
	public string Label => string.Join(", ", new string[3] { Name, Region, Country }.Where((string p) => p.Length > 0).Distinct());
}
