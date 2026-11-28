using System;

namespace Moku.Core.Motion;

public readonly record struct HoverZone(StageRect Island, bool Hovered, float Slack, float? SlimReach = null, StageRect? EdgeStrip = null)
{
	public bool Contains(float x, float y)
	{
		float by = (Hovered ? Slack : 0f);
		float? slimReach = SlimReach;
		float num;
		if (slimReach.HasValue)
		{
			float valueOrDefault = slimReach.GetValueOrDefault();
			num = Island.Top + valueOrDefault;
		}
		else
		{
			num = Island.Bottom;
		}
		float bottom = num;
		float top = (Hovered ? MathF.Min(Island.Top, 0f) : Island.Top);
		if (new StageRect(Island.Left, top, Island.Right, bottom).Inflate(by).Contains(x, y))
		{
			return true;
		}
		return EdgeStrip?.Inflate(by).Contains(x, y) ?? false;
	}
}
