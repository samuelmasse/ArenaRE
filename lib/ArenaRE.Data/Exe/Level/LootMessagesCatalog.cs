namespace ArenaRE;

/// <summary>Loot pile, corpse, gold, and Staff piece status formats unpacked from the Arena executable.</summary>
public readonly record struct LootMessagesCatalog(
    string TooHeavy,
    string CorpseEmptyFormat,
    string StaffPieceLabelFormat,
    string NothingHere,
    string CorpseGoldFormat,
    string GoldSingleFormat,
    string GoldPluralFormat);
