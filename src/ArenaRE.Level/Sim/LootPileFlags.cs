namespace ArenaRE;

/// <summary>State flags describing a floor loot container or fallen corpse.</summary>
[Flags]
public enum LootPileFlags : byte
{
    /// <summary>Plain generated or spawned floor container.</summary>
    None = 0,
    /// <summary>Map-placed container whose contents have not yet rolled on first inspection.</summary>
    UnrolledMapPile = 0b0000_0001,
    /// <summary>Container includes items or gold dropped by the player.</summary>
    PlayerDropped = 0b0000_0010,
    /// <summary>Container represents a fallen creature or NPC corpse.</summary>
    Corpse = 0b0000_0100,
    /// <summary>Container is a locked chest requiring Open magic or lockpicking.</summary>
    LockedChest = 0b0000_1000,
    /// <summary>Map-placed container originated from the floor plane rather than the wall plane.</summary>
    FloorPlaneFlat = 0b0001_0000,
    /// <summary>Player-dropped pile awaiting wall-plane flat placement when the character sheet closes.</summary>
    NeedsWallFlatPlacement = 0b0010_0000,
}
