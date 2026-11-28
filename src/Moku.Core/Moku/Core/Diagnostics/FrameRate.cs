namespace Moku.Core.Diagnostics;

public readonly record struct FrameRate(int Pid, ulong Swapchain, double Fps);
