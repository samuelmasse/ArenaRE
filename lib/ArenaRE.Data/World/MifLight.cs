namespace ArenaRE;

/// <summary>Static point light parsed from a .MIF LITE chunk.</summary>
public readonly record struct MifLight(int X, int Y, int Radius);
