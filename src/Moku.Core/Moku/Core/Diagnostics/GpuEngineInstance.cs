namespace Moku.Core.Diagnostics;

public readonly record struct GpuEngineInstance(int Pid, long Luid, int Physical, int Engine, string EngineType);
