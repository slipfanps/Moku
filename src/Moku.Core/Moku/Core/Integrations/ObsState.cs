namespace Moku.Core.Integrations;

public readonly record struct ObsState(bool Connected, bool Recording, bool Streaming, double RecordingSince, double StreamingSince, string Scene)
{
	public bool Active
	{
		get
		{
			if (Connected)
			{
				if (!Recording)
				{
					return Streaming;
				}
				return true;
			}
			return false;
		}
	}

	public static readonly ObsState Disconnected = new ObsState(Connected: false, Recording: false, Streaming: false, 0.0, 0.0, "");
}
