using System.Collections.Generic;

namespace Moku.Core.Media;

public sealed record MicMutePlan(MicMuteMemory Memory, IReadOnlyList<string> Mute, IReadOnlyList<string> Unmute);
