using System.Collections.Generic;
using Moku.Services;

namespace Moku.Scene;

public readonly record struct WebState(IReadOnlyList<WebTile> Tiles, string ActiveKey, bool Open, bool Alive);
