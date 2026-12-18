namespace ArenaRE;

/// <summary>Magic equipment quality tier rolled during weapon and armor generation.</summary>
public enum LootQualityTier : byte
{
    /// <summary>Special material only, no suffix enchantment.</summary>
    MaterialOnly = 0,
    /// <summary>Enchantment suffix only, plain material.</summary>
    EnchantOnly = 1,
    /// <summary>Both special material and enchantment suffix.</summary>
    MaterialAndEnchant = 2,
}
