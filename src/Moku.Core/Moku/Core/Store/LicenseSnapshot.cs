using System;

namespace Moku.Core.Store;

public readonly record struct LicenseSnapshot(bool Packaged, bool StoreSigned, bool StoreAnswered, bool? IsActive, bool? IsTrial, DateTimeOffset? ExpirationDate, string? SkuStoreId, bool Error)
{
	public static readonly LicenseSnapshot Unpackaged = new LicenseSnapshot(Packaged: false, StoreSigned: false, StoreAnswered: false, null, null, null, null, Error: false);

	public static readonly LicenseSnapshot NotStoreSigned = new LicenseSnapshot(Packaged: true, StoreSigned: false, StoreAnswered: false, null, null, null, null, Error: false);

	public static readonly LicenseSnapshot Failed = new LicenseSnapshot(Packaged: true, StoreSigned: true, StoreAnswered: false, null, null, null, null, Error: true);

	public static LicenseSnapshot Answered(bool isActive, bool isTrial, DateTimeOffset expirationDate, string skuStoreId)
	{
		return new LicenseSnapshot(Packaged: true, StoreSigned: true, StoreAnswered: true, isActive, isTrial, expirationDate, skuStoreId, Error: false);
	}
}
