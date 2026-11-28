using System;

namespace Moku.Core.Store;

public readonly record struct RatingPromptFacts(int DaysOfUse, RatingWin Win, bool IsIdle, string AppVersion, string? LastPromptedVersion, DateTimeOffset? LastPromptedAt, bool HasRated);
