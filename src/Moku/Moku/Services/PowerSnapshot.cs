namespace Moku.Services;

public readonly record struct PowerSnapshot(bool HasBattery, int Percent, bool OnAc, bool IsCharging, int SecondsRemaining = -1);
