using System.Collections.Generic;

namespace Moku.Services;

public sealed record RateLine(string Code, double Rate, double? ChangePercent, IReadOnlyList<double> Week);
