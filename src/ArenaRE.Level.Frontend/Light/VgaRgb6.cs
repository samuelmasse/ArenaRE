namespace ArenaRE;

/// <summary>6-bit VGA DAC RGB triplet (each channel in 0..63).</summary>
public readonly record struct VgaRgb6(byte R, byte G, byte B);
