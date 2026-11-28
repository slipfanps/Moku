using System;
using System.Collections.Generic;

namespace Moku.Core.Media;

public sealed record AudioMixerEntry(
	string Key,
	string Name,
	float Volume,
	bool Muted,
	float Peak,
	bool IsActive,
	bool IsSystemSounds);

public static class AudioMixerLogic
{
	public const string SystemSoundsKey = "__system__";

	public static string NormalizeProcessKey(string? rawProcessNameOrPath, bool isSystemSounds = false)
	{
		if (isSystemSounds)
		{
			return SystemSoundsKey;
		}
		if (string.IsNullOrWhiteSpace(rawProcessNameOrPath))
		{
			return "";
		}
		string trimmed = rawProcessNameOrPath.Trim();
		int slash = trimmed.LastIndexOfAny(['\\', '/']);
		if (slash >= 0)
		{
			trimmed = trimmed.Substring(slash + 1);
		}
		if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
		{
			trimmed = trimmed.Substring(0, trimmed.Length - 4);
		}
		return trimmed.Trim().ToLowerInvariant();
	}

	public static float ClampVolume(float volume)
	{
		if (!float.IsFinite(volume))
		{
			return 0f;
		}
		return Math.Clamp(volume, 0f, 1f);
	}

	public static int ClampScrollOffset(int offset, int totalCount, int visibleRows)
	{
		if (totalCount <= 0 || visibleRows <= 0)
		{
			return 0;
		}
		int maxOffset = Math.Max(0, totalCount - visibleRows);
		return Math.Clamp(offset, 0, maxOffset);
	}

	public static IReadOnlyList<AudioMixerEntry> GroupSessions(IEnumerable<AudioMixerEntry>? rawSessions)
	{
		if (rawSessions == null)
		{
			return Array.Empty<AudioMixerEntry>();
		}
		Dictionary<string, AudioMixerEntry> grouped = new Dictionary<string, AudioMixerEntry>(StringComparer.Ordinal);
		foreach (AudioMixerEntry raw in rawSessions)
		{
			if (raw == null)
			{
				continue;
			}
			bool isSystemSounds = raw.IsSystemSounds || string.Equals(raw.Key?.Trim(), SystemSoundsKey, StringComparison.OrdinalIgnoreCase);
			string key = NormalizeProcessKey(raw.Key, isSystemSounds);
			if (key.Length == 0)
			{
				continue;
			}
			string name;
			if (isSystemSounds)
			{
				name = string.IsNullOrWhiteSpace(raw.Name) ? "System Sounds" : raw.Name.Trim();
			}
			else if (!string.IsNullOrWhiteSpace(raw.Name))
			{
				name = raw.Name.Trim();
			}
			else
			{
				string resolved = MediaSources.Name(key);
				name = resolved.Length > 0 ? resolved : key;
			}
			float volume = ClampVolume(raw.Volume);
			float peak = ClampVolume(raw.Peak);
			if (grouped.TryGetValue(key, out AudioMixerEntry? existing))
			{
				grouped[key] = existing with
				{
					Name = string.IsNullOrWhiteSpace(existing.Name) ? name : existing.Name,
					Volume = Math.Max(existing.Volume, volume),
					Muted = existing.Muted && raw.Muted,
					Peak = Math.Max(existing.Peak, peak),
					IsActive = existing.IsActive || raw.IsActive,
					IsSystemSounds = existing.IsSystemSounds || isSystemSounds
				};
			}
			else
			{
				grouped[key] = new AudioMixerEntry(key, name, volume, raw.Muted, peak, raw.IsActive, isSystemSounds);
			}
		}
		return SortEntries(grouped.Values);
	}

	public static IReadOnlyList<AudioMixerEntry> SortEntries(IEnumerable<AudioMixerEntry>? entries)
	{
		if (entries == null)
		{
			return Array.Empty<AudioMixerEntry>();
		}
		List<AudioMixerEntry> list = new List<AudioMixerEntry>();
		foreach (AudioMixerEntry entry in entries)
		{
			if (entry != null)
			{
				list.Add(entry);
			}
		}
		list.Sort(static (a, b) =>
		{
			int sys = a.IsSystemSounds.CompareTo(b.IsSystemSounds);
			if (sys != 0)
			{
				return sys;
			}
			int act = b.IsActive.CompareTo(a.IsActive);
			if (act != 0)
			{
				return act;
			}
			int name = StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
			if (name != 0)
			{
				return name;
			}
			return StringComparer.Ordinal.Compare(a.Key, b.Key);
		});
		return list;
	}
}
