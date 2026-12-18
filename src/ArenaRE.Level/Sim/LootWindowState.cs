namespace ArenaRE;

/// <summary>Active click state retained while inspecting a loot pile or corpse.</summary>
public struct LootWindowState
{
    /// <summary>Most recent loot target click classification.</summary>
    public LootClickKind ClickKind;

    /// <summary>Target flat, key, or actor byte payload from the click.</summary>
    public byte ClickValue;

    /// <summary>Map tile coordinate targeted by the click.</summary>
    public Vec2i Tile;

    /// <summary>Whether corpse gold was displayed during this interaction.</summary>
    public bool CorpseGoldShown;
}
