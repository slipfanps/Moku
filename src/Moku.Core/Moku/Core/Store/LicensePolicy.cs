using System;

namespace Moku.Core.Store;

public static class LicensePolicy
{
#if STORE || PUBLISH
	public const bool TrialEnabled = true;
#else
	public const bool TrialEnabled = false;
#endif

	public static readonly TimeSpan LongestTrial = TimeSpan.FromDays(31);

	public static LicenseState Decide(LicenseSnapshot snapshot, DateTimeOffset now)
	{
		return Decide(snapshot, now, TrialEnabled);
	}

	public static LicenseState Decide(LicenseSnapshot snapshot, DateTimeOffset now, bool trialEnabled)
	{
		if (!trialEnabled)
		{
			return LicenseState.Full;
		}
		if (!snapshot.Packaged || !snapshot.StoreSigned || !snapshot.StoreAnswered || snapshot.Error)
		{
			return LicenseState.Full;
		}
		if (snapshot.IsTrial != true)
		{
			return LicenseState.Full;
		}
		if (string.IsNullOrWhiteSpace(snapshot.SkuStoreId))
		{
			return LicenseState.Full;
		}
		bool? isActive = snapshot.IsActive;
		if (!isActive.HasValue)
		{
			return LicenseState.Full;
		}
		if (isActive != true)
		{
			return LicenseState.TrialEnded;
		}
		return LicenseState.Trial(DaysLeft(snapshot.ExpirationDate, now));
	}

	public static LicenseState OutsideStore(bool storeBuild, bool packaged, bool signatureKnown)
	{
		if (!storeBuild || !(!packaged || signatureKnown))
		{
			return LicenseState.Full;
		}
		return LicenseState.NotFromStore;
	}

	public static LicenseState AfterFailedCheck(LicenseState known)
	{
		if (!known.HasTrialEnded)
		{
			return known;
		}
		return LicenseState.Full;
	}

	private static int? DaysLeft(DateTimeOffset? expiration, DateTimeOffset now)
	{
		if (expiration.HasValue)
		{
			DateTimeOffset valueOrDefault = expiration.GetValueOrDefault();
			if (valueOrDefault.Year < 9999)
			{
				TimeSpan timeSpan = valueOrDefault - now;
				if (timeSpan <= TimeSpan.Zero || timeSpan > LongestTrial)
				{
					return null;
				}
				return (int)Math.Ceiling(timeSpan.TotalDays);
			}
		}
		return null;
	}
}
