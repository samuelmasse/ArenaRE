namespace ArenaRE;

/// <summary>Handles Tavern room rental, sneaking into rooms, and drink purchases.</summary>
[Level]
public class LevelShopTavernServiceController(
    WorldSession session,
    WorldShopServices shops,
    WorldShopTextContexts textContexts,
    LevelPlayerMotor motor,
    LevelShopRuntime runtime,
    LevelShopTransitions transitions,
    LevelShopHaggleController haggleController,
    LevelShopCrimeHandler crimeHandler)
{
    /// <summary>Opens the Tavern room rental list.</summary>
    public void OpenRentRoomList()
    {
        runtime.Data.Stock.TavernRooms = shops.Tavern.GetRoomOptions();
        runtime.OpenList(ShopListPurpose.TavernRentRoom);
    }

    /// <summary>Opens the confirmation dialog for sneaking upstairs into an unoccupied tavern room.</summary>
    public void PromptSneakIntoRoom() =>
        runtime.BeginYesNo(
            ShopYesNoPurpose.ConfirmTavernSneak,
            0,
            "SNEAK INTO ROOM",
            "Attempt to sneak upstairs into an unoccupied room without paying?",
            "Yes",
            "No",
            null);

    /// <summary>Opens the Tavern drinks menu.</summary>
    public void OpenBuyDrinkList()
    {
        runtime.Data.Stock.TavernDrinks = shops.Tavern.GetDrinkOptions(runtime.Data.BuildingIdentity.ShopkeeperSeed);
        runtime.OpenList(ShopListPurpose.TavernBuyDrink);
    }

    /// <summary>Handles selecting a Tavern room tier (free holiday stay or inline stay-days prompt).</summary>
    public void SelectRentRoom(int index)
    {
        var rooms = runtime.Data.Stock.TavernRooms;

        if ((uint)index >= (uint)rooms.Count)
            return;

        var room = rooms[index];

        if (room.IsFreeHoliday)
        {
            ref readonly var id = ref runtime.Data.BuildingIdentity;
            ref readonly var profile = ref runtime.Data.BuildingProfile;

            if (shops.Tavern.TryRentRoom(id.LocationKey, id.BuildingIndex, room.RoomTier, 1, 0u, out _))
            {
                runtime.BeginYesNo(
                    ShopYesNoPurpose.ConfirmRestInRoom,
                    room.RoomTier,
                    "HOLIDAY ROOM",
                    $"On this festival day {profile.BuildingTitle} offers a {room.Name} room freely for 1 night! Rest now?",
                    "Yes",
                    "No",
                    null);
            }

            return;
        }

        runtime.BeginNumericInput(
            ShopNumericPromptPurpose.TavernRoomDays,
            index,
            string.Empty,
            textContexts.ShopUi.Messages.TavernStayDaysPrompt,
            null,
            string.Empty,
            2,
            true);
    }

    /// <summary>Begins Tavern room haggling for the entered number of nights.</summary>
    public void CommitRoomDays(int targetIndex, uint parsed)
    {
        var rooms = runtime.Data.Stock.TavernRooms;

        if ((uint)targetIndex >= (uint)rooms.Count)
            return;

        if (parsed == 0u)
        {
            runtime.Data.Nav.StatusMessage = string.Empty;
            return;
        }

        var days = (byte)Math.Min(parsed, 255u);
        var room = rooms[targetIndex];
        var total = shops.Tavern.ComputeRoomTotalPrice(room.RoomTier, days);
        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;
        var ctx = textContexts.BuildShopContext(id.ShopKind, profile.BuildingTitle, profile.MerchantName, room.Name);
        var personality = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Personality];
        haggleController.BeginHaggle(
            ShopHagglePurpose.TavernRoom,
            targetIndex,
            days,
            new(
                HaggleMode.TavernRoom,
                total,
                new(profile.ShopProfile.ShopQuality, profile.ShopProfile.PriceFactor, personality, 0, WorldGeography.BuildingKindTavern),
                new(profile.MerchantName, room.Name, 3, null, 0, ctx),
                false,
                false),
            $"Rent {room.Name} ({days} day(s))");
    }

    /// <summary>Purchases and serves the selected tavern drink or displays the insufficient-gold message.</summary>
    public void SelectBuyDrink(int index)
    {
        var drinks = runtime.Data.Stock.TavernDrinks;

        if ((uint)index >= (uint)drinks.Count)
            return;

        var drink = drinks[index];

        if (shops.Tavern.TryBuyDrink(drinks, index, out var drinkResult))
        {
            if (drinkResult.BecameDrunk)
                motor.Messages.ShowEffectMessage(shops.Tavern.FormatDrunkEffectMessage(), 15);

            var fmt = textContexts.ShopUi.Messages.TavernDrinkFinishFormat;
            transitions.DissolveMessageBoxIn(fmt.Replace("%s", drink.Name, StringComparison.Ordinal), 0x60, false);
            return;
        }

        runtime.Data.Nav.StatusMessage = haggleController.NoGoldMessageText;
        runtime.Data.Nav.ActiveOverlay = ShopOverlayKind.None;
    }

    /// <summary>Executes the confirmed or declined Tavern sneak-into-room choice.</summary>
    public void CommitSneakChoice(int choice)
    {
        if (choice != 0)
        {
            runtime.Data.Nav.StatusMessage = "You decide not to risk sneaking upstairs.";
            return;
        }

        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;

        if (shops.Tavern.TrySneakIntoRoom(id.LocationKey, id.BuildingIndex, profile.ShopProfile.ShopLevel, out var sneak))
        {
            var rooms = runtime.Data.Stock.TavernRooms;
            var roomName = (uint)sneak.RoomTier < (uint)rooms.Count ? rooms[sneak.RoomTier].Name : "unoccupied";
            runtime.BeginYesNo(
                ShopYesNoPurpose.ConfirmRestInRoom,
                sneak.RoomTier,
                "SNEAK SUCCEEDED",
                $"You slip unnoticed into a {roomName} room for the night! Rest now?",
                "Yes",
                "No",
                null);
            return;
        }

        if (sneak.Lockpick.GuardsAlerted)
        {
            crimeHandler.TriggerCrimeGuardsAndClose("Hey! Get out of there! Guards!");
            return;
        }

        runtime.Data.Nav.StatusMessage = "The stairs creak and you retreat before the innkeeper spots you.";
    }
}
