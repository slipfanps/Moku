namespace Moku.Core.Integrations;

public readonly record struct IslandCaptureState(bool Settling, double Since, double? RecordingSince = null, bool RecordingShown = false)
{
	public static IslandCaptureState Idle => default(IslandCaptureState);
}
