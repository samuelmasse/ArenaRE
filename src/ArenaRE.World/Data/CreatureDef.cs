namespace ArenaRE;

/// <summary>Static or runtime-unpacked creature definition.</summary>
/// <param name="Id">1-based creature type ID (1..23 monsters, 24..41 humanoid classes, or 42 Jagar Tharn).</param>
/// <param name="Name">Creature display name.</param>
/// <param name="Combat">Level, HP range, melee damage range, and XP values.</param>
/// <param name="Attrs">Physical attributes, spell flags, special marker, and minimum weapon material.</param>
/// <param name="Loot">Corpse gold, trinket, equipment, and magic drop percentages.</param>
/// <param name="Traits">Audio, animation template, undead, invisibility detection, regeneration, and innate spells.</param>
public readonly record struct CreatureDef(
    int Id,
    string Name,
    CreatureCombatStats Combat,
    CreatureAttributes Attrs,
    CreatureLootChances Loot,
    CreatureTraits Traits);
