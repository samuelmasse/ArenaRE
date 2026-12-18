namespace ArenaRE;

/// <summary>Spell purchase validation and commit status.</summary>
public enum SpellmakerPurchaseStatus
{
    /// <summary>Custom spell was inscribed into the player's spellbook and gold deducted.</summary>
    Purchased = 0,

    /// <summary>Spell has an empty name.</summary>
    NeedName = 1,

    /// <summary>Spell has zero active effects.</summary>
    NeedEffect = 2,

    /// <summary>Player does not have enough gold.</summary>
    NotEnoughGold = 3,

    /// <summary>All 32 custom spell slots are occupied.</summary>
    NoRoom = 4,

    /// <summary>Spell cost evaluation faulted due to zero divisor or overflow.</summary>
    CostFault = 5,
}
