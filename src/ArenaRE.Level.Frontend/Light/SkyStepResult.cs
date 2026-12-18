namespace ArenaRE;

/// <summary>Outcome of stepping the sliding outdoor sky gradient palette and half-day dither table.</summary>
public readonly record struct SkyStepResult(bool PaletteUpdated, int WindowOffset, bool IsAfternoonDither, bool DitherChanged);
