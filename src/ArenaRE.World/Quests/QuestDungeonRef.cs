namespace ArenaRE;

/// <summary>Province and local dungeon index pair stored in an <see cref="ArtifactQuestState"/>.</summary>
public struct QuestDungeonRef
{
    /// <summary>Dungeon local index (2..15, or 0xFF when unset).</summary>
    public byte Local;

    /// <summary>Province index (0..7, or 0xFF when unset).</summary>
    public byte Province;
}
