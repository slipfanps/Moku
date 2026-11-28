namespace MokuSetup.Core;

/// <summary>
/// The optional parts on the Components page, built from what the app listed at build time (items.tsv), so names
/// and sizes are the app's own. Speech recognition is for Russian, the assistant's default language.
/// </summary>
internal sealed class ComponentSet
{
	public const string SpeechId = "speech:ru";

	/// <summary>Silero v5_ru, the non-commercial CC BY-NC 4.0 model: Xenia, Kseniya, Baya, Aidar, Eugene.</summary>
	public const string SileroId = "silero:xenia";

	public DownloadItem? Speech { get; private set; }

	public List<DownloadItem> Piper { get; } = new List<DownloadItem>();

	/// <summary>One download serves all ten Supertonic voices; the first one stands for them.</summary>
	public DownloadItem? Supertonic { get; private set; }

	public int SupertonicVoices { get; private set; }

	public DownloadItem? Silero { get; private set; }

	public bool WebView2Missing { get; }

	public bool SpeechOn { get; set; } = true;

	public HashSet<string> VoicesOn { get; } = new HashSet<string>(StringComparer.Ordinal);

	public bool SileroOn { get; set; }

	public bool WebView2On { get; set; }

	public ComponentSet(IReadOnlyList<DownloadItem> items, bool webView2Missing)
	{
		Speech = items.FirstOrDefault(i => i.Id == SpeechId);
		Piper.AddRange(items.Where(i => i.Engine == "piper"));
		List<DownloadItem> supertonic = items.Where(i => i.Engine == "supertonic").ToList();
		Supertonic = supertonic.FirstOrDefault();
		SupertonicVoices = supertonic.Count;
		Silero = items.FirstOrDefault(i => i.Id == SileroId);
		WebView2Missing = webView2Missing;
		WebView2On = webView2Missing;
		SpeechOn = Speech != null;
	}

	public IEnumerable<DownloadItem> Voices => Supertonic == null ? Piper : Piper.Append(Supertonic);

	public bool AnyVoiceOn => VoicesOn.Count > 0;

	public List<string> DownloadIds()
	{
		List<string> ids = new List<string>();
		if (SpeechOn && Speech != null)
		{
			ids.Add(Speech.Id);
		}
		ids.AddRange(Voices.Where(v => VoicesOn.Contains(v.Id)).Select(v => v.Id));
		if (SileroOn && Silero != null)
		{
			ids.Add(Silero.Id);
		}
		return ids;
	}

	public long DownloadBytes(bool includeWebView2 = true)
	{
		List<string> ids = DownloadIds();
		long bytes = Voices.Concat(new[] { Speech, Silero }.OfType<DownloadItem>()).Where(i => ids.Contains(i.Id)).Sum(i => i.Ready ? 0 : i.Bytes);
		return bytes + (includeWebView2 && WebView2Missing && WebView2On ? WebView2.ApproxBytes : 0);
	}

	public string LabelOf(string id)
	{
		if (id == SpeechId)
		{
			return Loc.T("Распознавание речи", "Speech recognition");
		}
		if (Silero != null && id == Silero.Id)
		{
			return Loc.T("Голоса Silero", "Silero voices");
		}
		if (Supertonic != null && id == Supertonic.Id)
		{
			return Loc.T($"Supertonic 3 ({SupertonicVoices} голосов)", $"Supertonic 3 ({SupertonicVoices} voices)");
		}
		return Piper.FirstOrDefault(p => p.Id == id)?.Label ?? id;
	}

	/// <summary>Applies --components for the quiet mode.</summary>
	public void Select(string? list)
	{
		if (list == null)
		{
			return;
		}
		SpeechOn = false;
		SileroOn = false;
		VoicesOn.Clear();
		WebView2On = false;
		foreach (string part in list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			switch (part.ToLowerInvariant())
			{
				case "none":
					break;
				case "speech":
					SpeechOn = Speech != null;
					break;
				case "voices":
					foreach (DownloadItem v in Voices)
					{
						VoicesOn.Add(v.Id);
					}
					break;
				case "silero":
					SileroOn = Silero != null;
					break;
				case "webview2":
					WebView2On = WebView2Missing;
					break;
				default:
					if (Voices.Any(v => v.Id == part))
					{
						VoicesOn.Add(part);
					}
					else if (part == SpeechId)
					{
						SpeechOn = true;
					}
					else if (Silero != null && part == Silero.Id)
					{
						SileroOn = true;
					}
					else
					{
						throw new ArgumentException("Unknown component " + part);
					}
					break;
			}
		}
	}
}
