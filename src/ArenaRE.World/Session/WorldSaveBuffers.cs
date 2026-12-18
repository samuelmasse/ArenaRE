namespace ArenaRE;

/// <summary>Save/load staging buffers for screenshots, palettes, pending snapshot, and raw engine blocks.</summary>
public class WorldSaveBuffers
{
    private DosSaveSnapshot? pendingLoadedSave;
    private byte[]? pendingLoadedScreenshot;
    private byte[]? pendingLoadedPalette;
    private byte[]? pendingSaveScreenshot;
    private byte[]? pendingSavePalette;
    private byte[]? loadedCreatureRecords;
    private byte[]? loadedFloorPiles;
    private byte[]? loadedSpellTimers;

    /// <summary>Gets a reference to the restored save snapshot awaiting initial level application.</summary>
    public ref DosSaveSnapshot? PendingLoadedSave => ref pendingLoadedSave;
    /// <summary>Gets a reference to the 320x200 indexed screenshot restored from a loaded save.</summary>
    public ref byte[]? PendingLoadedScreenshot => ref pendingLoadedScreenshot;
    /// <summary>Gets a reference to the 768-byte 6-bit VGA RGB palette restored from a loaded save.</summary>
    public ref byte[]? PendingLoadedPalette => ref pendingLoadedPalette;
    /// <summary>Gets a reference to the captured 320x200 screenshot awaiting write into the next save.</summary>
    public ref byte[]? PendingSaveScreenshot => ref pendingSaveScreenshot;
    /// <summary>Gets a reference to the captured 768-byte VGA palette awaiting write into the next save.</summary>
    public ref byte[]? PendingSavePalette => ref pendingSavePalette;
    /// <summary>Gets a reference to the raw creature records block from the last loaded save.</summary>
    public ref byte[]? LoadedCreatureRecords => ref loadedCreatureRecords;
    /// <summary>Gets a reference to the raw floor loot piles block from the last loaded save.</summary>
    public ref byte[]? LoadedFloorPiles => ref loadedFloorPiles;
    /// <summary>Gets a reference to the raw active spell timers block from the last loaded save.</summary>
    public ref byte[]? LoadedSpellTimers => ref loadedSpellTimers;
}
