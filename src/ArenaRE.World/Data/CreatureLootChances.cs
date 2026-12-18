namespace ArenaRE;

/// <summary>Corpse loot drop percentages for gold, trinkets, plain equipment, and magic equipment.</summary>
public readonly record struct CreatureLootChances(int GoldPct, int TrinketPct, int EquipPct, int MagicPct);
