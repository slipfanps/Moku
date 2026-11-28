namespace Moku.Core.Integrations;

public static class IslandCapture
{
	public const double MaxSettleSeconds = 1.5;

	public static bool CanAppear(bool hideChosen, bool glassReadsScreen)
	{
		if (!hideChosen)
		{
			return !glassReadsScreen;
		}
		return false;
	}

	public static IslandCaptureState Next(IslandCaptureState state, in IslandCaptureInput input)
	{
		double? num = (input.OwnRecording ? new double?(state.RecordingSince ?? input.Now) : ((double?)null));
		bool recordingShown = input.OwnRecording && (state.RecordingShown || (!input.CardShowing && input.AtRest) || input.Now - num >= 1.5);
		if (!input.OwnShotActive)
		{
			return new IslandCaptureState(Settling: false, 0.0, num, recordingShown);
		}
		if (input.CardShowing)
		{
			return new IslandCaptureState(Settling: true, input.Now, num, recordingShown);
		}
		if (state.Settling && (input.AtRest || input.Now - state.Since >= 1.5))
		{
			return new IslandCaptureState(Settling: false, 0.0, num, recordingShown);
		}
		return state with
		{
			RecordingSince = num,
			RecordingShown = recordingShown
		};
	}

	public static bool Exclude(IslandCaptureState state, in IslandCaptureInput input)
	{
		if (CanAppear(input.HideChosen, input.GlassReadsScreen) && (!input.OwnShotActive || (!input.CardShowing && !state.Settling)))
		{
			if (input.OwnRecording)
			{
				return !state.RecordingShown;
			}
			return false;
		}
		return true;
	}

	public static bool ReadyToShoot(IslandCaptureState state, in IslandCaptureInput input, double requestedAt)
	{
		if (CanAppear(input.HideChosen, input.GlassReadsScreen) && (input.CardShowing || state.Settling))
		{
			return input.Now - requestedAt >= 1.5;
		}
		return true;
	}

	public static bool ShowRecordingPill(bool ownRecording, bool otherRecording, bool islandCanAppear)
	{
		if (!otherRecording)
		{
			if (ownRecording)
			{
				return !islandCanAppear;
			}
			return false;
		}
		return true;
	}

	public static bool ExplainGlass(bool hideChosen, bool glassReadsScreen, bool alreadyExplained)
	{
		if (glassReadsScreen && !hideChosen)
		{
			return !alreadyExplained;
		}
		return false;
	}
}
