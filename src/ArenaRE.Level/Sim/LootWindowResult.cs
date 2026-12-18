namespace ArenaRE;

/// <summary>Result returned by opening a floor pile, key pickup, corpse, or Staff of Chaos flat.</summary>
/// <param name="ClickKind">Handled click classification.</param>
/// <param name="PileIndex">Active loot pile registry index (-1 for key pickups, Staff pieces, or empty tiles).</param>
/// <param name="GoldAutoAwarded">Gold automatically credited on corpse open (0 for floor piles).</param>
/// <param name="KeyIdAwarded">1-based key ID added to the player's key ring (0 if none).</param>
/// <param name="StatusMessage">Formatted status, empty, or key message for HUD or modal display.</param>
/// <param name="EntryLabels">Formatted display labels of lootable entries (gold and items).</param>
/// <param name="StaffPickup">Staff of Chaos pickup details when clicking the Staff flat.</param>
public readonly record struct LootWindowResult(
    LootClickKind ClickKind,
    int PileIndex,
    int GoldAutoAwarded,
    byte KeyIdAwarded,
    string StatusMessage,
    IReadOnlyList<string> EntryLabels,
    StaffPiecePickupResult? StaffPickup);
