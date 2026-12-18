namespace ArenaRE;

/// <summary>All companion files persisted alongside SAVEGAME.0x and SAVEENGN.0x for a DOS Arena save slot.</summary>
public record DosCompanionFiles
{
    /// <summary>Gets or sets the raw 131,136-byte AUTOMAP.0x archive buffer.</summary>
    public byte[]? Automap { get; init; }
    /// <summary>Gets or sets the raw LOG.0x / LOGBOOK.0x FIFO logbook buffer (up to 2,000 bytes).</summary>
    public byte[]? Logbook { get; init; }
    /// <summary>Gets or sets the raw 11,052-byte CITYDATA.0x table.</summary>
    public byte[]? CityData { get; init; }
    /// <summary>Gets or sets the raw 2,720-byte SPELLS.0x custom player spellbook.</summary>
    public byte[]? CustomSpells { get; init; }
    /// <summary>Gets or sets the raw 10,880-byte SPELLSG.0x standard spellbook.</summary>
    public byte[]? StandardSpells { get; init; }
    /// <summary>Gets or sets the raw 28,800-byte STATES.0x dungeon level state archive.</summary>
    public byte[]? States { get; init; }
    /// <summary>Gets or sets keyed companion maps (tavern rooms, repair jobs, and wilderness blocks).</summary>
    public DosCompanionWorkingMaps WorkingMaps { get; init; }

    /// <summary>Gets whether at least one companion file payload is populated.</summary>
    public bool HasAnyFiles =>
        Automap != null
        || Logbook != null
        || CityData != null
        || CustomSpells != null
        || StandardSpells != null
        || States != null
        || WorkingMaps.HasAny;
}
