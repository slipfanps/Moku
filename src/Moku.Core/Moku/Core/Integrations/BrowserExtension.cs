namespace Moku.Core.Integrations;

public sealed record BrowserExtension(string Id, string Name, string Folder, bool Enabled = true, bool Pinned = false);
