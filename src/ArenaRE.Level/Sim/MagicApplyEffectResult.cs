namespace ArenaRE;

/// <summary>Result of allocating or updating a dual-phase active effect slot.</summary>
/// <param name="Status">Allocation status outcome.</param>
/// <param name="SlotIndex">Allocated slot index (0..15), or -1 if none.</param>
public readonly record struct MagicApplyEffectResult(MagicApplyEffectStatus Status, int SlotIndex);
