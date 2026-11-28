namespace Moku.Services;

public sealed record CameraFrame(byte[] Pixels, int Width, int Height, int Stride, long Version);
