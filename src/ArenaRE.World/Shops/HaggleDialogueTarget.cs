namespace ArenaRE;

/// <summary>Merchant, item, and quest dialogue metadata used for haggle text expansion.</summary>
/// <param name="MerchantName">Merchant display name for macro expansion.</param>
/// <param name="ItemName">Item display name for macro expansion.</param>
/// <param name="HaggleCategoryIndex">1-based item category index for category macro expansion.</param>
/// <param name="HaggleCategoryName">Optional explicit category string override.</param>
/// <param name="QuestStep">Active artifact or informant quest step byte for informant modes.</param>
/// <param name="TextContext">Optional shared text expansion context.</param>
public readonly record struct HaggleDialogueTarget(
    string? MerchantName,
    string? ItemName,
    int HaggleCategoryIndex,
    string? HaggleCategoryName,
    byte QuestStep,
    TextExpansionContext? TextContext);
