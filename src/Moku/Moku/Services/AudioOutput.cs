namespace Moku.Services;

public sealed record AudioOutput(string Id, string Name, bool IsDefault, string Full = "");
