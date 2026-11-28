using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace Moku.Services.Assistant;

/// <summary>
/// Every media session Windows knows (not just the one the island shows): «стоп» pauses all that play —
/// music, a video, a browser tab — and «включи музыку в Spotify» plays that app's own session once it is up.
/// The media keys are the fallback for players without a session. Call from worker threads only.
/// </summary>
internal static class MediaKeys
{
	public const ushort PlayPause = 179;

	public const ushort Stop = 178;

	public const ushort Next = 176;

	public const ushort Previous = 177;

	private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(2.0);

	private static Task<GlobalSystemMediaTransportControlsSessionManager>? _manager;

	private static async Task<GlobalSystemMediaTransportControlsSessionManager?> Manager()
	{
		try
		{
			Task<GlobalSystemMediaTransportControlsSessionManager> task = _manager ??= GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask();
			return await task.WaitAsync(TimeSpan.FromSeconds(3.0)).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (Exception ex)
		{
			_manager = null;
			Log.Write("Assistant: media sessions unavailable: " + ex.Message);
			return null;
		}
	}

	/// <summary>Pauses (or, when it can't pause, stops) every session that is playing; how many did, −1 when the sessions can't be read.</summary>
	public static async Task<int> PauseAll()
	{
		GlobalSystemMediaTransportControlsSessionManager? manager = await Manager().ConfigureAwait(continueOnCapturedContext: false);
		if (manager == null)
		{
			return -1;
		}
		int count = 0;
		IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions;
		try
		{
			sessions = manager.GetSessions();
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: media sessions: " + ex.Message);
			return -1;
		}
		foreach (GlobalSystemMediaTransportControlsSession session in sessions)
		{
			try
			{
				GlobalSystemMediaTransportControlsSessionPlaybackInfo playbackInfo = session.GetPlaybackInfo();
				if (playbackInfo.PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
				{
					continue;
				}
				bool flag = playbackInfo.Controls.IsPauseEnabled && await session.TryPauseAsync().AsTask().WaitAsync(CallTimeout).ConfigureAwait(continueOnCapturedContext: false);
				if (!flag && playbackInfo.Controls.IsStopEnabled)
				{
					flag = await session.TryStopAsync().AsTask().WaitAsync(CallTimeout).ConfigureAwait(continueOnCapturedContext: false);
				}
				if (flag)
				{
					count++;
				}
				Log.Write($"Assistant: stop {session.SourceAppUserModelId}: {(flag ? "paused" : "refused")}");
			}
			catch (Exception ex2)
			{
				Log.Write("Assistant: stop " + session.SourceAppUserModelId + ": " + ex2.Message);
			}
		}
		return count;
	}

	/// <summary>True when an app's media session (matched by its ids and process names) exists.</summary>
	public static async Task<bool> HasSession(CatalogApp app)
	{
		return await SessionOf(app).ConfigureAwait(continueOnCapturedContext: false) != null;
	}

	/// <summary>Waits up to <paramref name="wait"/> for the app's session and plays it; false when none showed up.</summary>
	public static async Task<bool> PlayIn(CatalogApp app, TimeSpan wait)
	{
		DateTime until = DateTime.UtcNow + wait;
		do
		{
			GlobalSystemMediaTransportControlsSession? session = await SessionOf(app).ConfigureAwait(continueOnCapturedContext: false);
			if (session != null)
			{
				try
				{
					if (session.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
					{
						return true;
					}
					return await session.TryPlayAsync().AsTask().WaitAsync(CallTimeout).ConfigureAwait(continueOnCapturedContext: false);
				}
				catch (Exception ex)
				{
					Log.Write("Assistant: play in " + app.Id + ": " + ex.Message);
					return false;
				}
			}
			await Task.Delay(400).ConfigureAwait(continueOnCapturedContext: false);
		}
		while (DateTime.UtcNow < until);
		return false;
	}

	/// <summary>The catalog app a session id belongs to, for «what plays» questions; null for unknown players.</summary>
	public static CatalogApp? AppOfSession(string sourceAppId)
	{
		if (sourceAppId.Length == 0)
		{
			return null;
		}
		return AppCatalog.All.FirstOrDefault((CatalogApp a) => !a.Is(AppTraits.Browser) && Matches(a, sourceAppId));
	}

	internal static bool Matches(CatalogApp app, string sourceAppId)
	{
		string id = sourceAppId.ToLowerInvariant();
		if (!app.MediaIds.Any((string m) => id.Contains(m.ToLowerInvariant(), StringComparison.Ordinal)))
		{
			return app.Processes.Any((string p) => id.Contains(p.ToLowerInvariant(), StringComparison.Ordinal));
		}
		return true;
	}

	private static async Task<GlobalSystemMediaTransportControlsSession?> SessionOf(CatalogApp app)
	{
		GlobalSystemMediaTransportControlsSessionManager? manager = await Manager().ConfigureAwait(continueOnCapturedContext: false);
		if (manager == null)
		{
			return null;
		}
		try
		{
			return manager.GetSessions().FirstOrDefault((GlobalSystemMediaTransportControlsSession s) => Matches(app, s.SourceAppUserModelId ?? ""));
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: media sessions: " + ex.Message);
			return null;
		}
	}

	/// <summary>A media key (play/pause, stop, next, previous) for players that only listen to the keyboard.</summary>
	public static bool Press(ushort key)
	{
		return DesktopControl.Send(key);
	}
}
