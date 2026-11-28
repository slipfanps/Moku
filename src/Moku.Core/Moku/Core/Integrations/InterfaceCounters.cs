namespace Moku.Core.Integrations;

public readonly record struct InterfaceCounters(ulong Luid, uint Type, bool IsHardware, bool IsFilter, bool IsUp, ulong Received, ulong Sent);
