namespace ArenaRE;

/// <summary>Sequence, combat, and dungeon music filenames unpacked from the Arena executable.</summary>
public readonly record struct SequenceSongCatalog(
    string Intro,
    string OpeningStory,
    string CreationSheet,
    string Vision,
    string Ending,
    string Combat,
    string DungeonBase);
