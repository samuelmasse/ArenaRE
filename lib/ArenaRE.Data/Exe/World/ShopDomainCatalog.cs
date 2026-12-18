namespace ArenaRE;

/// <summary>Haggle dialogue filenames, prompts, tavern drinks, drunk factors, and temple cure tables.</summary>
public readonly record struct ShopDomainCatalog(
    string NoGoldMessage,
    string HaggleOfferPrompt,
    string[] HaggleDialogueFiles,
    string[] DrinkNames,
    byte[] DrinkPrices,
    byte[] DrunkFactors,
    string[] CureNames,
    byte[] CurePriceFactors);
