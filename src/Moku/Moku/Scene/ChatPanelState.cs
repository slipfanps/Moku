using System.Collections.Generic;

namespace Moku.Scene;

public readonly record struct ChatPanelState(bool Running, bool DrawerOpen, IReadOnlyList<string> Status);
