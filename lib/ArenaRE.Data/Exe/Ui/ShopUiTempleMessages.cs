namespace ArenaRE;

/// <summary>Temple root menu and classic service prompts unpacked from the executable.</summary>
public readonly record struct ShopUiTempleMessages(
    ShopMenuOptions RootMenu,
    string BlessingReceived,
    string HealedFormat,
    string FullHealthFormat,
    string DonationPrompt,
    string CureNoneFormat,
    string HealCostFormat);
