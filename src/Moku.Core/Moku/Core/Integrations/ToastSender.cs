using System;
using System.IO;

namespace Moku.Core.Integrations;

public static class ToastSender
{
	public static bool TrySplitKnownFolder(string? appId, out Guid folder, out string rest)
	{
		folder = Guid.Empty;
		rest = "";
		if (string.IsNullOrEmpty(appId) || appId[0] != '{')
		{
			return false;
		}
		int num = appId.IndexOf('}');
		if (num < 2 || num + 2 >= appId.Length || appId[num + 1] != '\\')
		{
			return false;
		}
		if (!Guid.TryParse(appId.AsSpan(1, num - 1), out folder))
		{
			return false;
		}
		rest = appId.Substring(num + 2);
		return rest.Length > 0;
	}

	public static bool IsExePath(string? path)
	{
		if (!string.IsNullOrWhiteSpace(path) && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && path.IndexOfAny(Path.GetInvalidPathChars()) < 0)
		{
			return Path.IsPathFullyQualified(path);
		}
		return false;
	}
}
