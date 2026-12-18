namespace ArenaRE;

/// <summary>Weighted wilderness block selection table entry unpacked from the Arena executable.</summary>
/// <param name="Weight">Cumulative selection weight threshold.</param>
/// <param name="Blocks">Candidate wilderness block identifiers for this weight tier.</param>
public readonly record struct WildWeightedBlockList(
    ushort Weight,
    byte[] Blocks);
