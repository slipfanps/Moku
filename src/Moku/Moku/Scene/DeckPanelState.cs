using System.Collections.Generic;
using Moku.Core.Deck;
using Moku.Services;

namespace Moku.Scene;

public readonly record struct DeckPanelState(DeckState State, bool[][] Modules, DeckPendingPhone? Pending, IReadOnlyList<DeckPhoneRow> Phones, string? TypedCode = null, bool HasTutorial = false);
