namespace ArenaRE;

/// <summary>Two-part procedural quest word table unpacked from the Arena executable.</summary>
public readonly record struct QuestWordTable(
    byte FirstCount,
    byte SecondCount,
    string[] Words);
