namespace ArenaRE;

/// <summary>Per-conversation mutable greeting, rumor availability, and saved RNG state.</summary>
public struct NpcTalkFlags
{
    /// <summary>Whether the NPC has already delivered their initial greeting.</summary>
    public bool HasGreeted;
    /// <summary>Whether the NPC has a general rumor available.</summary>
    public bool HasGeneralRumor;
    /// <summary>Whether the NPC has a work rumor available.</summary>
    public bool HasWorkRumor;
    /// <summary>Whether the Main Quest dungeon hint has already been revealed in this stage.</summary>
    public bool MainQuestTold;
    /// <summary>RNG seed saved on entering dialogue and restored on exit.</summary>
    public uint SavedRngSeed;
    /// <summary>Resolved display name of the addressed NPC.</summary>
    public string NpcDisplayName;
}
