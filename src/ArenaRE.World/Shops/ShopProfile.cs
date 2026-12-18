namespace ArenaRE;

/// <summary>Rolled shop tier, merchant quality, and price/mood factor.</summary>
/// <param name="ShopLevel">Rolled shop level byte.</param>
/// <param name="ShopQuality">Rolled merchant quality byte.</param>
/// <param name="PriceFactor">Rolled merchant price and mood factor byte.</param>
public readonly record struct ShopProfile(
    byte ShopLevel,
    byte ShopQuality,
    byte PriceFactor);
