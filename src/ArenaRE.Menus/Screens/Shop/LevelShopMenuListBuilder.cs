namespace ArenaRE;

/// <summary>Builds stacked menu entries and scrollable list window rows for every building service mode.</summary>
[Level]
public class LevelShopMenuListBuilder(
    AppArenaContent content,
    WorldSession session,
    WorldShopServices shops,
    LevelShopRuntime runtime)
{
    private ShopUiCatalog ShopUi => content.Catalog.Tables.Domains.UiScreens.ShopUi;

    /// <summary>Builds the stacked menu heading and entries for the active building and submenu page.</summary>
    public (string MenuTitle, IReadOnlyList<string> Options) BuildCurrentMenu()
    {
        var shopMenus = ShopUi.Menus;

        switch (runtime.Data.Nav.ActiveMenuPage)
        {
            case ShopMenuPage.StoreBuy:
                return (shopMenus.EquipBuy.Title, shopMenus.EquipBuy.Entries);

            case ShopMenuPage.StoreRepair:
            {
                var jobs = shops.Store.GetRepairJobsAtLocation(runtime.Data.BuildingIdentity.LocationKey);
                return ("REPAIR SERVICE", ["Repair an Item", $"Claim Repairs ({jobs.Count})", "Back"]);
            }

            case ShopMenuPage.GuildBuy:
                return BuildGuildBuyMenu(shopMenus);

            case ShopMenuPage.GuildSteal:
                return (shopMenus.MagesBuyPotionsAndMagic.Title, shopMenus.MagesBuyPotionsAndMagic.Entries);

            case ShopMenuPage.TavernRumorType:
            {
                var rumorMenus = content.Catalog.Tables.Domains.UiScreens.NpcTalk.Menus;
                return (rumorMenus.RumorMenuTitle, rumorMenus.RumorMenuEntries);
            }
        }

        return BuildRootMenu(shopMenus);
    }

    /// <summary>Builds the active scrollable list window heading, skin kind, and formatted rows.</summary>
    public (string Title, ArenaListKind Kind, IReadOnlyList<string> Items) BuildActiveListData()
    {
        var purpose = runtime.Data.Nav.ActiveListPurpose;

        if (purpose is ShopListPurpose.StoreBuyWeapons or ShopListPurpose.StoreBuyArmor
            or ShopListPurpose.StoreSellInventory or ShopListPurpose.StoreRepairInventory
            or ShopListPurpose.StoreRepairJobs or ShopListPurpose.StoreRepairReasons)
        {
            return BuildStoreList(purpose);
        }

        if (purpose is ShopListPurpose.GuildBuyPotions or ShopListPurpose.GuildBuySpells
            or ShopListPurpose.GuildBuyMagicItems or ShopListPurpose.GuildIdentifyInventory)
        {
            return BuildGuildList(purpose);
        }

        return BuildTavernTempleList(purpose);
    }

    /// <summary>Builds the Spellmaker Effects action submenu options based on available draft slots.</summary>
    public static IReadOnlyList<string> BuildSpellmakerEffectsMenuOptions(
        AppArenaContent content,
        WorldSpellmaker spellmaker)
    {
        var entries = content.Catalog.Tables.Domains.WorldDomain.Spellmaker.Strings.EffectsMenu.Entries;

        if (entries.Length < 3)
            return entries;

        var addEntry = spellmaker.Draft.HasFreeSlot
            ? entries[0]
            : entries[0].Replace("\t\u00D6", "\t\u0000", StringComparison.Ordinal)
                .Replace("\t\u00D8", "\t\u0000", StringComparison.Ordinal);
        return [addEntry, entries[1], entries[2]];
    }

    private (string MenuTitle, IReadOnlyList<string> Options) BuildGuildBuyMenu(ShopUiMenus shopMenus)
    {
        var guildStock = runtime.Data.Stock.GuildStock;
        var hasStock = guildStock != null && guildStock.Items.Count >= 1;
        var canCast = ShopRules.CanAccessSpellServices(session.Player.Identity.ClassByte);
        var menu = hasStock && canCast
            ? shopMenus.MagesBuyCaster
            : canCast
                ? shopMenus.MagesBuyNonCaster
                : shopMenus.MagesBuyPotionsAndMagic;
        return (menu.Title, menu.Entries);
    }

    private (string MenuTitle, IReadOnlyList<string> Options) BuildRootMenu(ShopUiMenus shopMenus)
    {
        ref readonly var identity = ref runtime.Data.BuildingIdentity;
        ref readonly var profile = ref runtime.Data.BuildingProfile;

        switch (identity.ShopKind)
        {
            case ArenaShopKind.EquipmentStore:
                return (shopMenus.EquipMain.Title, shopMenus.EquipMain.Entries);

            case ArenaShopKind.MagesGuild:
            {
                var canCast = ShopRules.CanAccessSpellServices(session.Player.Identity.ClassByte);
                var menu = canCast ? shopMenus.MagesCasterMain : shopMenus.MagesNonCasterMain;
                return (menu.Title, menu.Entries);
            }

            case ArenaShopKind.Tavern:
            {
                var hasRoom = ShopContextSeedRules.HasActiveRentedRoom(session, identity.LocationKey, identity.BuildingIndex);
                var menu = hasRoom ? shopMenus.TavernMainWithRoom : ShopUi.Messages.TavernMainNoRoom;
                return (menu.Title, menu.Entries);
            }

            case ArenaShopKind.Temple:
                return (ShopUi.Temple.RootMenu.Title, ShopUi.Temple.RootMenu.Entries);

            case ArenaShopKind.Palace:
                return BuildPalaceRootMenu();

            default:
                return ("MENU OPTIONS", ["Exit"]);
        }
    }

    private (string MenuTitle, IReadOnlyList<string> Options) BuildPalaceRootMenu()
    {
        if (session.Geography.Location.ProvinceIndex == 8)
        {
            var gate = session.Quests.EvaluateEmperorPalaceGate();
            return gate switch
            {
                EmperorPalaceGateOutcome.BeginAudience => ("IMPERIAL PALACE", ["Audience with Emperor", "Exit"]),
                EmperorPalaceGateOutcome.PostVictory => ("IMPERIAL PALACE", ["Exit"]),
                _ => ("IMPERIAL PALACE", ["Seek Audience", "Exit"]),
            };
        }

        return ("ROYAL PALACE", ["Audience / Work", "Exit"]);
    }

    private (string Title, ArenaListKind Kind, IReadOnlyList<string> Items) BuildStoreList(ShopListPurpose purpose)
    {
        var items = new List<string>();
        var stock = runtime.Data.Stock;
        var tables = content.Catalog.Tables;

        switch (purpose)
        {
            case ShopListPurpose.StoreBuyWeapons when stock.StoreStock != null:
                AppendWeaponRows(stock.StoreStock.Weapons, tables, items);
                return ("WEAPONS", ArenaListKind.StoreWeapons, items);
            case ShopListPurpose.StoreBuyArmor when stock.StoreStock != null:
                AppendArmorRows(stock.StoreStock.Armor, tables, items);
                return ("ARMOR", ArenaListKind.StoreArmor, items);
            case ShopListPurpose.StoreSellInventory:
                for (var i = 0; i < stock.InventorySlotMap.Count; i++)
                {
                    var it = session.Player.Pack.Inventory[stock.InventorySlotMap[i]];
                    items.Add(ItemNamingRules.GetDisplayName(it, tables));
                }

                return ("SELL ITEM", ArenaListKind.NewPopList, items);
            case ShopListPurpose.StoreRepairInventory:
                for (var i = 0; i < stock.InventorySlotMap.Count; i++)
                {
                    var it = session.Player.Pack.Inventory[stock.InventorySlotMap[i]];
                    items.Add(ItemNamingRules.GetDisplayName(it, tables));
                }

                return ("REPAIR ITEM", ArenaListKind.NewPopList, items);
            case ShopListPurpose.StoreRepairJobs:
                var jobs = shops.Store.GetRepairJobsAtLocation(runtime.Data.BuildingIdentity.LocationKey);

                for (var i = 0; i < jobs.Count; i++)
                    items.Add(ItemNamingRules.GetDisplayName(jobs[i].Item, tables));

                return ("PENDING REPAIRS", ArenaListKind.NewPopList, items);
            case ShopListPurpose.StoreRepairReasons:
                return ("REPAIR TERMS", ArenaListKind.NewPopList, ShopRepairTextHelper.RepairReasons);
            default:
                return ("LIST", ArenaListKind.NewPopList, items);
        }
    }

    private static void AppendWeaponRows(IReadOnlyList<StoreStockEntry> weapons, ExeGameTables tables, List<string> items)
    {
        for (var i = 0; i < weapons.Count; i++)
        {
            var w = weapons[i];
            var wName = ItemNamingRules.GetDisplayName(w.Item, tables);
            var hands = w.Item.Metrics.HandsOrCharges > 0 ? w.Item.Metrics.HandsOrCharges : (byte)1;
            var weightStr = ShopContextSeedRules.FormatWeaponWeight(w.Item.Metrics.WeightOrStack);
            items.Add($"\t031{wName}\n\t201{hands}\n\t228{weightStr}\n\t235{w.AskingPrice} gp");
        }
    }

    private static void AppendArmorRows(IReadOnlyList<StoreStockEntry> armor, ExeGameTables tables, List<string> items)
    {
        var bodyParts = tables.Items.ArmorBodyPartNames;

        for (var i = 0; i < armor.Count; i++)
        {
            var a = armor[i];
            var aName = ItemNamingRules.GetDisplayName(a.Item, tables);
            var slotStr = ResolveArmorBodyPartLabel(a.Item.SubType, bodyParts);
            var weightWhole = (ushort)(a.Item.Metrics.WeightOrStack >> 8);
            items.Add($"\t029{aName}\n\t185{slotStr}\n\t235{weightWhole}\n\t242{a.AskingPrice} gp");
        }
    }

    private static string ResolveArmorBodyPartLabel(byte armorSubType, string[]? bodyParts)
    {
        if (bodyParts != null && armorSubType < bodyParts.Length)
            return bodyParts[armorSubType];

        return armorSubType switch
        {
            0 => "Chest",
            1 => "Hands",
            2 => "Legs",
            3 or 4 => "Shoulder",
            5 => "Head",
            6 => "Foot",
            >= 7 and <= 10 => "General",
            _ => "Body",
        };
    }

    private (string Title, ArenaListKind Kind, IReadOnlyList<string> Items) BuildGuildList(ShopListPurpose purpose)
    {
        var items = new List<string>();
        var stock = runtime.Data.Stock;
        var tables = content.Catalog.Tables;

        switch (purpose)
        {
            case ShopListPurpose.GuildBuyPotions:
                for (var i = 0; i < stock.GuildPotions.Count; i++)
                {
                    var pot = stock.GuildPotions[i];
                    items.Add($"\t200{pot.UnitPrice} gp\n{pot.Name}");
                }

                return (string.Empty, ArenaListKind.NewPopList, items);

            case ShopListPurpose.GuildBuySpells:
                for (var i = 0; i < stock.GuildSpells.Count; i++)
                {
                    var s = stock.GuildSpells[i];
                    items.Add($"\t200{s.Price} gp\n{s.Spell.Name}");
                }

                return (string.Empty, ArenaListKind.NewPopList, items);

            case ShopListPurpose.GuildBuyMagicItems when stock.GuildStock != null:
                for (var i = 0; i < stock.GuildStock.Items.Count; i++)
                {
                    var m = stock.GuildStock.Items[i];
                    items.Add($"\t031{ItemNamingRules.GetDisplayName(m.Item, tables)}\n\t235{m.AskingPrice} gp");
                }

                return (string.Empty, ArenaListKind.GuildMagic, items);

            case ShopListPurpose.GuildIdentifyInventory:
                for (var i = 0; i < stock.InventorySlotMap.Count; i++)
                {
                    var it = session.Player.Pack.Inventory[stock.InventorySlotMap[i]];
                    items.Add(ItemNamingRules.GetDisplayName(it, tables));
                }

                return ("IDENTIFY ITEM", ArenaListKind.NewPopList, items);

            default:
                return ("LIST", ArenaListKind.NewPopList, items);
        }
    }

    private (string Title, ArenaListKind Kind, IReadOnlyList<string> Items) BuildTavernTempleList(ShopListPurpose purpose)
    {
        var items = new List<string>();
        var stock = runtime.Data.Stock;

        switch (purpose)
        {
            case ShopListPurpose.TavernRentRoom:
                for (var i = 0; i < stock.TavernRooms.Count; i++)
                    items.Add(stock.TavernRooms[i].Name);

                return (ShopUi.Messages.RoomsAvailableTitle, ArenaListKind.TitledPopup, items);

            case ShopListPurpose.TavernBuyDrink:
                for (var i = 0; i < stock.TavernDrinks.Count; i++)
                    items.Add($"\t200{stock.TavernDrinks[i].Price} gp\n{stock.TavernDrinks[i].Name}");

                return (string.Empty, ArenaListKind.NewPopList, items);

            case ShopListPurpose.TempleCures:
                for (var i = 0; i < stock.TempleCures.Count; i++)
                    items.Add($"\t190{stock.TempleCures[i].Cost} gp\n{stock.TempleCures[i].Name}");

                return ($"Curing {session.Player.Identity.Name}...", ArenaListKind.TitledPopup, items);

            default:
                return ("LIST", ArenaListKind.NewPopList, items);
        }
    }
}
