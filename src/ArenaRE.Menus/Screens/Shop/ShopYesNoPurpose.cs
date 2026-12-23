namespace ArenaRE;

/// <summary>Confirmation purpose for the shop Yes/No (or 3-choice) modal.</summary>
public enum ShopYesNoPurpose
{
    /// <summary>No confirmation modal active.</summary>
    None = 0,

    /// <summary>Confirming sale of an equipped item.</summary>
    ConfirmSellEquipped = 1,

    /// <summary>Asking whether to rest immediately in a rented or sneaked tavern room.</summary>
    ConfirmRestInRoom = 2,

    /// <summary>Confirming an attempt to sneak into an unoccupied tavern room.</summary>
    ConfirmTavernSneak = 3,

    /// <summary>Confirming paid Temple healing.</summary>
    ConfirmTempleHeal = 4,

    /// <summary>Choosing whether to pay, refuse, or leave an artifact informant.</summary>
    InformantPaidChoice = 5,

    /// <summary>Accepting or declining a main-quest building contact offer.</summary>
    MainQuestOffer = 6,

    /// <summary>Accepting or declining a tavern errand offer.</summary>
    AcceptTavernErrand = 7,

    /// <summary>Accepting or declining a provincial palace radiant quest commission.</summary>
    AcceptPalaceQuest = 8,

    /// <summary>Choosing New repair, Old pending job inspection, or Cancel at an Equipment Store.</summary>
    RepairNewOrOld = 9,

    /// <summary>Confirming an Equipment Store repair gold cost and turnaround quote.</summary>
    ConfirmRepairQuote = 10,

    /// <summary>Confirming a Mages Guild item identification fee.</summary>
    ConfirmGuildIdentify = 11,
}
