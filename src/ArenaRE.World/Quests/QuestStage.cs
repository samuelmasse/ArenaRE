namespace ArenaRE;

/// <summary>Quest stage encoded in bits 9..11 of quest flags.</summary>
public enum QuestStage : byte
{
    /// <summary>Stage 0: one-way delivery or find quest.</summary>
    FindOneWay = 0,

    /// <summary>Stage 1: round-trip delivery or find quest.</summary>
    FindRoundTrip = 1,

    /// <summary>Stage 3: escort NPC or package quest.</summary>
    Escort = 3,

    /// <summary>Stage 4: dungeon fetch or subdue quest (Palace only).</summary>
    Fetch = 4,

    /// <summary>Stage 5: dungeon hostage rescue quest (Palace only).</summary>
    Rescue = 5,

    /// <summary>Stage 6: dungeon monster hunt or guard quest (Palace only).</summary>
    Guard = 6,
}
