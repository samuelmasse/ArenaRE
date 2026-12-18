namespace ArenaRE;

/// <summary>NPC greeting pairs, wilderness landmark block lists, and unknown-category bytes unpacked from the executable.</summary>
public readonly record struct NpcTalkTables(
    NpcFlatGreetingSpec[] FlatGreetings,
    byte[][] WildBlockLists,
    byte[] UnknownCategoryRawBytes);
