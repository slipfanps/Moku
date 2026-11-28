using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkiaSharp;

namespace Moku.Services;

internal sealed class WebTiles : IDisposable
{
	private readonly Dictionary<string, SKImage?> _icons = new Dictionary<string, SKImage>(StringComparer.OrdinalIgnoreCase);

	public IReadOnlyList<WebTile> Tiles { get; private set; }

	public void Configure(IReadOnlyList<WebPin> pins)
	{
		List<WebTile> list = new List<WebTile>(WebPlayer.BuiltIn.Select((WebSite s) => new WebTile(s, null, Pinned: false)));
		HashSet<string> keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < pins.Count; i++)
		{
			WebPin webPin = pins[i];
			keep.Add(webPin.Icon);
			list.Add(new WebTile(new WebSite("pin:" + webPin.Url, webPin.Name, webPin.Url, webPin.Icon), Icon(webPin.Icon), Pinned: true));
		}
		string[] array = _icons.Keys.Where((string k) => !keep.Contains(k)).ToArray();
		foreach (string key in array)
		{
			_icons[key]?.Dispose();
			_icons.Remove(key);
		}
		list.Add(new WebTile(WebPlayer.AddSite, null, Pinned: false));
		Tiles = list;
	}

	public int IconSize(WebPin pin)
	{
		SKImage sKImage = Icon(pin.Icon);
		if (sKImage == null)
		{
			return 0;
		}
		return Math.Min(sKImage.Width, sKImage.Height);
	}

	private SKImage? Icon(string file)
	{
		if (file.Length == 0)
		{
			return null;
		}
		if (_icons.TryGetValue(file, out SKImage value))
		{
			return value;
		}
		SKImage sKImage = null;
		try
		{
			if (File.Exists(file))
			{
				sKImage = SKImage.FromEncodedData(file);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Pin icon unreadable " + file + ": " + ex.Message);
		}
		_icons[file] = sKImage;
		return sKImage;
	}

	public void Dispose()
	{
		foreach (SKImage value in _icons.Values)
		{
			value?.Dispose();
		}
		_icons.Clear();
	}

	public WebTiles()
	{
		List<WebTile> list = new List<WebTile>();
		list.AddRange(WebPlayer.BuiltIn.Select((WebSite s) => new WebTile(s, null, Pinned: false)));
		list.Add(new WebTile(WebPlayer.AddSite, null, Pinned: false));
		Tiles = new global::_003C_003Ez__ReadOnlyList<WebTile>(list);
	}
}
