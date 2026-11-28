using Moku.Core.Motion;

namespace Moku.Scene;

public sealed partial class IslandModel
{
	/// <summary>The brow's size while Moku is active (listening pill, thinking pill, answer card).</summary>
	public Vec2 AssistantSize { get; private set; }

	public void SetAssistantSize(Vec2 size)
	{
		if (!(System.MathF.Abs(AssistantSize.X - size.X) < 0.5f) || !(System.MathF.Abs(AssistantSize.Y - size.Y) < 0.5f))
		{
			AssistantSize = size;
			if (Activity == LiveActivity.Assistant && Mode == IslandMode.Compact)
			{
				_size.Spec = (ReduceMotion ? SpringSpec.Close : SpringSpec.Open);
				_size.Target = size;
			}
		}
	}
}
