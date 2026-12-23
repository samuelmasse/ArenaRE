namespace ArenaRE;

/// <summary>Active gameplay modal selection, list scroll, loot index, and camp room hours.</summary>
public struct PlayModalSelectionState
{
    private const byte FlagPendingPickerClockTick = 0b0000_0001;
    private const byte FlagPendingPickerFromHudBar = 0b0000_0010;
    private const byte FlagPendingCampFromHudBar = 0b0000_0100;
    private const byte FlagPendingCampPitTick = 0b0000_1000;

    /// <summary>Active foreground modal overlay.</summary>
    public ActivePlayModal Modal;

    /// <summary>Active floor loot bag registry index.</summary>
    public int ActiveLootIndex;

    /// <summary>Top scroll offset for list/bar-list modals.</summary>
    public int ListScroll;

    /// <summary>Highlighted row index for list/bar-list modals.</summary>
    public int ListSelected;

    /// <summary>Remaining rented tavern room hours captured when opening camp options.</summary>
    public int ActiveCampRoomHours;

    private byte pendingFlags;
    private byte arrowRepeatCountdown;

    /// <summary>Gets or sets the 2-retrace repeat countdown while holding a list scroll arrow.</summary>
    public byte ArrowRepeatCountdown
    {
        readonly get => arrowRepeatCountdown;
        set => arrowRepeatCountdown = value;
    }

    /// <summary>Whether closing an active spell or item picker must flush the deferred minute clock and PIT tick.</summary>
    public bool PendingPickerClockTick
    {
        readonly get => (pendingFlags & FlagPendingPickerClockTick) != 0;
        set => pendingFlags = value
            ? (byte)(pendingFlags | FlagPendingPickerClockTick)
            : (byte)(pendingFlags & ~FlagPendingPickerClockTick);
    }

    /// <summary>Whether the active spell or item picker was opened from a HUD bar click.</summary>
    public bool PendingPickerFromHudBar
    {
        readonly get => (pendingFlags & FlagPendingPickerFromHudBar) != 0;
        set => pendingFlags = value
            ? (byte)(pendingFlags | FlagPendingPickerFromHudBar)
            : (byte)(pendingFlags & ~FlagPendingPickerFromHudBar);
    }

    /// <summary>Whether the active camp menu was opened from a HUD bar click.</summary>
    public bool PendingCampFromHudBar
    {
        readonly get => (pendingFlags & FlagPendingCampFromHudBar) != 0;
        set => pendingFlags = value
            ? (byte)(pendingFlags | FlagPendingCampFromHudBar)
            : (byte)(pendingFlags & ~FlagPendingCampFromHudBar);
    }

    /// <summary>Whether closing the camp menu without launching a dream vision must flush the deferred PIT tick.</summary>
    public bool PendingCampPitTick
    {
        readonly get => (pendingFlags & FlagPendingCampPitTick) != 0;
        set => pendingFlags = value
            ? (byte)(pendingFlags | FlagPendingCampPitTick)
            : (byte)(pendingFlags & ~FlagPendingCampPitTick);
    }
}
