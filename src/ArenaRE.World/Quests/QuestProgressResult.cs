namespace ArenaRE;

/// <summary>Result of advancing a Palace quest via combat surrender, creature kill, or hostage rescue.</summary>
/// <param name="Matched">Whether an active Palace quest progressed.</param>
/// <param name="SlotIndex">Matched Palace quest slot index (0..3), or -1.</param>
/// <param name="Stage">Matched quest stage.</param>
/// <param name="AssignedFaceItemId">Assigned active face/item ID byte (0xFF if none).</param>
/// <param name="PickupFormat">Format message for Stage 5 hostage rescue, if any.</param>
public readonly record struct QuestProgressResult(
    bool Matched,
    int SlotIndex,
    QuestStage Stage,
    byte AssignedFaceItemId,
    string? PickupFormat);
