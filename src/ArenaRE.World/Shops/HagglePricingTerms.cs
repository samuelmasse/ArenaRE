namespace ArenaRE;

/// <summary>Shop quality, mood, personality, and holiday scaling inputs for a negotiation.</summary>
/// <param name="ShopQuality">Shop quality byte.</param>
/// <param name="PriceFactor">Shop mood and price factor byte.</param>
/// <param name="PlayerPersonality256">Player's raw 256-scale Personality attribute byte.</param>
/// <param name="HolidayServiceOffset">Optional Tamriel holiday service column (1..5; 0 skips holiday scaling).</param>
/// <param name="ShopLocationType">Shop location type code for holiday checks.</param>
public readonly record struct HagglePricingTerms(
    byte ShopQuality,
    byte PriceFactor,
    byte PlayerPersonality256,
    int HolidayServiceOffset,
    byte ShopLocationType);
