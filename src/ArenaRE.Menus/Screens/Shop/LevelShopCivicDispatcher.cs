namespace ArenaRE;

/// <summary>Routes Tavern, Temple, Palace, and Main Quest Contact menu, list, numeric, and confirmation actions.</summary>
[Level]
public class LevelShopCivicDispatcher(
    LevelShopRuntime runtime,
    LevelShopTavernServiceController tavernService,
    LevelShopTavernRestController tavernRest,
    LevelShopTavernQuestController tavernQuests,
    LevelShopTempleController temple,
    LevelShopPalaceController palace)
{
    /// <summary>Executes the Main Quest Contact action shared across Guilds, Temples, and Palaces.</summary>
    public void RunMainQuestContact() => palace.RunMainQuestContact();

    /// <summary>Executes a Tavern stacked menu action.</summary>
    public void ExecuteTavernMenuAction(string label)
    {
        switch (label)
        {
            case "Get a Room":
            case "Rent a Room":
                tavernService.OpenRentRoomList();
                break;

            case "Rest in Room":
                tavernRest.RestInRentedTavernRoom();
                break;

            case "Sneak into a Room":
            case "Sneak into Room":
                tavernService.PromptSneakIntoRoom();
                break;

            case "Buy Drinks":
            case "Buy a Drink":
                tavernService.OpenBuyDrinkList();
                break;

            case "Rumors":
            case "Rumors / Informant":
                tavernQuests.OpenRumorTypeMenu();
                break;

            case "General":
                tavernQuests.RunTavernRumorChoice(isWork: false);
                break;

            case "Work":
                tavernQuests.RunTavernRumorChoice(isWork: true);
                break;

            case "Ask for Work":
                tavernQuests.RunErrands();
                break;
        }
    }

    /// <summary>Executes a Temple stacked menu action.</summary>
    public void ExecuteTempleMenuAction(string label) => temple.ExecuteMenuAction(label);

    /// <summary>Executes a Palace stacked menu action.</summary>
    public void ExecutePalaceMenuAction(string label) => palace.ExecuteMenuAction(label);

    /// <summary>Routes Tavern and Temple list row selections.</summary>
    public void ExecuteListSelection(ShopListPurpose purpose, int index)
    {
        switch (purpose)
        {
            case ShopListPurpose.TavernRentRoom:
                tavernService.SelectRentRoom(index);
                break;

            case ShopListPurpose.TavernBuyDrink:
                tavernService.SelectBuyDrink(index);
                break;

            case ShopListPurpose.TempleCures:
                temple.SelectCure(index);
                break;
        }
    }

    /// <summary>Routes Tavern and Temple numeric prompt submissions.</summary>
    public void CommitNumericInput(ShopNumericPromptPurpose purpose, int targetIndex, uint parsed)
    {
        switch (purpose)
        {
            case ShopNumericPromptPurpose.TavernRoomDays:
                tavernService.CommitRoomDays(targetIndex, parsed);
                break;

            case ShopNumericPromptPurpose.TempleBlessingDonation:
                temple.CommitBlessingDonation(parsed);
                break;
        }
    }

    /// <summary>Routes Tavern, Temple, Palace, and Main Quest Yes/No confirmations.</summary>
    public void CommitYesNoChoice(ShopYesNoPurpose purpose, int payloadIndex, int choice)
    {
        switch (purpose)
        {
            case ShopYesNoPurpose.ConfirmRestInRoom:
                if (choice == 0)
                    tavernRest.RestInRentedTavernRoom();
                else runtime.Data.Nav.StatusMessage = "Your room awaits whenever you wish to rest.";

                break;

            case ShopYesNoPurpose.ConfirmTavernSneak:
                tavernService.CommitSneakChoice(choice);
                break;

            case ShopYesNoPurpose.ConfirmTempleHeal:
                temple.CommitHealChoice(choice);
                break;

            case ShopYesNoPurpose.InformantPaidChoice:
                tavernQuests.CommitInformantPaidChoice(choice);
                break;

            case ShopYesNoPurpose.MainQuestOffer:
                palace.CommitMainQuestOffer(choice);
                break;

            case ShopYesNoPurpose.AcceptTavernErrand:
                tavernQuests.CommitAcceptErrand(payloadIndex, choice);
                break;

            case ShopYesNoPurpose.AcceptPalaceQuest:
                palace.CommitAcceptPalaceQuest(payloadIndex, choice);
                break;
        }
    }
}
