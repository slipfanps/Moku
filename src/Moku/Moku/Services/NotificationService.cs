using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Integrations;
using Moku.Platform;
using Moku.Scene;
using SkiaSharp;
using Windows.ApplicationModel;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Moku.Services;

public sealed class NotificationService : IDisposable
{
	private readonly SenderIcons _icons = new SenderIcons();

	private static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(3L);

	private static readonly TimeSpan QuietSweepInterval = TimeSpan.FromSeconds(12L);

	private const int QuietSweepsBeforeSlowing = 20;

	private readonly HashSet<uint> _seen = new HashSet<uint>();

	private UserNotificationListener? _listener;

	private Timer? _sweep;

	private int _sweeping;

	private int _quietSweeps;

	private TimeSpan _sweepEvery = SweepInterval;

	private bool _disposed;

	public bool Enabled { get; set; } = true;

	public NotificationAccess Access { get; private set; }

	public event Action<NotificationItem>? Arrived;

	public async Task StartAsync()
	{
		if (!PackageIdentity.IsPackaged)
		{
			Log.Write("Notifications: no package identity, listener unavailable.");
			return;
		}
		try
		{
			_listener = UserNotificationListener.Current;
			UserNotificationListenerAccessStatus userNotificationListenerAccessStatus = await _listener.RequestAccessAsync();
			if (_disposed)
			{
				return;
			}
			Access = ((userNotificationListenerAccessStatus != UserNotificationListenerAccessStatus.Allowed) ? NotificationAccess.Denied : NotificationAccess.Allowed);
			Log.Write($"Notifications: access {userNotificationListenerAccessStatus}.");
			if (Access != NotificationAccess.Allowed)
			{
				return;
			}
			IReadOnlyList<UserNotification> existing = await _listener.GetNotificationsAsync(NotificationKinds.Toast);
			bool subscribe = false;
			lock (_seen)
			{
				if (_disposed)
				{
					return;
				}
				foreach (UserNotification item in existing)
				{
					_seen.Add(item.Id);
				}
				_sweep = new Timer(delegate(object? _)
				{
					_ = SweepAsync();
				}, null, SweepInterval, SweepInterval);
				subscribe = true;
			}
			if (subscribe)
			{
				try
				{
					_listener.NotificationChanged += OnNotificationChanged;
				}
				catch (Exception ex)
				{
					Log.Write("Notifications: no change event (" + ex.Message + "); reading Action Center instead.");
				}
				lock (_seen)
				{
					if (_disposed)
					{
						try
						{
							_listener.NotificationChanged -= OnNotificationChanged;
						}
						catch (Exception)
						{
						}
					}
				}
			}
		}
		catch (Exception ex2)
		{
			Log.Write("Notifications unavailable: " + ex2.Message);
			Access = NotificationAccess.Unavailable;
		}
	}

	private void OnNotificationChanged(UserNotificationListener sender, UserNotificationChangedEventArgs args)
	{
		if (!_disposed)
		{
			Lively();
			if (args.ChangeKind == UserNotificationChangedKind.Added)
			{
				HandleAddedAsync(args.UserNotificationId);
			}
		}
	}

	private void Lively()
	{
		Interlocked.Exchange(ref _quietSweeps, 0);
		Pace(SweepInterval);
	}

	private void Pace(TimeSpan every)
	{
		lock (_seen)
		{
			if (_disposed || _sweep == null || _sweepEvery == every)
			{
				return;
			}
			_sweepEvery = every;
			try
			{
				_sweep.Change(every, every);
			}
			catch (ObjectDisposedException)
			{
			}
		}
	}

	private async Task SweepAsync()
	{
		if (_disposed || (object)_listener == null || !Enabled || Interlocked.Exchange(ref _sweeping, 1) == 1)
		{
			return;
		}
		try
		{
			uint[] before;
			lock (_seen)
			{
				before = _seen.ToArray();
			}
			IReadOnlyList<UserNotification> notifications = await _listener.GetNotificationsAsync(NotificationKinds.Toast);
			bool fresh = false;
			foreach (UserNotification item in notifications)
			{
				bool flag;
				lock (_seen)
				{
					flag = !_seen.Contains(item.Id);
				}
				if (flag)
				{
					fresh = true;
					await HandleAsync(item);
				}
			}
			Forget(before, notifications);
			if (fresh)
			{
				Lively();
			}
			else if (Interlocked.Increment(ref _quietSweeps) >= 20)
			{
				Pace(QuietSweepInterval);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Notification sweep failed: " + ex.Message);
		}
		finally
		{
			Interlocked.Exchange(ref _sweeping, 0);
		}
	}

	private void Forget(uint[] before, IReadOnlyList<UserNotification> now)
	{
		if (before.Length == 0)
		{
			return;
		}
		HashSet<uint> hashSet = new HashSet<uint>(now.Count);
		foreach (UserNotification item2 in now)
		{
			hashSet.Add(item2.Id);
		}
		lock (_seen)
		{
			foreach (uint item in before)
			{
				if (!hashSet.Contains(item))
				{
					_seen.Remove(item);
				}
			}
		}
	}

	private async Task HandleAddedAsync(uint id)
	{
		if (_disposed || (object)_listener == null)
		{
			return;
		}
		try
		{
			lock (_seen)
			{
				if (_seen.Contains(id))
				{
					return;
				}
			}
			UserNotification userNotification = (await _listener.GetNotificationsAsync(NotificationKinds.Toast)).FirstOrDefault((UserNotification n) => n.Id == id);
			if ((object)userNotification != null)
			{
				await HandleAsync(userNotification);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Notification read failed: " + ex.Message);
		}
	}

	private async Task HandleAsync(UserNotification notification)
	{
		uint id = notification.Id;
		lock (_seen)
		{
			if (!_seen.Add(id))
			{
				return;
			}
		}
		if (!Enabled)
		{
			return;
		}
		try
		{
			NotificationBinding notificationBinding = notification.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric) ?? notification.Notification.Visual.Bindings.FirstOrDefault();
			string appName = notification.AppInfo.DisplayInfo.DisplayName ?? "";
			string appId = notification.AppInfo.AppUserModelId ?? "";
			string family = PackageFamilyOf(notification.AppInfo);
			NoticeText text = NoticeText.FromToast((from t in notificationBinding?.GetTextElements()
				select t.Text) ?? Array.Empty<string>(), appName);
			SKImage icon = await _icons.ForAsync(notification, appId, appName);
			this.Arrived?.Invoke(new NotificationItem(id, appName, appId, text.Title, text.Body, icon, NoticeGlyph.None, text.Lines, family));
		}
		catch (Exception ex)
		{
			Log.Write("Notification read failed: " + ex.Message);
		}
	}

	private static string PackageFamilyOf(AppInfo info)
	{
		try
		{
			return info.PackageFamilyName ?? "";
		}
		catch (Exception)
		{
			return "";
		}
	}

	public static void OpenSender(NotificationItem item)
	{
		NoticeLaunch launch = item.Launch;
		if (launch.CanOpen)
		{
			Task.Run(delegate
			{
				AppActivation.Open(launch, item.AppName);
			});
		}
	}

	public void Dispose()
	{
		lock (_seen)
		{
			_disposed = true;
			_sweep?.Dispose();
		}
		if (_listener != null)
		{
			try
			{
				_listener.NotificationChanged -= OnNotificationChanged;
			}
			catch (Exception)
			{
			}
		}
		_icons.Dispose();
	}
}
