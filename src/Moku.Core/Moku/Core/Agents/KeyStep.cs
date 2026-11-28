using System.Runtime.CompilerServices;

namespace Moku.Core.Agents;

public sealed record KeyStep(KeyStepKind Kind, string Text = "", int Milliseconds = 0)
{
	public static readonly KeyStep Enter = new KeyStep(KeyStepKind.Enter);

	public static readonly KeyStep Escape = new KeyStep(KeyStepKind.Escape);

	public static KeyStep Type(string text)
	{
		return new KeyStep(KeyStepKind.Type, text);
	}

	public static KeyStep Pause(int milliseconds)
	{
		return new KeyStep(KeyStepKind.Pause, "", milliseconds);
	}

	[CompilerGenerated]
	private KeyStep(KeyStep original)
	{
		Kind = original.Kind;
		Text = original.Text;
		Milliseconds = original.Milliseconds;
	}
}
