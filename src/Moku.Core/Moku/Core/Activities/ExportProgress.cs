namespace Moku.Core.Activities;

public readonly record struct ExportProgress(string Name, long Bytes, double BytesPerSecond, double Elapsed);
