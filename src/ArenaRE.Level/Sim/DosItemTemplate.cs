namespace ArenaRE;

/// <summary>Intermediate weapon or armor generation template populated before building an <see cref="InventoryItem"/>.</summary>
public struct DosItemTemplate
{
    /// <summary>True when generating a magical weapon or armor item.</summary>
    public bool IsMagic;

    /// <summary>True for weapons, false for armor or shields.</summary>
    public bool IsWeapon;

    /// <summary>Plain armor kind (0=Plate, 1=Chain, 2=Leather).</summary>
    public byte ArmorKind;

    /// <summary>Base item type index (0..17 weapon, 0..10 armor/shield).</summary>
    public byte ItemType;

    /// <summary>Pre-3/4 base gold valuation before final scaling.</summary>
    public uint Price;

    /// <summary>Material, enchantment suffix, target attribute, and payload bytes.</summary>
    public ItemEnchantment Enchant;
}
