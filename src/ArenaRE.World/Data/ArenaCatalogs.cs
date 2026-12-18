namespace ArenaRE;

/// <summary>Pure RPG equipment, material, potion, disease, and artifact lookup tables.</summary>
public static class ArenaCatalogs
{
    /// <summary>Eight material tiers (Iron through Ebony).</summary>
    public static readonly IReadOnlyList<MaterialDef> Materials =
    [
        new(0, "Iron", -5, -1, 11, 3, 20),
        new(1, "Steel", 0, 0, 60, 4, 15),
        new(2, "Silver", 0, 0, 76, 20, 10),
        new(3, "Elven", 5, 1, 86, 40, 10),
        new(4, "Dwarven", 10, 2, 92, 100, 8),
        new(5, "Mithril", 15, 3, 96, 200, 8),
        new(6, "Adamantium", 20, 4, 98, 400, 5),
        new(7, "Ebony", 25, 5, 101, 2000, 3),
    ];

    /// <summary>Eighteen weapon definitions (Staff through Long Bow).</summary>
    public static readonly IReadOnlyList<WeaponDef> Weapons =
    [
        new(0, "Staff", 2, 6, 5, 1, new(1, 8), false),
        new(1, "Dagger", 1, 1, 1, 1, new(1, 6), false),
        new(2, "Shortsword", 1, 6, 5, 2, new(1, 8), false),
        new(3, "Broadsword", 1, 12, 10, 3, new(1, 12), false),
        new(4, "Saber", 1, 14, 12, 4, new(3, 12), false),
        new(5, "Longsword", 1, 16, 15, 5, new(2, 16), false),
        new(6, "Claymore", 2, 28, 30, 6, new(2, 18), false),
        new(7, "Tanto", 1, 1, 3, 7, new(1, 8), false),
        new(8, "Wakizashi", 1, 4, 8, 8, new(1, 10), false),
        new(9, "Katana", 1, 12, 25, 9, new(3, 16), false),
        new(10, "Dai-Katana", 2, 16, 50, 10, new(3, 21), false),
        new(11, "Mace", 1, 16, 10, 3, new(1, 12), false),
        new(12, "Flail", 2, 20, 15, 4, new(2, 14), false),
        new(13, "War Hammer", 2, 32, 20, 5, new(3, 18), false),
        new(14, "War Axe", 2, 16, 12, 4, new(2, 12), false),
        new(15, "Battle Axe", 2, 24, 20, 6, new(2, 16), false),
        new(16, "Short Bow", 2, 1, 10, 3, new(2, 8), true),
        new(17, "Long Bow", 2, 2, 20, 6, new(2, 12), true),
    ];

    /// <summary>Eleven armor and shield piece definitions (Cuirass through Tower Shield).</summary>
    public static readonly IReadOnlyList<ArmorDef> Armors =
    [
        new(0, "Cuirass", 15, new(25, 50, 100), new(4, 8, 16)),
        new(1, "Gauntlets", 15, new(15, 30, 45), new(2, 4, 8)),
        new(2, "Greaves", 15, new(20, 40, 80), new(2, 6, 12)),
        new(3, "Left Pauldron", 15, new(15, 30, 60), new(3, 5, 8)),
        new(4, "Right Pauldron", 15, new(15, 30, 60), new(3, 5, 8)),
        new(5, "Helm", 15, new(20, 40, 80), new(3, 6, 10)),
        new(6, "Boots", 15, new(15, 30, 50), new(3, 4, 8)),
        new(7, "Buckler", 5, new(10, 10, 10), new(2, 2, 2)),
        new(8, "Round Shield", 10, new(20, 20, 20), new(5, 5, 5)),
        new(9, "Kite Shield", 15, new(30, 30, 30), new(8, 8, 8)),
        new(10, "Tower Shield", 20, new(50, 50, 50), new(10, 10, 10)),
    ];

    /// <summary>Fifteen potion definitions (Stamina through Purification).</summary>
    public static readonly IReadOnlyList<PotionDef> Potions =
    [
        new(0, "Potion of Stamina", 0, 25),
        new(1, "Potion of Strength", 5, 50),
        new(2, "Potion of Healing", 13, 50),
        new(3, "Potion of Restore Power", 255, 75),
        new(4, "Potion of Resist Fire", 14, 75),
        new(5, "Potion of Resist Cold", 15, 75),
        new(6, "Potion of Resist Shock", 23, 75),
        new(7, "Potion of Cure Disease", 60, 100),
        new(8, "Potion of Heal True", 33, 100),
        new(9, "Potion of Levitation", 18, 125),
        new(10, "Potion of Resist Poison", 38, 125),
        new(11, "Potion of Free Action", 37, 150),
        new(12, "Potion of Cure Poison", 21, 200),
        new(13, "Potion of Invisibility", 24, 250),
        new(14, "Potion of Purification", 45, 500),
    ];

    /// <summary>Fourteen disease display names.</summary>
    public static readonly IReadOnlyList<string> DiseaseNames =
    [
        "Witch Pox", "Plague", "Yellow Fever", "Stomach Rot", "Consumption", "Brain Fever", "Swamp Rot",
        "Caliron's Curse", "Cholera", "Leprosy", "Wound Rot", "Red Death", "Blood Rot", "Typhoid Fever",
    ];

    /// <summary>Sixteen legendary artifact display names.</summary>
    public static readonly IReadOnlyList<string> ArtifactNames =
    [
        "Lord's Mail", "Ebony Mail", "Auriel's Shield", "Spell Breaker",
        "Ebony Blade", "Auriel's Bow", "Chrysamere", "Staff of Magnus",
        "Volendrung", "Warlock's Ring", "Ring of Phynaster", "Ring of Khajiit",
        "Necromancer's Amulet", "King Orgnum's Coffer", "Oghma Infinium", "Skeleton's Key",
    ];

    /// <summary>Gets a weapon definition clamped to valid indices 0..17.</summary>
    public static WeaponDef GetWeapon(int weaponId) => Weapons[Math.Clamp(weaponId, 0, Weapons.Count - 1)];

    /// <summary>Gets a material definition clamped to valid indices 0..7.</summary>
    public static MaterialDef GetMaterial(int matId) => Materials[Math.Clamp(matId, 0, Materials.Count - 1)];

    /// <summary>Gets a potion definition clamped to valid indices 0..14.</summary>
    public static PotionDef GetPotion(int potionId) => Potions[Math.Clamp(potionId, 0, Potions.Count - 1)];

    /// <summary>Computes carried weight in whole kilograms across weapons and armor.</summary>
    public static int ComputeCarriedKg(ReadOnlySpan<InventoryItem> inventory)
    {
        var halfKg = 0;

        for (var i = 0; i < inventory.Length; i++)
        {
            var item = inventory[i];

            if (!item.IsOccupied)
                continue;

            if (item.Category == ItemCategory.Weapon)
                halfKg += GetWeapon(item.SubType).WeightHalfKg;
            else if (item.Category == ItemCategory.Armor)
            {
                var def = Armors[Math.Clamp((int)item.SubType, 0, Armors.Count - 1)];
                halfKg += (item.Enchant.Material <= 1 ? def.Weights.Chain : def.Weights.Plate) * 2;
            }
        }

        return halfKg / 2;
    }

    /// <summary>Rolls a random material tier weighted by <paramref name="level"/>.</summary>
    public static byte RollMaterial(ArenaRng rng, int level)
    {
        var roll = Math.Min(100, rng.RollExclusive(100) + Math.Min(35, level * 2));

        for (var i = 0; i < Materials.Count; i++)
        {
            if (roll < Materials[i].LootThreshold)
                return (byte)i;
        }

        return 7;
    }
}
