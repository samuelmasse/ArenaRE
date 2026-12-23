namespace ArenaRE;

/// <summary>Prompt purpose for the shop numeric entry modal.</summary>
public enum ShopNumericPromptPurpose
{
    /// <summary>No numeric prompt active.</summary>
    None = 0,

    /// <summary>Mages Guild potion quantity input.</summary>
    GuildPotionQuantity = 1,

    /// <summary>Tavern room stay duration input in days.</summary>
    TavernRoomDays = 2,

    /// <summary>Temple blessing gold donation input.</summary>
    TempleBlessingDonation = 3,

    /// <summary>Equipment Store custom repair gold offer input.</summary>
    RepairGoldOffer = 4,

    /// <summary>Equipment Store custom repair turnaround days input.</summary>
    RepairDaysOffer = 5,
}
