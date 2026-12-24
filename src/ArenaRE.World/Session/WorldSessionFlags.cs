namespace ArenaRE;

/// <summary>Session-wide game, pending-action, and UI bitflags, wilderness seed, and pending entry notices.</summary>
public class WorldSessionFlags
{
    private ushort gameFlags;
    private ushort pendingFlags;
    private ushort uiFlags;
    private uint wildSeed;
    private byte automapNextSlot;
    private int pendingEntryBoxTextId = -1;
    private string? pendingTownWelcomeText;
    private bool charSheetPointsOffered;
    private bool pendingUnconsumedKeyInBuffer;
    private bool gameSetupWeatherRolled;

    /// <summary>Gets or sets the round-robin next automap archive slot index (0..15).</summary>
    public byte AutomapNextSlot
    {
        get => automapNextSlot;
        set => automapNextSlot = (byte)(value & 0x0F);
    }

    /// <summary>Gets a reference to global game state flags.</summary>
    public ref ushort GameFlags => ref gameFlags;
    /// <summary>Gets a reference to pending deferred action flags.</summary>
    public ref ushort PendingFlags => ref pendingFlags;
    /// <summary>Gets a reference to UI state flags.</summary>
    public ref ushort UiFlags => ref uiFlags;
    /// <summary>Gets a reference to the persisted wilderness generation seed.</summary>
    public ref uint WildSeed => ref wildSeed;
    /// <summary>Gets a reference to a pending TEMPLATE.DAT message-box ID queued for newly entered areas (-1 = none).</summary>
    public ref int PendingEntryBoxTextId => ref pendingEntryBoxTextId;
    /// <summary>Gets a reference to pre-formatted town arrival welcome text queued for newly entered towns.</summary>
    public ref string? PendingTownWelcomeText => ref pendingTownWelcomeText;
    /// <summary>Gets a reference to whether level-up bonus point allocation has already been offered on the character sheet.</summary>
    public ref bool CharSheetPointsOffered => ref charSheetPointsOffered;
    /// <summary>Gets a reference to whether an unconsumed keyboard keypress remains queued in the classic input ring buffer.</summary>
    public ref bool PendingUnconsumedKeyInBuffer => ref pendingUnconsumedKeyInBuffer;
    /// <summary>Gets a reference to whether one-time title-load daily weather setup has already rolled for this session.</summary>
    public ref bool GameSetupWeatherRolled => ref gameSetupWeatherRolled;
}
