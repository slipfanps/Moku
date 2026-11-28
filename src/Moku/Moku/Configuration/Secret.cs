using System;
using System.Security.Cryptography;
using System.Text;

namespace Moku.Configuration;

internal static class Secret
{
	private const string Prefix = "dpapi:";

	public static string Protect(string clear)
	{
		if (string.IsNullOrEmpty(clear))
		{
			return "";
		}
		byte[] inArray = ProtectedData.Protect(Encoding.UTF8.GetBytes(clear), null, DataProtectionScope.CurrentUser);
		return "dpapi:" + Convert.ToBase64String(inArray);
	}

	public static string Unprotect(string stored)
	{
		if (string.IsNullOrEmpty(stored) || !stored.StartsWith("dpapi:", StringComparison.Ordinal))
		{
			return "";
		}
		try
		{
			byte[] encryptedData = Convert.FromBase64String(stored.Substring("dpapi:".Length));
			return Encoding.UTF8.GetString(ProtectedData.Unprotect(encryptedData, null, DataProtectionScope.CurrentUser));
		}
		catch (Exception ex) when (((ex is CryptographicException || ex is FormatException) ? 1 : 0) != 0)
		{
			return "";
		}
	}
}
