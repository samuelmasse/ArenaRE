namespace ArenaRE;

/// <summary>Equipped item descriptor passed into <see cref="AppPaperdollRenderer"/>.</summary>
/// <param name="IsWeapon">Whether this item is a weapon.</param>
/// <param name="SubType">Resolved base item type (0..17 weapon, 0..10 armor/shield, 0..3 accessory).</param>
/// <param name="Material">Material index (0..7 Iron..Ebony, 0xFF none).</param>
/// <param name="ArmorKind">Armor kind (0 Plate, 1 Chain, 2 Leather).</param>
/// <param name="IsEnchanted">Whether enchanted metallic palette recoloring is active.</param>
/// <param name="IsAccessory">Whether this item is an accessory.</param>
/// <param name="RawType">Raw item type byte (plain helmets have raw type 5).</param>
public readonly record struct PaperdollEquipEntry(
    bool IsWeapon,
    byte SubType,
    byte Material,
    byte ArmorKind,
    bool IsEnchanted,
    bool IsAccessory,
    byte RawType);
