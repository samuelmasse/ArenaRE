namespace ArenaRE;

/// <summary>Physical weight, stack count, hand count or charges, and combat rating or damage bounds of an item.</summary>
public struct ItemMetrics
{
    /// <summary>8.8 fixed-point weight in kg for gear, (StackCount - 1) for potions/stacks, or last-used day for daily charms.</summary>
    public ushort WeightOrStack;
    /// <summary>Weapon hand count (1 or 2) or remaining charges for spell accessories.</summary>
    public byte HandsOrCharges;
    /// <summary>Armor rating (signed byte) for armor/shields/Kind-2 accessories, minimum damage for weapons, or seed low byte.</summary>
    public byte RatingOrMinDmg;
    /// <summary>Maximum damage for weapons, or seed high byte for special items.</summary>
    public byte MaxDmgOrSeedHi;
}
