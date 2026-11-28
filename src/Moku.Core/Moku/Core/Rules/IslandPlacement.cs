namespace Moku.Core.Rules;

public static class IslandPlacement
{
	public static Placement Decide(PlacementFacts f)
	{
		bool flag = f.Cover == Cover.Fullscreen;
		bool flag2 = f.Rule == RuleBehaviour.Game || (!f.Rule.HasValue && f.ForegroundIsGame);
		bool flag3 = f.ExclusiveFullscreen && !f.Rule.HasValue;
		bool flag4 = f.StripEverywhere;
		RuleBehaviour? rule;
		if (flag4)
		{
			rule = f.Rule;
			bool flag5 = ((!rule.HasValue || rule == RuleBehaviour.Game) ? true : false);
			flag4 = flag5;
		}
		bool flag6 = flag4;
		bool flag7 = f.StripOverFullscreen && flag && !f.Rule.HasValue;
		bool flag8 = !f.Locked && (flag2 || flag3 || flag6 || flag7) && f.GamerOverlay && f.StripShowsAnything;
		rule = f.Rule;
		if (rule.HasValue)
		{
			RuleBehaviour valueOrDefault = rule.GetValueOrDefault();
			if ((uint)valueOrDefault <= 1u)
			{
				flag4 = true;
				goto IL_0109;
			}
		}
		flag4 = false;
		goto IL_0109;
		IL_0109:
		bool flag9 = flag4;
		bool hide = !f.Reminding && (f.HiddenByUser || f.Rule == RuleBehaviour.Hide || (flag && !flag8 && f.HideInFullscreen && !flag9) || (f.Locked && (flag || flag2)));
		return new Placement(flag8 && !f.Reminding, f.Rule == RuleBehaviour.Slim, (f.Cover == Cover.Covered || (flag && !flag8)) && f.Rule != RuleBehaviour.Normal, hide);
	}
}
