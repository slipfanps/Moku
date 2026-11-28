namespace Moku.Core.Integrations;

public readonly record struct IslandCaptureInput(bool HideChosen, bool GlassReadsScreen, bool OwnShotActive, bool OwnRecording, bool CardShowing, bool AtRest, double Now);
