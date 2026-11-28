using System;
using System.Windows;

namespace Moku.Configuration;

internal sealed record TourStep(Func<Rect> Spot, string Title, string Body, Action? OnShow = null);
