namespace ArenaRE;

/// <summary>11-byte Staff of Chaos Main Quest state block.</summary>
public struct MainQuestState
{
    /// <summary>Exact binary byte size of the main quest state block (11 bytes).</summary>
    public const int DosBytes = 11;

    private const ushort BitActive = 0b0000_0000_0001;
    private const ushort BitClueDungeonUnlocked = 0b0000_0000_0010;
    private const ushort BitAccepted = 0b0000_0000_0100;
    private const ushort BitDreamShown = 0b0000_0000_1000;
    private const ushort BitSpoken = 0b0000_0001_0000;
    private const ushort BitReady = 0b0000_0010_0000;
    private const ushort BitClueRecovered = 0b0000_0100_0000;
    private const ushort BitPiecePickedUp = 0b0000_1000_0000;
    private const ushort BitClueItemCarried = 0b0001_0000_0000;

    /// <summary>Staff pieces collected (0..7 current stage, 8 ready for Imperial Palace, 9 game won).</summary>
    public byte Stage;

    /// <summary>Trailing reserved byte preserved for binary save round-trip.</summary>
    public byte Reserved80;

    private ushort flags;

    /// <summary>Gets or sets whether the current Staff piece quest has been activated by Ria's dream.</summary>
    public bool Active
    {
        readonly get => (flags & BitActive) != 0;
        set => SetFlag(BitActive, value);
    }

    /// <summary>Gets or sets whether the contact's Part 1 clue dungeon is unlocked.</summary>
    public bool ClueDungeonUnlocked
    {
        readonly get => (flags & BitClueDungeonUnlocked) != 0;
        set => SetFlag(BitClueDungeonUnlocked, value);
    }

    /// <summary>Gets or sets whether the player accepted the contact's Part 1 offer.</summary>
    public bool Accepted
    {
        readonly get => (flags & BitAccepted) != 0;
        set => SetFlag(BitAccepted, value);
    }

    /// <summary>Gets or sets whether Ria Silmane's dream vision for the current stage has been shown.</summary>
    public bool DreamShown
    {
        readonly get => (flags & BitDreamShown) != 0;
        set => SetFlag(BitDreamShown, value);
    }

    /// <summary>Gets or sets whether the player has spoken to the contact (cleared on clue pickup).</summary>
    public bool Spoken
    {
        readonly get => (flags & BitSpoken) != 0;
        set => SetFlag(BitSpoken, value);
    }

    /// <summary>Gets or sets whether the player left the contact's city after accepting.</summary>
    public bool Ready
    {
        readonly get => (flags & BitReady) != 0;
        set => SetFlag(BitReady, value);
    }

    /// <summary>Gets or sets whether the Part 1 clue item has been recovered.</summary>
    public bool ClueRecovered
    {
        readonly get => (flags & BitClueRecovered) != 0;
        set => SetFlag(BitClueRecovered, value);
    }

    /// <summary>Gets or sets whether the Staff piece flat has been picked up.</summary>
    public bool PiecePickedUp
    {
        readonly get => (flags & BitPiecePickedUp) != 0;
        set => SetFlag(BitPiecePickedUp, value);
    }

    /// <summary>Gets or sets whether the player is currently carrying the Part 1 clue item.</summary>
    public bool ClueItemCarried
    {
        readonly get => (flags & BitClueItemCarried) != 0;
        set => SetFlag(BitClueItemCarried, value);
    }

    private void SetFlag(ushort bit, bool enabled) =>
        flags = enabled ? (ushort)(flags | bit) : (ushort)(flags & ~bit);
}
