namespace ArenaRE;

/// <summary>Click target classification dispatched to the loot window service.</summary>
public enum LootClickKind : byte
{
    /// <summary>Fallen monster corpse.</summary>
    CreatureCorpse = 0,
    /// <summary>Fallen NPC corpse.</summary>
    PersonCorpse = 1,
    /// <summary>Floor dungeon key pickup.</summary>
    Key = 3,
    /// <summary>Floor treasure pile, chest, or Staff of Chaos flat.</summary>
    FlatOrPile = 0x0F,
}
