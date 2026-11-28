namespace Moku.Core.Media;

public readonly record struct SessionFacts(string Id, PlaybackState State, bool HasTimeline, bool HasNext, bool HasPause)
{
	public bool IsFinished
	{
		get
		{
			PlaybackState state = State;
			if (state == PlaybackState.Closed || state == PlaybackState.Stopped)
			{
				return true;
			}
			return false;
		}
	}

	public int Weight => (HasTimeline ? 4 : 0) + (HasNext ? 2 : 0) + (HasPause ? 1 : 0);
}
