namespace ArenaRE;

/// <summary>Material tier, suffix index, spell or bonus payload, and target attribute of an item.</summary>
public struct ItemEnchantment
{
    /// <summary>Enchantment suffix index (0xFF = none).</summary>
    public byte Suffix;
    /// <summary>Material tier (0xFF = plain, 0..7 = Iron..Ebony, ring suffix group 0..2, or Kind-2 grade 0..4).</summary>
    public byte Material;
    /// <summary>Enchantment payload (spell ID, 0xFF restore-power marker, 0xC1 special marker, or attribute bonus percent).</summary>
    public byte Payload;
    /// <summary>Enchantment target attribute index (0xFF = none, 0..7 = STR..LCK).</summary>
    public byte TargetAttr;
}
