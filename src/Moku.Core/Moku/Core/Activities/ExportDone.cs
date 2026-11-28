namespace Moku.Core.Activities;

public readonly record struct ExportDone(string Name, long Bytes, double Seconds);
