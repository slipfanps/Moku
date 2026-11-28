using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace Moku.Taskbar;

internal static class TrayPromotion
{
	private const string KeyPath = "Control Panel\\NotifyIconSettings";

	public static HashSet<string> Read()
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Control Panel\\NotifyIconSettings");
			if (registryKey == null)
			{
				return hashSet;
			}
			string[] subKeyNames = registryKey.GetSubKeyNames();
			foreach (string name in subKeyNames)
			{
				using RegistryKey registryKey2 = registryKey.OpenSubKey(name);
				object obj = registryKey2?.GetValue("IsPromoted");
				if (obj is int && (int)obj != 0 && registryKey2.GetValue("ExecutablePath") is string path)
				{
					hashSet.Add(Path.GetFileName(path).ToLowerInvariant());
				}
			}
		}
		catch (Exception ex) when (((ex is SecurityException || ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Taskbar: which tray icons show could not be read: " + ex.Message);
		}
		return hashSet;
	}
}
