namespace ArenaRE;

/// <summary>Step-on floor trigger parsed from a .MIF TRIG chunk.</summary>
public readonly record struct MifTrigger(int X, int Y, sbyte TextIndex, sbyte SoundIndex);
