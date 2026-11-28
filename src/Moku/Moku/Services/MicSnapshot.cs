namespace Moku.Services;

public readonly record struct MicSnapshot(bool InUse, bool Muted, bool Available, string App = "")
{
	public static readonly MicSnapshot None = new MicSnapshot(InUse: false, Muted: false, Available: false);
}
