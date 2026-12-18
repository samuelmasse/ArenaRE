namespace ArenaRE;

/// <summary>Numeric pricing, patience, and quest state metrics produced by a negotiation step.</summary>
/// <param name="CurrentDisplayPrice">Merchant's current asking or offer price in display gold.</param>
/// <param name="FinalPrice">Agreed transaction gold price when accepted (or last recorded result on walk-away).</param>
/// <param name="RepairDays">Negotiated repair duration in days when <see cref="HaggleMode.Repair"/> is active.</param>
/// <param name="RoundsLeft">Remaining merchant patience counter.</param>
/// <param name="RoundNumber">Current haggle offer round number.</param>
/// <param name="CanCounterOffer">Whether counter-offering is permitted.</param>
/// <param name="QuestPriceNamed">Whether the informant or counter-offer quest price flag is set.</param>
/// <param name="QuestPrice">Last recorded informant or quest price word.</param>
public readonly record struct HaggleStepPricing(
    uint CurrentDisplayPrice,
    uint FinalPrice,
    int RepairDays,
    byte RoundsLeft,
    byte RoundNumber,
    bool CanCounterOffer,
    bool QuestPriceNamed,
    ushort QuestPrice);
