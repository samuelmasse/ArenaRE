namespace ArenaRE;

/// <summary>Playthrough-scoped mutable session state (archive, flags, level carryover, and save staging).</summary>
[World]
public class WorldSessionState
{
    private readonly WorldSessionArchive archive = new();
    private readonly WorldSessionFlags flags = new();
    private readonly WorldLevelCarryover carryover = new();
    private readonly WorldSaveState save = new();

    /// <summary>Gets session spellbooks, logbook, automap archive, and working companion files.</summary>
    public WorldSessionArchive Archive => archive;
    /// <summary>Gets session-wide game/pending/UI bitflags, wild seed, and pending entry messages.</summary>
    public WorldSessionFlags Flags => flags;
    /// <summary>Gets persistent cross-level actor, bob, weapon, and classic render carryover state.</summary>
    public WorldLevelCarryover Carryover => carryover;
    /// <summary>Gets save/load staging buffers and persisted engine-level metadata.</summary>
    public WorldSaveState Save => save;
}
