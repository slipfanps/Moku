using System;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace Moku.Services;

public sealed class AudioService : IMMNotificationClient, IDisposable
{
	private readonly object _gate = new object();

	private MMDeviceEnumerator? _enumerator;

	private MMDevice? _device;

	private bool _disposed;

	public VolumeSnapshot Snapshot { get; private set; } = new VolumeSnapshot(0f, Muted: false);

	public event Action? Changed;

	public event Action? DefaultDeviceChanged;

	public void Start()
	{
		try
		{
			_enumerator = new MMDeviceEnumerator();
			_enumerator.RegisterEndpointNotificationCallback(this);
			Bind();
		}
		catch (Exception ex)
		{
			Log.Write("AudioService unavailable: " + ex.Message);
		}
	}

	public void Rebind()
	{
		if (!_disposed)
		{
			Bind();
		}
	}

	private void Bind()
	{
		lock (_gate)
		{
			try
			{
				if (_device != null)
				{
					_device.AudioEndpointVolume.OnVolumeNotification -= OnVolumeNotification;
					_device.Dispose();
					_device = null;
				}
				_device = _enumerator?.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
				if (_device != null)
				{
					AudioEndpointVolume audioEndpointVolume = _device.AudioEndpointVolume;
					audioEndpointVolume.OnVolumeNotification += OnVolumeNotification;
					Snapshot = new VolumeSnapshot(audioEndpointVolume.MasterVolumeLevelScalar, audioEndpointVolume.Mute);
				}
			}
			catch (Exception ex)
			{
				Log.Write("Audio bind failed: " + ex.Message);
				Snapshot = new VolumeSnapshot(0f, Muted: true);
			}
		}
	}

	private void OnVolumeNotification(AudioVolumeNotificationData data)
	{
		Snapshot = new VolumeSnapshot(data.MasterVolume, data.Muted);
		this.Changed?.Invoke();
	}

	public float Peak()
	{
		lock (_gate)
		{
			try
			{
				return _device?.AudioMeterInformation.MasterPeakValue ?? 0f;
			}
			catch (Exception)
			{
				return 0f;
			}
		}
	}

	public void SetLevel(float level)
	{
		lock (_gate)
		{
			try
			{
				if (_device != null)
				{
					_device.AudioEndpointVolume.MasterVolumeLevelScalar = Math.Clamp(level, 0f, 1f);
				}
			}
			catch (Exception ex)
			{
				Log.Write("Set volume failed: " + ex.Message);
			}
		}
	}

	public void ToggleMute()
	{
		lock (_gate)
		{
			try
			{
				if (_device != null)
				{
					_device.AudioEndpointVolume.Mute = !_device.AudioEndpointVolume.Mute;
				}
			}
			catch (Exception ex)
			{
				Log.Write("Toggle mute failed: " + ex.Message);
			}
		}
	}

	public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
	{
		if (flow == DataFlow.Render && role == Role.Multimedia && !_disposed)
		{
			this.DefaultDeviceChanged?.Invoke();
		}
	}

	public void OnDeviceStateChanged(string deviceId, DeviceState newState)
	{
	}

	public void OnDeviceAdded(string pwstrDeviceId)
	{
	}

	public void OnDeviceRemoved(string deviceId)
	{
	}

	public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key)
	{
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		lock (_gate)
		{
			try
			{
				if (_device != null)
				{
					_device.AudioEndpointVolume.OnVolumeNotification -= OnVolumeNotification;
					_device.Dispose();
				}
				_enumerator?.UnregisterEndpointNotificationCallback(this);
				_enumerator?.Dispose();
			}
			catch
			{
			}
		}
	}
}
