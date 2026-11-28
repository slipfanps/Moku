using System;

namespace Moku.Core.Integrations;

public sealed record Tile(string Id, string Title, string Value, string Detail, float? Progress, TileState State, DateTimeOffset UpdatedAt, DateTimeOffset ExpiresAt);
