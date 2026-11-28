using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Moku.Core.Deck;

public static class DeckWeb
{
	private static readonly Dictionary<string, (string Resource, string Type)> Known = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
	{
		["index.html"] = ("Moku.Core.Deck.index.html", "text/html; charset=utf-8"),
		["style.css"] = ("Moku.Core.Deck.style.css", "text/css; charset=utf-8"),
		["haptics.js"] = ("Moku.Core.Deck.haptics.js", "text/javascript; charset=utf-8"),
		["splash.js"] = ("Moku.Core.Deck.splash.js", "text/javascript; charset=utf-8"),
		["pad.js"] = ("Moku.Core.Deck.pad.js", "text/javascript; charset=utf-8"),
		["pages.js"] = ("Moku.Core.Deck.pages.js", "text/javascript; charset=utf-8"),
		["app.js"] = ("Moku.Core.Deck.app.js", "text/javascript; charset=utf-8"),
		["geist.woff2"] = ("Moku.Core.Fonts.geist-latin.woff2", "font/woff2"),
		["icon.png"] = ("Moku.Core.Deck.icon.png", "image/png")
	};

	private static readonly ConcurrentDictionary<string, DeckFile?> Cache = new ConcurrentDictionary<string, DeckFile?>(StringComparer.Ordinal);

	public static IReadOnlyCollection<string> Names => Known.Keys;

	public static DeckFile? File(string name)
	{
		if (!Known.ContainsKey(name))
		{
			return null;
		}
		return Cache.GetOrAdd(name, static key =>
		{
			var value = Known[key];
			using Stream? stream = typeof(DeckWeb).Assembly.GetManifestResourceStream(value.Resource);
			if (stream == null)
			{
				return null;
			}
			using MemoryStream memoryStream = new MemoryStream((int)(stream.CanSeek ? stream.Length : 4096));
			stream.CopyTo(memoryStream);
			return new DeckFile(memoryStream.ToArray(), value.Type);
		});
	}

	public static string Text(string name)
	{
		return Encoding.UTF8.GetString(File(name)?.Bytes ?? Array.Empty<byte>());
	}
}
