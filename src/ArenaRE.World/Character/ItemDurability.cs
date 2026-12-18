namespace ArenaRE;

/// <summary>Current and maximum durability (or remaining gold for King Orgnum's Coffer) of an item.</summary>
public struct ItemDurability
{
    /// <summary>Current item durability or coffer gold reserve.</summary>
    public ushort Condition;
    /// <summary>Maximum item durability.</summary>
    public ushort MaxCondition;
}
