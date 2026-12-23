namespace ArenaRE;

/// <summary>Session-scoped spellbooks, logbook, automap archive, and in-memory working companion files.</summary>
public class WorldSessionArchive
{
    private readonly List<SpellDefinition> standardSpells = [];
    private readonly List<SpellDefinition> customSpells = [];
    private readonly LogbookDocument logbook = new();
    private readonly List<AutomapSlotRecord> automapRecords = [];
    private readonly Dictionary<string, byte[]> workingFiles = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Gets standard spells loaded from SPELLS.LST / SPELLSG.65 / SPELLSG.0x.</summary>
    public List<SpellDefinition> StandardSpells => standardSpells;
    /// <summary>Gets player-crafted spells (up to 32 slots, persisted to SPELLS.0x).</summary>
    public List<SpellDefinition> CustomSpells => customSpells;
    /// <summary>Gets the 2,000-byte FIFO logbook document persisted to LOG.0x / LOGBOOK.0x.</summary>
    public LogbookDocument Logbook => logbook;
    /// <summary>Gets persisted automap archive records (up to 16 slots, persisted to AUTOMAP.0x).</summary>
    public List<AutomapSlotRecord> AutomapRecords => automapRecords;
    /// <summary>Gets raw companion working files (STATES, IN*, RE*, WILD001..WILD004) held in memory.</summary>
    public Dictionary<string, byte[]> WorkingFiles => workingFiles;

    /// <summary>Looks up a spell definition by ID (0..127 standard, 128..159 custom).</summary>
    public SpellDefinition? TryGetSpell(int spellId)
    {
        if ((uint)spellId < (uint)standardSpells.Count)
            return standardSpells[spellId];

        var customIdx = spellId - 128;
        return (uint)customIdx < (uint)customSpells.Count ? customSpells[customIdx] : null;
    }

    /// <summary>Updates the display name of spell <paramref name="spellId"/> (0..127 standard, 128..159 custom).</summary>
    public bool TryRenameSpell(int spellId, string newName)
    {
        if ((uint)spellId < (uint)standardSpells.Count)
        {
            standardSpells[spellId] = standardSpells[spellId] with { Name = newName };
            return true;
        }

        var customIdx = spellId - 128;

        if ((uint)customIdx < (uint)customSpells.Count)
        {
            customSpells[customIdx] = customSpells[customIdx] with { Name = newName };
            return true;
        }

        return false;
    }
}
