namespace Moku.Scene;

public readonly record struct MusicVolume(bool Available, float Level, bool Muted, double ShownUntil);
