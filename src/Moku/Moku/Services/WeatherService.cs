using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Moku.Localization;
using Windows.Devices.Geolocation;

namespace Moku.Services;

internal sealed class WeatherService : IDisposable
{
	private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(20L);

	private readonly HttpClient _http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(15L)
	};

	private readonly Timer _timer;

	private string _location = "";

	private double? _latitude;

	private double? _longitude;

	private bool _fahrenheit;

	private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

	private (double Lat, double Lon, string Name)? _place;

	private volatile WeatherSnapshot _snapshot = WeatherSnapshot.Empty;

	private volatile string _lastError = "";

	private volatile bool _airWanted;

	private volatile bool _guessed;

	private static readonly HttpClient SearchHttp = CreateSearchClient();

	public WeatherSnapshot Snapshot => _snapshot;

	public string LastError => _lastError;

	public bool AirWanted
	{
		get
		{
			return _airWanted;
		}
		set
		{
			if (_airWanted != value)
			{
				_airWanted = value;
				if (value && _location.Length > 0)
				{
					_timer.Change(TimeSpan.Zero, RefreshInterval);
				}
			}
		}
	}

	public event Action? Changed;

	public WeatherService()
	{
		_timer = new Timer(delegate(object? _)
		{
			_ = RefreshAsync();
		}, null, -1, -1);
		_http.DefaultRequestHeaders.UserAgent.ParseAdd("Moku/0.1 (+https://moku.com)");
	}

	public void Configure(string location, double? latitude, double? longitude, bool fahrenheit, bool guessed = false)
	{
		location = location.Trim();
		_guessed = guessed;
		if (location == _location && latitude == _latitude && longitude == _longitude && fahrenheit == _fahrenheit)
		{
			return;
		}
		(double, double, string)? place;
		if (location != _location || latitude != _latitude || longitude != _longitude)
		{
			if (latitude.HasValue)
			{
				double valueOrDefault = latitude.GetValueOrDefault();
				if (longitude.HasValue)
				{
					double valueOrDefault2 = longitude.GetValueOrDefault();
					place = (valueOrDefault, valueOrDefault2, ShortName(location));
					goto IL_012c;
				}
			}
			place = null;
			goto IL_012c;
		}
		goto IL_0131;
		IL_0131:
		_location = location;
		_latitude = latitude;
		_longitude = longitude;
		_fahrenheit = fahrenheit;
		_snapshot = ((location.Length > 0) ? WeatherSnapshot.Empty with
		{
			Note = "loading"
		} : WeatherSnapshot.Empty);
		_lastError = "";
		if (location.Length == 0)
		{
			_timer.Change(-1, -1);
			this.Changed?.Invoke();
		}
		else
		{
			_timer.Change(TimeSpan.Zero, RefreshInterval);
		}
		return;
		IL_012c:
		_place = place;
		goto IL_0131;
	}

	private async Task RefreshAsync()
	{
		string location = _location;
		if (location.Length == 0)
		{
			return;
		}
		try
		{
			(double, double, string)? place = _place;
			if (!place.HasValue)
			{
				(double, double, string)? place2 = await GeocodeAsync(location);
				if (location != _location)
				{
					return;
				}
				place = _place;
				if (!place.HasValue)
				{
					_place = place2;
				}
			}
			place = _place;
			if (!place.HasValue)
			{
				_lastError = "Place not found";
				if (!_snapshot.HasData)
				{
					_snapshot = WeatherSnapshot.Empty with
					{
						Note = "notfound"
					};
				}
				this.Changed?.Invoke();
				return;
			}
			(double Lat, double Lon, string Name) place3 = place.GetValueOrDefault();
			string text = (_fahrenheit ? "fahrenheit" : "celsius");
			IFormatProvider invariant = Invariant;
			DefaultInterpolatedStringHandler handler = new DefaultInterpolatedStringHandler(59, 2, invariant);
			handler.AppendLiteral("https://api.open-meteo.com/v1/forecast?latitude=");
			handler.AppendFormatted(place3.Lat, "0.####");
			handler.AppendLiteral("&longitude=");
			handler.AppendFormatted(place3.Lon, "0.####");
			string requestUri = string.Create(invariant, ref handler) + "&current=temperature_2m,weather_code,is_day&daily=temperature_2m_max,temperature_2m_min,sunrise,sunset&forecast_days=1&timezone=auto&temperature_unit=" + text;
			using JsonDocument doc = JsonDocument.Parse(await _http.GetStringAsync(requestUri));
			JsonElement property = doc.RootElement.GetProperty("current");
			JsonElement property2 = doc.RootElement.GetProperty("daily");
			int @int = property.GetProperty("weather_code").GetInt32();
			bool isDay = property.GetProperty("is_day").GetInt32() == 1;
			(int?, double?) last = (_snapshot.UsAqi, _snapshot.Pm25);
			_snapshot = new WeatherSnapshot(place3.Name, property.GetProperty("temperature_2m").GetDouble(), property2.GetProperty("temperature_2m_max")[0].GetDouble(), property2.GetProperty("temperature_2m_min")[0].GetDouble(), IconFor(@int, isDay), _fahrenheit, DateTimeOffset.Now, _guessed, "", @int, isDay, FirstTime(property2, "sunrise"), FirstTime(property2, "sunset"), (doc.RootElement.TryGetProperty("utc_offset_seconds", out var value) && value.TryGetInt32(out var value2)) ? TimeSpan.FromSeconds(value2) : TimeSpan.Zero, null, null);
			if (_airWanted)
			{
				_snapshot = await WithAirAsync(_snapshot, place3.Lat, place3.Lon, last);
			}
			_lastError = "";
		}
		catch (Exception ex)
		{
			_lastError = ex.Message;
			Log.Write("Weather refresh failed: " + ex.Message);
			if (!_snapshot.HasData)
			{
				_snapshot = WeatherSnapshot.Empty with
				{
					Note = "offline"
				};
			}
		}
		this.Changed?.Invoke();
	}

	private async Task<WeatherSnapshot> WithAirAsync(WeatherSnapshot weather, double latitude, double longitude, (int? UsAqi, double? Pm25) last)
	{
		try
		{
			IFormatProvider invariant = Invariant;
			DefaultInterpolatedStringHandler handler = new DefaultInterpolatedStringHandler(109, 2, invariant);
			handler.AppendLiteral("https://air-quality-api.open-meteo.com/v1/air-quality?latitude=");
			handler.AppendFormatted(latitude, "0.####");
			handler.AppendLiteral("&longitude=");
			handler.AppendFormatted(longitude, "0.####");
			handler.AppendLiteral("&current=us_aqi,pm2_5&timezone=auto");
			string requestUri = string.Create(invariant, ref handler);
			using JsonDocument jsonDocument = JsonDocument.Parse(await _http.GetStringAsync(requestUri));
			JsonElement property = jsonDocument.RootElement.GetProperty("current");
			JsonElement value;
			int? usAqi = ((property.TryGetProperty("us_aqi", out value) && value.ValueKind == JsonValueKind.Number) ? new int?((int)Math.Round(value.GetDouble())) : ((int?)null));
			JsonElement value2;
			double? pm = ((property.TryGetProperty("pm2_5", out value2) && value2.ValueKind == JsonValueKind.Number) ? new double?(value2.GetDouble()) : ((double?)null));
			return weather with
			{
				UsAqi = usAqi,
				Pm25 = pm
			};
		}
		catch (Exception ex)
		{
			Log.Write("Air quality refresh failed: " + ex.Message);
			return weather with
			{
				UsAqi = last.Item1,
				Pm25 = last.Item2
			};
		}
	}

	private static DateTime? FirstTime(JsonElement daily, string name)
	{
		if (!daily.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array || value.GetArrayLength() <= 0 || value[0].ValueKind != JsonValueKind.String || !DateTime.TryParse(value[0].GetString(), Invariant, DateTimeStyles.None, out var result))
		{
			return null;
		}
		return result;
	}

	private static string ShortName(string label)
	{
		return label.Split(',')[0].Trim();
	}

	private async Task<(double, double, string)?> GeocodeAsync(string text)
	{
		string[] parts = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (parts.Length == 0)
		{
			return null;
		}
		IReadOnlyList<WeatherPlace> readOnlyList = await SearchWith(_http, parts[0], 10);
		if (readOnlyList.Count == 0)
		{
			return null;
		}
		string[] hint = parts.Skip(1).ToArray();
		WeatherPlace weatherPlace = readOnlyList.FirstOrDefault((WeatherPlace p) => hint.All((string h) => p.Region.Contains(h, StringComparison.OrdinalIgnoreCase) || p.Country.Contains(h, StringComparison.OrdinalIgnoreCase))) ?? readOnlyList[0];
		return (weatherPlace.Latitude, weatherPlace.Longitude, weatherPlace.Name);
	}

	private static HttpClient CreateSearchClient()
	{
		HttpClient httpClient = new HttpClient();
		httpClient.Timeout = TimeSpan.FromSeconds(10L);
		httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Moku/0.5 (+https://moku.com)");
		return httpClient;
	}

	public static async Task<IReadOnlyList<WeatherPlace>> SearchAsync(string text, CancellationToken cancel = default(CancellationToken))
	{
		text = text.Split(',')[0].Trim();
		if (text.Length < 2)
		{
			return Array.Empty<WeatherPlace>();
		}
		try
		{
			return await SearchWith(SearchHttp, text, 8, cancel);
		}
		catch (Exception ex) when (!cancel.IsCancellationRequested)
		{
			Log.Write("Place search failed: " + ex.Message);
			return Array.Empty<WeatherPlace>();
		}
	}

	private static string Str(JsonElement e, string name)
	{
		if (!e.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return "";
		}
		return value.GetString() ?? "";
	}

	private static async Task<IReadOnlyList<WeatherPlace>> SearchWith(HttpClient http, string name, int count, CancellationToken cancel = default(CancellationToken))
	{
		string twoLetterISOLanguageName = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
		string requestUri = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(name)}&count={count}&language={twoLetterISOLanguageName}&format=json";
		using JsonDocument jsonDocument = JsonDocument.Parse(await http.GetStringAsync(requestUri, cancel));
		if (!jsonDocument.RootElement.TryGetProperty("results", out var value))
		{
			return Array.Empty<WeatherPlace>();
		}
		List<WeatherPlace> list = new List<WeatherPlace>();
		foreach (JsonElement item in value.EnumerateArray())
		{
			list.Add(new WeatherPlace(Str(item, "name"), Str(item, "admin1"), Str(item, "country"), item.GetProperty("latitude").GetDouble(), item.GetProperty("longitude").GetDouble()));
		}
		return list;
	}

	public static async Task<(WeatherPlace? Place, string Why)> LocateAsync()
	{
		_ = 2;
		try
		{
			if (await Geolocator.RequestAccessAsync() != GeolocationAccessStatus.Allowed)
			{
				return (Place: null, Why: Loc.T("Location is off for apps in Windows settings."));
			}
			Geoposition geoposition = await new Geolocator
			{
				DesiredAccuracy = PositionAccuracy.Default
			}.GetGeopositionAsync(TimeSpan.FromMinutes(30L), TimeSpan.FromSeconds(10L));
			double lat = geoposition.Coordinate.Point.Position.Latitude;
			double lon = geoposition.Coordinate.Point.Position.Longitude;
			var (text, region, country) = await ReverseAsync(lat, lon);
			return (Place: new WeatherPlace((text.Length > 0) ? text : Loc.T("Your location"), region, country, Math.Round(lat, 3), Math.Round(lon, 3)), Why: "");
		}
		catch (Exception ex)
		{
			Log.Write("Locate failed: " + ex.Message);
			return (Place: null, Why: Loc.T("Windows could not find this PC's location."));
		}
	}

	private static async Task<(string Name, string Region, string Country)> ReverseAsync(double lat, double lon)
	{
		try
		{
			string twoLetterISOLanguageName = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
			IFormatProvider invariant = Invariant;
			DefaultInterpolatedStringHandler handler = new DefaultInterpolatedStringHandler(90, 3, invariant);
			handler.AppendLiteral("https://nominatim.openstreetmap.org/reverse?lat=");
			handler.AppendFormatted(lat, "0.###");
			handler.AppendLiteral("&lon=");
			handler.AppendFormatted(lon, "0.###");
			handler.AppendLiteral("&zoom=10&format=json&accept-language=");
			handler.AppendFormatted(twoLetterISOLanguageName);
			string requestUri = string.Create(invariant, ref handler);
			using JsonDocument jsonDocument = JsonDocument.Parse(await SearchHttp.GetStringAsync(requestUri));
			if (!jsonDocument.RootElement.TryGetProperty("address", out var a))
			{
				return (Name: "", Region: "", Country: "");
			}
			return (Name: new string[5] { "city", "town", "village", "municipality", "county" }.Select((string k) => Str(a, k)).FirstOrDefault((string v) => v.Length > 0) ?? "", Region: Str(a, "state"), Country: Str(a, "country"));
		}
		catch (Exception ex)
		{
			Log.Write("Reverse geocode failed: " + ex.Message);
			return (Name: "", Region: "", Country: "");
		}
	}

	public static WeatherIcon IconFor(int code, bool isDay)
	{
		if (code <= 77)
		{
			if (code <= 67)
			{
				if (code >= 51)
				{
					return WeatherIcon.Rain;
				}
				switch (code)
				{
				case 0:
					return (!isDay) ? WeatherIcon.Moon : WeatherIcon.Sun;
				case 1:
				case 2:
					return isDay ? WeatherIcon.PartlyCloudy : WeatherIcon.PartlyCloudyNight;
				case 3:
					return WeatherIcon.Cloud;
				case 45:
				case 48:
					return WeatherIcon.Fog;
				}
			}
			else if (code >= 71)
			{
				return WeatherIcon.Snow;
			}
		}
		else if (code <= 82)
		{
			if (code >= 80)
			{
				return WeatherIcon.Rain;
			}
		}
		else
		{
			if (code >= 95)
			{
				return WeatherIcon.Storm;
			}
			if ((uint)(code - 85) <= 1u)
			{
				return WeatherIcon.Snow;
			}
		}
		return WeatherIcon.Cloud;
	}

	public void Dispose()
	{
		_timer.Dispose();
		_http.Dispose();
	}
}
