namespace ArenaRE;

/// <summary>Signed 16-bit fixed-point cosine and sine lookup tables extracted from the executable.</summary>
public readonly record struct ArenaTrigTables(short[] Cosine, short[] Sine);
