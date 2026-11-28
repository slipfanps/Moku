using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Moku.Core.Media;

public sealed record MicMuteMemory(bool Muted, IReadOnlyList<string> Ids)
{
	private static readonly StringComparer Same = StringComparer.OrdinalIgnoreCase;

	public static readonly MicMuteMemory None = new MicMuteMemory(Muted: false, Array.Empty<string>());

	public MicMutePlan Toggle(bool defaultMuted, string defaultId, IReadOnlyList<MicState> mics)
	{
		if (!defaultMuted)
		{
			string[] array = (from m in mics
				where !m.Muted
				select m.Id).ToArray();
			List<string> list = new List<string>();
			list.AddRange(Ids.Union<string>(array, Same));
			return new MicMutePlan(new MicMuteMemory(Muted: true, new _003C_003Ez__ReadOnlyList<string>(list)), array, Array.Empty<string>());
		}
		string[] unmute = (from m in mics
			where m.Muted && (Same.Equals(m.Id, defaultId) || Ids.Contains<string>(m.Id, Same))
			select m.Id).ToArray();
		string[] ids = Ids.Where((string id) => !mics.Any((MicState m) => Same.Equals(m.Id, id))).ToArray();
		return new MicMutePlan(new MicMuteMemory(Muted: false, ids), Array.Empty<string>(), unmute);
	}

	public MicMutePlan Settle(IReadOnlyList<MicState> mics)
	{
		if (!Muted)
		{
			string[] unmute = (from m in mics
				where m.Muted && Ids.Contains<string>(m.Id, Same)
				select m.Id).ToArray();
			string[] array = Ids.Where((string id) => !mics.Any((MicState m) => Same.Equals(m.Id, id))).ToArray();
			return new MicMutePlan((array.Length == Ids.Count) ? this : new MicMuteMemory(Muted: false, array), Array.Empty<string>(), unmute);
		}
		string[] array2 = (from m in mics
			where !m.Muted && !Ids.Contains<string>(m.Id, Same)
			select m.Id).ToArray();
		string[] array3 = (from m in mics
			where !m.Muted && Ids.Contains<string>(m.Id, Same)
			select m.Id).ToArray();
		if (array2.Length == 0 && array3.Length == 0)
		{
			return new MicMutePlan(this, Array.Empty<string>(), Array.Empty<string>());
		}
		List<string> list = new List<string>();
		list.AddRange(Ids.Except<string>(array3, Same).Union<string>(array2, Same));
		return new MicMutePlan(new MicMuteMemory(Muted: true, new _003C_003Ez__ReadOnlyList<string>(list)), array2, Array.Empty<string>());
	}

	public MicMuteMemory NoticeDefault(string defaultId, bool defaultMuted)
	{
		if (!Muted || defaultMuted || !Ids.Contains<string>(defaultId, Same))
		{
			return this;
		}
		return new MicMuteMemory(Muted: false, Ids);
	}

	[CompilerGenerated]
	private MicMuteMemory(MicMuteMemory original)
	{
		Muted = original.Muted;
		Ids = original.Ids;
	}
}
