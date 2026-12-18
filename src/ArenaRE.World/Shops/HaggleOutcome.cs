namespace ArenaRE;

/// <summary>Outcome of a single negotiation step returned by <see cref="WorldHaggle"/>.</summary>
public enum HaggleOutcome
{
    /// <summary>Deal accepted and closed.</summary>
    Accepted = 0,

    /// <summary>Merchant made a new counter-offer or initial offer awaiting player action.</summary>
    CounterOffer = 1,

    /// <summary>Offer was refused without changing the merchant price; patience decreased.</summary>
    Refused = 2,

    /// <summary>Merchant patience hit zero; negotiation ended without a deal.</summary>
    KickedOut = 3,

    /// <summary>Player declined or walked away; negotiation ended without a deal.</summary>
    WalkedAway = 4,

    /// <summary>Player lacked sufficient gold to close an informant, repair, or identify transaction.</summary>
    InsufficientGold = 5,

    /// <summary>Submitted offer text was not valid ASCII digits or could not be negotiated.</summary>
    InvalidOffer = 6,
}
