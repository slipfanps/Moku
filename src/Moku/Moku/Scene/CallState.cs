using System;

namespace Moku.Scene;

public readonly record struct CallState(bool InCall, TimeSpan Elapsed, bool Muted, string Meeting = "", string App = "", float MicLevel = 0f, float SpeakerLevel = 0f, bool MicTest = false, bool CameraOn = false, bool Sharing = false)
{
	public static readonly CallState None = new CallState(InCall: false, TimeSpan.Zero, Muted: false);
}
