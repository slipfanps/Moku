namespace Moku.Core.Store;

public enum RatingPromptDecision
{
	NoWin,
	Busy,
	TooFewDays,
	TooSoon,
	SameVersion,
	UnknownVersion,
	AlreadyRated,
	Show
}
