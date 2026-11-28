using System;
using Windows.ApplicationModel;

namespace Moku.Platform;

internal static class PackageIdentity
{
	public static string FamilyName { get; private set; } = "";

	public static string Version { get; private set; } = "";

	public static bool IsStoreSigned { get; private set; }

	public static bool IsSignatureKnown { get; private set; }

	public static bool IsPackaged { get; } = Detect();

	private static bool Detect()
	{
		Package current;
		try
		{
			current = Package.Current;
			FamilyName = current.Id.FamilyName;
		}
		catch
		{
			return false;
		}
		try
		{
			PackageVersion version = current.Id.Version;
			Version = $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
			IsStoreSigned = current.SignatureKind == PackageSignatureKind.Store;
			IsSignatureKnown = true;
		}
		catch (Exception ex)
		{
			Log.Write("Package details unreadable: " + ex.Message);
		}
		return true;
	}
}
