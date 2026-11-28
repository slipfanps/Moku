using System;

namespace Moku.Core.Store;

public readonly record struct LicenseState(LicenseKind Kind, int? DaysLeft)
{
	public bool IsFull => Kind == LicenseKind.Full;

	public bool IsTrial => Kind == LicenseKind.Trial;

	public bool HasTrialEnded => Kind == LicenseKind.TrialEnded;

	public bool IsNotFromStore => Kind == LicenseKind.NotFromStore;

	public bool IsLocked
	{
		get
		{
			LicenseKind kind = Kind;
			if ((uint)(kind - 2) <= 1u)
			{
				return true;
			}
			return false;
		}
	}

	public static readonly LicenseState Full = new LicenseState(LicenseKind.Full, null);

	public static readonly LicenseState TrialEnded = new LicenseState(LicenseKind.TrialEnded, null);

	public static readonly LicenseState NotFromStore = new LicenseState(LicenseKind.NotFromStore, null);

	public static LicenseState Trial(int? daysLeft)
	{
		int? daysLeft2;
		if (daysLeft.HasValue)
		{
			int valueOrDefault = daysLeft.GetValueOrDefault();
			daysLeft2 = Math.Max(1, valueOrDefault);
		}
		else
		{
			daysLeft2 = null;
		}
		return new LicenseState(LicenseKind.Trial, daysLeft2);
	}
}
