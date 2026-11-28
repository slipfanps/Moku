using System;
using System.Threading.Tasks;
using Moku.Platform;
using Velopack;
using Velopack.Sources;

namespace Moku.Update;

internal static class Updater
{
	private const string ReleaseRepo = "";

	private static readonly TimeSpan CheckDelay = TimeSpan.FromMinutes(2L);

	public static void RunHooks()
	{
		if (!PackageIdentity.IsPackaged)
		{
			VelopackApp.Build().OnFirstRun(delegate
			{
				ShortcutAppId.StripAll();
			}).OnAfterInstallFastCallback(delegate
			{
				ShortcutAppId.StripAll();
			})
				.OnAfterUpdateFastCallback(delegate
				{
					ShortcutAppId.StripAll();
				})
				.Run();
		}
	}

	public static void CheckLater()
	{
		if (PackageIdentity.IsPackaged || "".Length == 0)
		{
			return;
		}
		Task.Run(async delegate
		{
			_ = 2;
			try
			{
				await Task.Delay(CheckDelay);
				UpdateManager manager = new UpdateManager(new GithubSource("", null, prerelease: false));
				if (manager.IsInstalled)
				{
					UpdateInfo update = await manager.CheckForUpdatesAsync();
					if (update != null)
					{
						await manager.DownloadUpdatesAsync(update);
						Log.Write($"Update {update.TargetFullRelease.Version} downloaded; applies on next start.");
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Update check failed: " + ex.Message);
			}
		});
	}
}
