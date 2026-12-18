namespace ArenaRE;

/// <summary>Core merchant, price, patience, and mode metadata for <see cref="ShopHaggleView"/>.</summary>
/// <param name="Title">Item or service being negotiated.</param>
/// <param name="MerchantName">Display name of the merchant, barkeep, or informant.</param>
/// <param name="Mode">Active classic <see cref="HaggleMode"/>.</param>
/// <param name="CurrentPrice">Merchant's current asking or offered price in gold.</param>
/// <param name="RepairDays">Current negotiated repair duration in days.</param>
/// <param name="RoundsLeft">Remaining merchant patience counter.</param>
public readonly record struct ShopHaggleHeaderView(
    string Title,
    string MerchantName,
    HaggleMode Mode,
    uint CurrentPrice,
    int RepairDays,
    byte RoundsLeft);
