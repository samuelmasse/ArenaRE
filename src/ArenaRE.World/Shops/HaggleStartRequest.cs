namespace ArenaRE;

/// <summary>Parameters used to start a new <see cref="WorldHaggle"/> negotiation session.</summary>
/// <param name="Mode">Active negotiation mode.</param>
/// <param name="BaseAskingPrice">Starting asking or offer price in gold (or item value for Repair/Identify).</param>
/// <param name="Terms">Shop quality, mood, personality, and holiday parameters.</param>
/// <param name="Dialogue">Merchant, item, category, and quest text expansion inputs.</param>
/// <param name="FixSellingRoll">Whether to enable the fixed signed selling roll instead of classic behavior.</param>
/// <param name="FixFirstPrice">Whether to return the accepted first price directly instead of classic behavior.</param>
public readonly record struct HaggleStartRequest(
    HaggleMode Mode,
    uint BaseAskingPrice,
    HagglePricingTerms Terms,
    HaggleDialogueTarget Dialogue,
    bool FixSellingRoll,
    bool FixFirstPrice);
