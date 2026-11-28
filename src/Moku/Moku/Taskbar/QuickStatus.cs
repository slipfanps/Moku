using Moku.Services;

namespace Moku.Taskbar;

public readonly record struct QuickStatus(NetworkSnapshot Network, float Volume, bool Muted, bool HasBattery, int BatteryPercent, bool Charging);
