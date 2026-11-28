namespace Moku.Services;

public readonly record struct BluetoothDeviceInfo(string Id, string Name, int? BatteryPercent, bool IsAudio);
