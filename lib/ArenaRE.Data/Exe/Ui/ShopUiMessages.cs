namespace ArenaRE;

/// <summary>Tavern menu without room and shop service prompts unpacked from the executable.</summary>
public readonly record struct ShopUiMessages(
    ShopMenuOptions TavernMainNoRoom,
    string NonCasterRefusal,
    string EmperorBusy,
    string EquippedSellConfirm,
    string MagesGuildName,
    string RoomsAvailableTitle,
    string TavernStayDaysPrompt,
    string TavernDrinkFinishFormat,
    string StealFailedMessage,
    string StolenItemFormat,
    string GuildPotionQuantityPromptFormat,
    string GuildAlreadyIdentified,
    string GuildDetectCostFormat,
    string GuildIdentifiedMessage,
    string GuildDetectFreeMessage,
    string TavernSneakFailedMessage,
    string TavernSneakPrompt,
    string TavernSneakRoomFormat,
    string TavernFreeRoomMessage);
