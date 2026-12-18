namespace ArenaRE;

/// <summary>Immutable view data for the interactive <see cref="WorldHaggle"/> modal.</summary>
/// <param name="Header">Merchant, price, repair duration, and patience header fields.</param>
/// <param name="CanCounterOffer">Whether submitting a numeric counter-offer is permitted.</param>
/// <param name="Dialogue">Formatted merchant haggle line from <see cref="WorldHaggle"/>.</param>
/// <param name="OfferInput">Current ASCII digits typed by the player.</param>
/// <param name="PromptLabel">Prompt text above the numeric entry box.</param>
/// <param name="IsRepairDaysInput">When true in <see cref="HaggleMode.Repair"/>, the input box edits desired days instead of gold.</param>
/// <param name="Phase">Active classic haggle interaction phase.</param>
public readonly record struct ShopHaggleView(
    ShopHaggleHeaderView Header,
    bool CanCounterOffer,
    string Dialogue,
    string OfferInput,
    string PromptLabel,
    bool IsRepairDaysInput,
    ShopHagglePhase Phase);
