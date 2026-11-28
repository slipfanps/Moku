using System.Runtime.CompilerServices;

namespace Moku.Core.Deck;

public sealed record DeckStatus(int? Cpu, int? Gpu, int? Ram, int? Temp, double Volume, bool Muted, bool MicMuted, bool InputBlocked, DeckMedia? Media, int? CpuTemp = null, int? GpuTemp = null, bool Recording = false, double RecordingSeconds = 0.0)
{
	public static readonly DeckStatus Empty = new DeckStatus(null, null, null, null, 0.0, Muted: false, MicMuted: false, InputBlocked: false, null, null, null);

	[CompilerGenerated]
	private DeckStatus(DeckStatus original)
	{
		Cpu = original.Cpu;
		Gpu = original.Gpu;
		Ram = original.Ram;
		Temp = original.Temp;
		Volume = original.Volume;
		Muted = original.Muted;
		MicMuted = original.MicMuted;
		InputBlocked = original.InputBlocked;
		Media = original.Media;
		CpuTemp = original.CpuTemp;
		GpuTemp = original.GpuTemp;
		Recording = original.Recording;
		RecordingSeconds = original.RecordingSeconds;
	}
}
