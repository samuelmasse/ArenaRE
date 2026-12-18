namespace ArenaRE;

/// <summary>Merchant dialogue line group used during shop and informant negotiations.</summary>
public enum HaggleMessageKind : ushort
{
    /// <summary>Initial asking or offer speech.</summary>
    Opening = 0,

    /// <summary>Deal confirmation speech.</summary>
    Confirm = 1,

    /// <summary>Offer refusal without changing merchant price.</summary>
    Refusal = 2,

    /// <summary>Final patience-exhausted or informant walk-away speech.</summary>
    LastWord = 3,

    /// <summary>Merchant counter-offer speech.</summary>
    CounterOffer = 4,
}
