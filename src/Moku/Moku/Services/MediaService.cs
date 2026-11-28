using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Media;
using SkiaSharp;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Moku.Services;

public sealed class MediaService : IDisposable
{
	private sealed record SourceFilter(string Mode, IReadOnlyList<string> Apps);

	private readonly record struct Clock(bool IsPlaying, MediaTimeline Timeline, bool CanSeek, bool CanSkipNext, bool CanSkipPrevious);

	private readonly object _gate = new object();

	private readonly List<GlobalSystemMediaTransportControlsSession> _attached = new List<GlobalSystemMediaTransportControlsSession>();

	private GlobalSystemMediaTransportControlsSessionManager? _manager;

	private GlobalSystemMediaTransportControlsSession? _session;

	private string _lastPlayingId = "";

	private ulong _artworkHash;

	private int _artworkVersion;

	private SKImage? _pendingArtwork;

	private byte[]? _artworkBytes;

	private readonly object _publish = new object();

	private int _refreshRunning;

	private volatile bool _refreshDirty;

	private TimeSpan _startTime;

	private GlobalSystemMediaTransportControlsSession? _metaSession;

	private TimelineReport? _lastReport;

	private static readonly TimeSpan RetryAfterTimeout = TimeSpan.FromSeconds(5L);

	private static readonly TimeSpan RetryAfterError = TimeSpan.FromMilliseconds(750L);

	private const int MaxRefreshRetries = 20;

	private int _refreshFailures;

	private volatile SourceFilter _sources = new SourceFilter("all", Array.Empty<string>());

	private readonly HashSet<string> _seenApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private bool _disposed;

	private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(3L);

	private static readonly bool ClockDebug = Environment.GetEnvironmentVariable("MOKU_MEDIA_DEBUG") == "1";

	private static readonly string DemoTitle = Environment.GetEnvironmentVariable("MOKU_DEMO_MEDIA_TITLE") ?? "";

	private const int MaxArtworkPixels = 512;

	private static readonly TimeSpan ManagerTimeout = TimeSpan.FromSeconds(10L);

	private const int ManagerAttempts = 3;

	private static readonly TimeSpan[] ArtworkRechecks = new TimeSpan[2]
	{
		TimeSpan.FromSeconds(0.8),
		TimeSpan.FromSeconds(2.5)
	};

	public MediaSnapshot Snapshot { get; private set; } = MediaSnapshot.Empty;

	public byte[]? ArtworkBytes
	{
		get
		{
			lock (_gate)
			{
				return _artworkBytes;
			}
		}
	}

	public event Action? Changed;

	private void LogClock(string how)
	{
		if (ClockDebug)
		{
			MediaTimeline timeline = Snapshot.Timeline;
			Log.Write($"Media clock ({how}): {timeline.PositionAt(DateTimeOffset.UtcNow).TotalSeconds:0.00} s, playing={timeline.IsPlaying}, rate={timeline.Rate}");
		}
	}

	public async Task StartAsync()
	{
		for (int attempt = 1; attempt <= 3; attempt++)
		{
			if (_disposed)
			{
				break;
			}
			try
			{
				GlobalSystemMediaTransportControlsSessionManager globalSystemMediaTransportControlsSessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().WaitAsync(ManagerTimeout);
				if (!_disposed)
				{
					_manager = globalSystemMediaTransportControlsSessionManager;
					globalSystemMediaTransportControlsSessionManager.CurrentSessionChanged += OnManagerSessionChanged;
					globalSystemMediaTransportControlsSessionManager.SessionsChanged += OnManagerSessionsChanged;
					Reattach();
				}
				break;
			}
			catch (TimeoutException) when (attempt < 3)
			{
				Log.Write("MediaService: the media manager did not answer; asking again");
			}
			catch (Exception ex2)
			{
				Log.Write("MediaService unavailable: " + ex2.Message);
				break;
			}
		}
	}

	public bool TryTakeArtwork(ref int seenVersion, out SKImage? image)
	{
		lock (_gate)
		{
			image = null;
			if (seenVersion == _artworkVersion)
			{
				return false;
			}
			seenVersion = _artworkVersion;
			image = _pendingArtwork;
			_pendingArtwork = null;
			return true;
		}
	}

	public void SetSources(string mode, IReadOnlyList<string> apps)
	{
		SourceFilter sourceFilter = new SourceFilter(MediaSources.Mode(mode), apps);
		SourceFilter sources = _sources;
		if (!(sources.Mode == sourceFilter.Mode) || !sources.Apps.SequenceEqual<string>(sourceFilter.Apps, StringComparer.OrdinalIgnoreCase))
		{
			_sources = sourceFilter;
			SelectSession();
		}
	}

	public IReadOnlyList<string> SeenApps()
	{
		lock (_seenApps)
		{
			return new global::_003C_003Ez__ReadOnlyArray<string>(_seenApps.ToArray());
		}
	}

	public void TogglePlayPause()
	{
		Fire((GlobalSystemMediaTransportControlsSession s) => s.TryTogglePlayPauseAsync());
	}

	public void SkipNext()
	{
		Fire((GlobalSystemMediaTransportControlsSession s) => s.TrySkipNextAsync());
	}

	public void SkipPrevious()
	{
		Fire((GlobalSystemMediaTransportControlsSession s) => s.TrySkipPreviousAsync());
	}

	public void Seek(double progress)
	{
		MediaSnapshot snapshot = Snapshot;
		if (!snapshot.CanSeek || !snapshot.Timeline.HasDuration)
		{
			return;
		}
		TimeSpan timeSpan = TimeSpan.FromTicks((long)((double)snapshot.Timeline.Duration.Ticks * Math.Clamp(progress, 0.0, 1.0)));
		long ticks = (_startTime + timeSpan).Ticks;
		lock (_publish)
		{
			if ((object)Snapshot == snapshot)
			{
				Snapshot = snapshot with
				{
					Timeline = snapshot.Timeline with
					{
						Position = timeSpan,
						LastUpdated = DateTimeOffset.UtcNow
					}
				};
			}
		}
		this.Changed?.Invoke();
		Fire((GlobalSystemMediaTransportControlsSession s) => s.TryChangePlaybackPositionAsync(ticks), delegate
		{
			lock (_publish)
			{
				_lastReport = null;
			}
			RefreshTimeline();
		});
	}

	private void Fire(Func<GlobalSystemMediaTransportControlsSession, IAsyncOperation<bool>> command, Action? refused = null)
	{
		GlobalSystemMediaTransportControlsSession session = _session;
		if ((object)session == null)
		{
			return;
		}
		Task.Run(async delegate
		{
			try
			{
				if (!(await command(session).AsTask().WaitAsync(ReadTimeout)))
				{
					refused?.Invoke();
				}
			}
			catch (TimeoutException)
			{
				Log.Write("Media command: the player did not answer in time");
			}
			catch (Exception ex2)
			{
				Log.Write("Media command failed: " + ex2.Message);
			}
		});
	}

	private void Reattach()
	{
		if (_disposed)
		{
			return;
		}
		try
		{
			lock (_attached)
			{
				if (_disposed)
				{
					return;
				}
				foreach (GlobalSystemMediaTransportControlsSession item in _attached)
				{
					Unhook(item);
				}
				_attached.Clear();
				IReadOnlyList<GlobalSystemMediaTransportControlsSession> readOnlyList = _manager?.GetSessions();
				if (readOnlyList != null)
				{
					foreach (GlobalSystemMediaTransportControlsSession item2 in readOnlyList)
					{
						item2.MediaPropertiesChanged += OnPropertiesChanged;
						item2.PlaybackInfoChanged += OnPlaybackChanged;
						item2.TimelinePropertiesChanged += OnTimelineChanged;
						_attached.Add(item2);
					}
				}
			}
			SelectSession();
		}
		catch (Exception ex)
		{
			Log.Write("Media reattach: " + ex.Message);
		}
	}

	private void Unhook(GlobalSystemMediaTransportControlsSession session)
	{
		session.MediaPropertiesChanged -= OnPropertiesChanged;
		session.PlaybackInfoChanged -= OnPlaybackChanged;
		session.TimelinePropertiesChanged -= OnTimelineChanged;
	}

	private void SelectSession()
	{
		if (_disposed)
		{
			return;
		}
		try
		{
			IReadOnlyList<GlobalSystemMediaTransportControlsSession> readOnlyList = _manager?.GetSessions();
			if (readOnlyList == null || readOnlyList.Count == 0)
			{
				Show(null);
				return;
			}
			if (DemoTitle.Length > 0)
			{
				Show(TitledSession(readOnlyList));
				return;
			}
			SourceFilter sources = _sources;
			List<GlobalSystemMediaTransportControlsSession> list = new List<GlobalSystemMediaTransportControlsSession>(readOnlyList.Count);
			foreach (GlobalSystemMediaTransportControlsSession item in readOnlyList)
			{
				string text = item.SourceAppUserModelId ?? "";
				if (text.Length > 0)
				{
					lock (_seenApps)
					{
						_seenApps.Add(text);
					}
				}
				if (MediaSources.Allows(sources.Mode, sources.Apps, text))
				{
					list.Add(item);
				}
			}
			if (list.Count == 0)
			{
				Show(null);
				return;
			}
			foreach (GlobalSystemMediaTransportControlsSession item2 in list)
			{
				if (StatusOf(item2) == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
				{
					_lastPlayingId = item2.SourceAppUserModelId ?? "";
				}
			}
			string currentId;
			try
			{
				currentId = _manager?.GetCurrentSession()?.SourceAppUserModelId ?? "";
			}
			catch
			{
				currentId = "";
			}
			SessionFacts[] array = new SessionFacts[list.Count];
			for (int i = 0; i < list.Count; i++)
			{
				array[i] = FactsOf(list[i]);
			}
			int num = SessionPolicy.Choose(array, currentId, _lastPlayingId);
			Show((num >= 0) ? list[num] : null);
		}
		catch (Exception ex)
		{
			Log.Write("Media select: " + ex.Message);
		}
	}

	private static GlobalSystemMediaTransportControlsSession? TitledSession(IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions)
	{
		foreach (GlobalSystemMediaTransportControlsSession session in sessions)
		{
			try
			{
				Task<GlobalSystemMediaTransportControlsSessionMediaProperties> task = session.TryGetMediaPropertiesAsync().AsTask();
				if (task.Wait(ReadTimeout))
				{
					GlobalSystemMediaTransportControlsSessionMediaProperties result = task.Result;
					if ((object)result != null && result.Title?.Contains(DemoTitle, StringComparison.OrdinalIgnoreCase) == true)
					{
						return session;
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Media demo title: " + ex.Message);
			}
		}
		return null;
	}

	private static SessionFacts FactsOf(GlobalSystemMediaTransportControlsSession session)
	{
		try
		{
			GlobalSystemMediaTransportControlsSessionPlaybackInfo playbackInfo = session.GetPlaybackInfo();
			GlobalSystemMediaTransportControlsSessionPlaybackControls controls = playbackInfo.Controls;
			return new SessionFacts(session.SourceAppUserModelId ?? "", Map(playbackInfo.PlaybackStatus), controls.IsPlaybackPositionEnabled, controls.IsNextEnabled, controls.IsPauseEnabled);
		}
		catch
		{
			return new SessionFacts(session.SourceAppUserModelId ?? "", PlaybackState.Closed, HasTimeline: false, HasNext: false, HasPause: false);
		}
	}

	private static PlaybackState Map(GlobalSystemMediaTransportControlsSessionPlaybackStatus status)
	{
		return status switch
		{
			GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => PlaybackState.Playing, 
			GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => PlaybackState.Paused, 
			GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped => PlaybackState.Stopped, 
			GlobalSystemMediaTransportControlsSessionPlaybackStatus.Changing => PlaybackState.Changing, 
			GlobalSystemMediaTransportControlsSessionPlaybackStatus.Opened => PlaybackState.Opened, 
			_ => PlaybackState.Closed, 
		};
	}

	private static GlobalSystemMediaTransportControlsSessionPlaybackStatus StatusOf(GlobalSystemMediaTransportControlsSession session)
	{
		try
		{
			return session.GetPlaybackInfo().PlaybackStatus;
		}
		catch
		{
			return GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed;
		}
	}

	private void Show(GlobalSystemMediaTransportControlsSession? session)
	{
		if ((object)session != null && (object)session == _session && (object)session == _metaSession)
		{
			RefreshTimeline();
			return;
		}
		_session = session;
		RequestRefresh();
	}

	private void OnPropertiesChanged(GlobalSystemMediaTransportControlsSession s, object e)
	{
		if (IsShown(s))
		{
			RequestRefresh();
		}
	}

	private void OnPlaybackChanged(GlobalSystemMediaTransportControlsSession s, object e)
	{
		SelectSession();
	}

	private void OnTimelineChanged(GlobalSystemMediaTransportControlsSession s, object e)
	{
		if (IsShown(s))
		{
			RefreshTimeline();
		}
	}

	private bool IsShown(GlobalSystemMediaTransportControlsSession sender)
	{
		GlobalSystemMediaTransportControlsSession session = _session;
		if ((object)session == null)
		{
			return false;
		}
		if ((object)sender == session)
		{
			return true;
		}
		try
		{
			return string.Equals(sender.SourceAppUserModelId, session.SourceAppUserModelId, StringComparison.OrdinalIgnoreCase);
		}
		catch
		{
			return false;
		}
	}

	private void RefreshTimeline()
	{
		if (_disposed)
		{
			return;
		}
		GlobalSystemMediaTransportControlsSession session = _session;
		if ((object)session == null)
		{
			return;
		}
		try
		{
			lock (_publish)
			{
				MediaSnapshot snapshot = Snapshot;
				if (!snapshot.HasSession || (object)session != _metaSession)
				{
					return;
				}
				Clock clock = ReadClock(session, continues: true);
				if (snapshot.Timeline.HasDuration && clock.Timeline.HasDuration && (clock.Timeline.Duration - snapshot.Timeline.Duration).Duration() >= Lyrics.LengthJitter)
				{
					RequestRefresh();
				}
				Snapshot = snapshot with
				{
					IsPlaying = clock.IsPlaying,
					Timeline = clock.Timeline,
					CanSeek = clock.CanSeek,
					CanSkipNext = clock.CanSkipNext,
					CanSkipPrevious = clock.CanSkipPrevious
				};
			}
			LogClock("timeline");
			this.Changed?.Invoke();
		}
		catch (Exception ex)
		{
			Log.Write("Media timeline: " + ex.Message);
		}
	}

	private Clock ReadClock(GlobalSystemMediaTransportControlsSession session, bool continues)
	{
		GlobalSystemMediaTransportControlsSessionPlaybackInfo playbackInfo = session.GetPlaybackInfo();
		GlobalSystemMediaTransportControlsSessionTimelineProperties timelineProperties = session.GetTimelineProperties();
		bool isPlaying = (object)playbackInfo != null && playbackInfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
		bool canSeek = playbackInfo?.Controls.IsPlaybackPositionEnabled ?? false;
		bool canSkipNext = playbackInfo?.Controls.IsNextEnabled ?? false;
		bool canSkipPrevious = playbackInfo?.Controls.IsPreviousEnabled ?? false;
		if ((object)timelineProperties == null)
		{
			_lastReport = null;
			return new Clock(isPlaying, MediaTimeline.Empty, canSeek, canSkipNext, canSkipPrevious);
		}
		_startTime = timelineProperties.StartTime;
		DateTimeOffset utcNow = DateTimeOffset.UtcNow;
		DateTimeOffset lastUpdatedTime = timelineProperties.LastUpdatedTime;
		DateTimeOffset? stamp = ((lastUpdatedTime.Year < 2000 || lastUpdatedTime > utcNow + TimeSpan.FromSeconds(5L)) ? ((DateTimeOffset?)null) : new DateTimeOffset?(lastUpdatedTime));
		TimelineReport timelineReport = new TimelineReport(timelineProperties.Position - timelineProperties.StartTime, timelineProperties.EndTime - timelineProperties.StartTime, stamp, isPlaying, playbackInfo?.PlaybackRate ?? 1.0);
		MediaTimeline timeline = MediaTimeline.Follow(Snapshot.Timeline, continues ? _lastReport : ((TimelineReport?)null), timelineReport, utcNow);
		_lastReport = timelineReport;
		return new Clock(isPlaying, timeline, canSeek, canSkipNext, canSkipPrevious);
	}

	private void RequestRefresh()
	{
		if (_disposed)
		{
			return;
		}
		_refreshDirty = true;
		if (Interlocked.CompareExchange(ref _refreshRunning, 1, 0) != 0)
		{
			return;
		}
		Task.Run(async delegate
		{
			try
			{
				while (_refreshDirty && !_disposed)
				{
					_refreshDirty = false;
					await RefreshCoreAsync();
				}
			}
			finally
			{
				Interlocked.Exchange(ref _refreshRunning, 0);
				if (_refreshDirty && !_disposed)
				{
					RequestRefresh();
				}
			}
		});
	}

	private async Task RefreshCoreAsync()
	{
		_ = 1;
		try
		{
			GlobalSystemMediaTransportControlsSession session = _session;
			if ((object)session == null)
			{
				lock (_publish)
				{
					Snapshot = MediaSnapshot.Empty;
					_metaSession = null;
				}
				SetArtwork(null, 0uL);
				this.Changed?.Invoke();
				return;
			}
			GlobalSystemMediaTransportControlsSessionMediaProperties props = await session.TryGetMediaPropertiesAsync().AsTask().WaitAsync(ReadTimeout);
			int artworkVersion = _artworkVersion;
			IRandomAccessStreamReference randomAccessStreamReference = props?.Thumbnail;
			byte[] array = ((randomAccessStreamReference == null) ? null : (await ReadThumbnailAsync(randomAccessStreamReference)));
			byte[] array2 = array;
			byte[] array3 = BrowserVideoArt.Better(session.SourceAppUserModelId, props?.Title, array2, RequestRefresh);
			if (array3 != null)
			{
				array2 = array3;
			}
			ulong num = ((array2 == null) ? 0 : Hash(array2));
			SKImage? decodedArt = ((num != _artworkHash && array2 != null) ? Decode(array2) : null);
			lock (_publish)
			{
				if ((object)session != _session)
				{
					decodedArt?.Dispose();
					return;
				}
				if (num != _artworkHash)
				{
					artworkVersion = SetArtwork(decodedArt, num, array2);
					decodedArt = null;
				}
				else
				{
					decodedArt?.Dispose();
				}
				bool flag = Snapshot.HasSession && (object)session == _metaSession && Snapshot.Title == (props?.Title ?? "") && Snapshot.Artist == (props?.Artist ?? "");
				if (!flag)
				{
					RecheckArtwork();
				}
				Clock clock = ReadClock(session, flag);
				Snapshot = new MediaSnapshot(HasSession: true, clock.IsPlaying, props?.Title ?? "", props?.Artist ?? "", session.SourceAppUserModelId ?? "", clock.Timeline, clock.CanSeek, clock.CanSkipNext, clock.CanSkipPrevious, artworkVersion, props?.AlbumTitle ?? "");
				_metaSession = session;
			}
			LogClock("full");
			Interlocked.Exchange(ref _refreshFailures, 0);
			this.Changed?.Invoke();
		}
		catch (TimeoutException)
		{
			Log.Write("Media refresh: the player did not answer in time; asking again shortly");
			Task.Delay(RetryAfterTimeout).ContinueWith(delegate
			{
				RequestRefresh();
			}, TaskScheduler.Default);
		}
		catch (Exception ex2)
		{
			int num2 = Interlocked.Increment(ref _refreshFailures);
			if (num2 == 1)
			{
				Log.Write($"Media refresh: {ex2.GetType().Name} 0x{ex2.HResult:X8} {ex2.Message}; asking again in a moment");
			}
			if (num2 <= 20)
			{
				Task.Delay(RetryAfterError).ContinueWith(delegate
				{
					RequestRefresh();
				}, TaskScheduler.Default);
			}
		}
	}

	private void RecheckArtwork()
	{
		TimeSpan[] artworkRechecks = ArtworkRechecks;
		for (int i = 0; i < artworkRechecks.Length; i++)
		{
			Task.Delay(artworkRechecks[i]).ContinueWith(delegate
			{
				RequestRefresh();
			}, TaskScheduler.Default);
		}
	}

	private static async Task<byte[]?> ReadThumbnailAsync(IRandomAccessStreamReference reference)
	{
		for (int attempt = 0; attempt < 2; attempt++)
		{
			try
			{
				using IRandomAccessStreamWithContentType stream = await reference.OpenReadAsync().AsTask().WaitAsync(ReadTimeout);
				using Stream net = stream.AsStreamForRead();
				using MemoryStream buffer = new MemoryStream();
				await net.CopyToAsync(buffer).WaitAsync(ReadTimeout);
				if (buffer.Length == 0L)
				{
					throw new IOException("empty thumbnail stream");
				}
				return buffer.ToArray();
			}
			catch (Exception ex) when (attempt == 0)
			{
				Log.Write("Thumbnail retry: " + ex.Message);
				await Task.Delay(200);
			}
			catch (Exception ex2)
			{
				Log.Write("Thumbnail read failed: " + ex2.Message);
			}
		}
		return null;
	}

	private static SKImage? Decode(byte[] bytes)
	{
		try
		{
			using SKData data = SKData.CreateCopy(bytes);
			using SKCodec sKCodec = SKCodec.Create(data);
			if (sKCodec == null)
			{
				return null;
			}
			using SKBitmap sKBitmap = ImageScale.Decode(sKCodec, 512);
			return (sKBitmap == null) ? null : SKImage.FromBitmap(sKBitmap);
		}
		catch (Exception ex)
		{
			Log.Write("Thumbnail decode failed: " + ex.Message);
			return null;
		}
	}

	private static ulong Hash(byte[] bytes)
	{
		ulong num = 14695981039346656037uL;
		foreach (byte b in bytes)
		{
			num = (num ^ b) * 1099511628211L;
		}
		if (num != 0L)
		{
			return num;
		}
		return 1uL;
	}

	private int SetArtwork(SKImage? image, ulong hash, byte[]? bytes = null)
	{
		lock (_gate)
		{
			_artworkHash = hash;
			_artworkBytes = bytes;
			_pendingArtwork?.Dispose();
			_pendingArtwork = image;
			return ++_artworkVersion;
		}
	}

	private void OnManagerSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
	{
		Reattach();
	}

	private void OnManagerSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
	{
		Reattach();
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		GlobalSystemMediaTransportControlsSessionManager? manager = _manager;
		if (manager != null)
		{
			try
			{
				manager.CurrentSessionChanged -= OnManagerSessionChanged;
				manager.SessionsChanged -= OnManagerSessionsChanged;
			}
			catch
			{
			}
		}
		lock (_attached)
		{
			foreach (GlobalSystemMediaTransportControlsSession item in _attached)
			{
				Unhook(item);
			}
			_attached.Clear();
		}
		lock (_gate)
		{
			_pendingArtwork?.Dispose();
			_pendingArtwork = null;
		}
	}
}
