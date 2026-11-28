namespace Moku.Core.Rules;

public readonly record struct PlacementFacts(Cover Cover, RuleBehaviour? Rule, bool ForegroundIsGame, bool ExclusiveFullscreen, bool GamerOverlay, bool StripShowsAnything, bool StripEverywhere, bool HideInFullscreen, bool Reminding, bool Locked, bool HiddenByUser, bool StripOverFullscreen = false);
