namespace Moku.Core.Diagnostics;

public readonly record struct GpuAdapterLoad(long Luid, double Percent, double FocusPercent);
