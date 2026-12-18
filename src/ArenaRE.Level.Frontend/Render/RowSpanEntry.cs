namespace ArenaRE;

/// <summary>Precomputed rotated left and right horizontal plane UV endpoints for one screen scanline.</summary>
/// <param name="LeftU">Left scanline U offset.</param>
/// <param name="LeftV">Left scanline V offset.</param>
/// <param name="RightU">Right scanline U offset.</param>
/// <param name="RightV">Right scanline V offset.</param>
public readonly record struct RowSpanEntry(short LeftU, short LeftV, short RightU, short RightV);
