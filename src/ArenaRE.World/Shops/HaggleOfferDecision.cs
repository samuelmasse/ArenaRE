namespace ArenaRE;

/// <summary>Internal offer decision evaluated for a single haggle counter-offer.</summary>
public enum HaggleOfferDecision
{
    /// <summary>Player accepted or matched/beat the current merchant price.</summary>
    AcceptCurrent = 0,

    /// <summary>Merchant accepted the offered or midpoint deal price.</summary>
    AcceptDeal = 1,

    /// <summary>Offer fell outside merchant tolerance limits.</summary>
    Refuse = 2,

    /// <summary>Merchant generated a midpoint counter-offer.</summary>
    CounterOffer = 3,

    /// <summary>16-bit division would fault due to zero divisor or quotient overflow.</summary>
    DivideFault = 4,
}
