namespace ArenaRE;

/// <summary>High-level item category mapped onto the packed inventory item flags.</summary>
public enum ItemCategory : byte
{
    /// <summary>Empty inventory slot.</summary>
    None = 0,
    /// <summary>Body armor or shield.</summary>
    Armor = 1,
    /// <summary>Melee or missile weapon.</summary>
    Weapon = 2,
    /// <summary>Magical accessory or trinket.</summary>
    Trinket = 3,
    /// <summary>Potion or stackable consumable.</summary>
    Potion = 4,
    /// <summary>Special quest item or artifact.</summary>
    QuestArtifact = 5,
    /// <summary>Spell-casting accessory item.</summary>
    SpellItem = 6,
    /// <summary>Gold currency marker.</summary>
    Gold = 7,
}
