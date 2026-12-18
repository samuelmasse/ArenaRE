namespace ArenaRE;

/// <summary>Shared humanoid fight outfit loaded from the first active humanoid in an encounter.</summary>
/// <param name="Valid">Whether an active fight humanoid outfit is currently latched.</param>
/// <param name="ClassIdx">Zero-based humanoid class index (0..17).</param>
/// <param name="WeaponType">Equipped weapon type byte.</param>
/// <param name="ArmorQuality">Equipped armor quality tier (0=Plate, 1=Chain, 2=Leather).</param>
/// <param name="ShieldType">Equipped shield type (7..10, or 0xFF if none).</param>
/// <param name="IsFemale">Whether the latched fight outfit uses female sprites.</param>
public readonly record struct HumanoidOutfitState(
    bool Valid,
    int ClassIdx,
    byte WeaponType,
    byte ArmorQuality,
    byte ShieldType,
    bool IsFemale);
