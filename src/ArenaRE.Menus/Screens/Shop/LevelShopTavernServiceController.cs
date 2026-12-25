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
    public void PromptSneakIntoRoom()
    {
        runtime.Flags.LingeringHaggleButtonsImg = "YESNO.IMG";
        runtime.BeginYesNo(
            ShopYesNoPurpose.ConfirmTavernSneak,
            0,
            string.Empty,
            textContexts.ShopUi.Messages.TavernSneakPrompt,
            "Yes",
            "No",
            "Cancel");
    }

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

        session.State.Carryover.RestRegenKind = (byte)index;
        var room = rooms[index];

        if (room.IsFreeHoliday)
        {
            ref readonly var id = ref runtime.Data.BuildingIdentity;

            if (shops.Tavern.TryRentRoom(id.LocationKey, id.BuildingIndex, room.RoomTier, 1, 0u, out _))
                transitions.DissolveMessageBoxIn(textContexts.ShopUi.Messages.TavernFreeRoomMessage, 0x60, false);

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

        session.State.Carryover.RestRegenKind = (byte)index;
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
            runtime.Flags.LingeringHaggleButtonsImg = null;
            return;
        }

        ref readonly var id = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;

        if (shops.Tavern.TrySneakIntoRoomDeferredWitness(
            id.LocationKey, id.BuildingIndex, profile.ShopProfile.ShopLevel, false, out var sneak))
        {
            var rooms = runtime.Data.Stock.TavernRooms;
            var roomName = (uint)sneak.RoomTier < (uint)rooms.Count ? rooms[sneak.RoomTier].Name : "Single";
            var msg = textContexts.ShopUi.Messages.TavernSneakRoomFormat.Replace("%s", roomName, StringComparison.Ordinal);
            runtime.Flags.LingeringHaggleButtonsImg = "YESNO.IMG";
            transitions.DissolveMessageBoxIn(msg, 0x60, false);
            return;
        }

        runtime.Flags.LingeringHaggleButtonsImg = "YESNO.IMG";
        transitions.DissolveMessageBoxIn(
            textContexts.ShopUi.Messages.TavernSneakFailedMessage,
            0x60,
            false,
            HandleFailedTavernSneakWitness,
            useFontA: true);
    }

    private void HandleFailedTavernSneakWitness()
    {
        runtime.Flags.LingeringHaggleButtonsImg = null;

        if (shops.Rolls.RollShopWitnessCheck(ShopContextSeedRules.ClassicStealMessageBoxWitnessBias, true))
            crimeHandler.TriggerCrimeGuardsAndClose(string.Empty);
    }
}
