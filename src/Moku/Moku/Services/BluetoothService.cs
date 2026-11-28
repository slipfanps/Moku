using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace Moku.Services;

public sealed class BluetoothService : IDisposable
{
	private const string BatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";

	private const string NameKey = "System.ItemNameDisplay";

	private const string CodMajorKey = "System.Devices.Aep.Bluetooth.Cod.Major";

	private const int CodMajorAudioVideo = 4;

	private readonly Dictionary<string, BluetoothDeviceInfo> _devices = new Dictionary<string, BluetoothDeviceInfo>();

	private readonly List<DeviceWatcher> _watchers = new List<DeviceWatcher>();

	private readonly object _gate = new object();

	private int _pendingEnumerations;

	public IReadOnlyList<BluetoothDeviceInfo> Devices
	{
		get
		{
			lock (_gate)
			{
				return _devices.Values.ToArray();
			}
		}
	}

	private bool Enumerating => Volatile.Read(in _pendingEnumerations) > 0;

	public event Action<BluetoothEvent, BluetoothDeviceInfo>? Changed;

	public void Start()
	{
		try
		{
			StartWatcher(BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected));
			StartWatcher(BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected));
		}
		catch (Exception ex)
		{
			Log.Write("BluetoothService unavailable: " + ex.Message);
		}
	}

	private void StartWatcher(string selector)
	{
		DeviceWatcher deviceWatcher = DeviceInformation.CreateWatcher(selector, new global::_003C_003Ez__ReadOnlyArray<string>(new string[3] { "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2", "System.ItemNameDisplay", "System.Devices.Aep.Bluetooth.Cod.Major" }), DeviceInformationKind.AssociationEndpoint);
		Interlocked.Increment(ref _pendingEnumerations);
		deviceWatcher.Added += delegate(DeviceWatcher _, DeviceInformation info)
		{
			Upsert(info.Id, info.Name, info.Properties, added: true);
		};
		deviceWatcher.Updated += delegate(DeviceWatcher _, DeviceInformationUpdate update)
		{
			Upsert(update.Id, null, update.Properties, added: false);
		};
		deviceWatcher.Removed += delegate(DeviceWatcher _, DeviceInformationUpdate update)
		{
			Remove(update.Id);
		};
		deviceWatcher.EnumerationCompleted += delegate
		{
			Interlocked.Decrement(ref _pendingEnumerations);
		};
		deviceWatcher.Start();
		_watchers.Add(deviceWatcher);
	}

	private void Upsert(string id, string? name, IReadOnlyDictionary<string, object> props, bool added)
	{
		BluetoothDeviceInfo bluetoothDeviceInfo;
		BluetoothEvent arg;
		lock (_gate)
		{
			_devices.TryGetValue(id, out var value);
			object value2;
			string name2 = name ?? (props.TryGetValue("System.ItemNameDisplay", out value2) ? (value2 as string) : null) ?? value.Name ?? "Bluetooth device";
			object value3;
			int? num = ((props.TryGetValue("{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2", out value3) && value3 is byte b && b <= 100) ? new int?(b) : value.BatteryPercent);
			object value4;
			bool isAudio = (props.TryGetValue("System.Devices.Aep.Bluetooth.Cod.Major", out value4) && Convert.ToInt32(value4) == 4) || value.IsAudio;
			bluetoothDeviceInfo = new BluetoothDeviceInfo(id, name2, num, isAudio);
			bool flag = value.Id == null;
			_devices[id] = bluetoothDeviceInfo;
			if (Enumerating)
			{
				return;
			}
			if (flag || added)
			{
				arg = BluetoothEvent.Connected;
			}
			else
			{
				if (num == value.BatteryPercent)
				{
					return;
				}
				arg = BluetoothEvent.BatteryChanged;
			}
		}
		this.Changed?.Invoke(arg, bluetoothDeviceInfo);
	}

	private void Remove(string id)
	{
		BluetoothDeviceInfo value;
		lock (_gate)
		{
			if (!_devices.Remove(id, out value) || Enumerating)
			{
				return;
			}
		}
		this.Changed?.Invoke(BluetoothEvent.Disconnected, value);
	}

	public void Dispose()
	{
		foreach (DeviceWatcher watcher in _watchers)
		{
			try
			{
				watcher.Stop();
			}
			catch
			{
			}
		}
		_watchers.Clear();
	}
}
