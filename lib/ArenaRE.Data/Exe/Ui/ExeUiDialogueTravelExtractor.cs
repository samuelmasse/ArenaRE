namespace ArenaRE;

/// <summary>Extracts typed NPC talk, shop service, and travel map UI catalogs from the executable.</summary>
public class ExeUiDialogueTravelExtractor
{
    private const ushort DgroupPlaceKindNames = 0x18F5;
    private const ushort DgroupMainQuestPlaceNames = 0x1C7E;
    private const ushort DgroupStealFailedMsg = 0x20FA;
    private const ushort DgroupTerrainBaseCost = 0x349A;
    private const ushort DgroupWildNoClueMsg = 0x3870;
    private const ushort DgroupWildBlockLists = 0x396B;
    private const ushort DgroupTerrainImageName = 0x4086;
    private const ushort DgroupTravelAnimName = 0x4096;
    private const ushort DgroupBoatExitMsg = 0x41B0;
    private const ushort DgroupBoatProwImgName = 0x420F;
    private const ushort DgroupMsgCannotTravelHere = 0x5D0D;
    private const ushort DgroupMsgEnemiesNear = 0x5D2A;
    private const ushort DgroupMsgCannotTravelBoat = 0x5D56;
    private const ushort DgroupLabelAboveTable = 0x6AA0;
    private const ushort DgroupBlinkMarkerName = 0x6AA4;
    private const ushort DgroupOutMarkerName = 0x6AB1;
    private const ushort DgroupStaffDungeonCifName = 0x6ABC;
    private const ushort DgroupSearchPromptText = 0x6AD1;
    private const ushort DgroupUnwellPromptText = 0x6B1D;
    private const ushort DgroupCityIconName = 0x6B80;
    private const ushort DgroupTownIconName = 0x6B89;
    private const ushort DgroupVillageIconName = 0x6B92;
    private const ushort DgroupDungeonIconName = 0x6B9E;
    private const ushort DgroupProvinceOutlineCifName = 0x6BAA;
    private const ushort DgroupMapBtnsMnuName = 0x6C29;
    private const ushort DgroupTamrielMnuName = 0x6C35;
    private const ushort DgroupImperialCityPhrase = 0x6C42;
    private const ushort DgroupWorldWindowRec = 0x6C56;
    private const ushort DgroupProvinceWindowRec = 0x6C7C;
    private const ushort DgroupQuestOfferEntries = 0x6D71;
    private const ushort DgroupMagesGuildName = 0x6F11;
    private const ushort DgroupGuildAlreadyIdentifiedMsg = 0x6F5C;
    private const ushort DgroupGuildDetectCostFmt = 0x6F7B;
    private const ushort DgroupGuildIdentifiedMsg = 0x714F;
    private const ushort DgroupGuildPotionQtyPromptFmt = 0x71BF;
    private const ushort DgroupGuildDetectFreeMsg = 0x7210;
    private const ushort DgroupRoomsAvailableTitle = 0x7351;
    private const ushort DgroupTavernSneakFailedMsg = 0x7361;
    private const ushort DgroupTavernSneakPromptMsg = 0x7379;
    private const ushort DgroupTavernStayDaysPrompt = 0x739E;
    private const ushort DgroupTavernSneakRoomFmt = 0x73C6;
    private const ushort DgroupTavernDrinkFinishFmt = 0x74AF;
    private const ushort DgroupTavernFreeRoomMsg = 0x74FB;
    private const ushort DgroupTempleMenuTitle = 0x7554;
    private const ushort DgroupTempleMenuEntries = 0x756A;
    private const ushort DgroupTempleBlessingMsg = 0x75A3;
    private const ushort DgroupTempleHealedFmt = 0x75BC;
    private const ushort DgroupTempleFullHealthFmt = 0x75D3;
    private const ushort DgroupTempleDonationPrompt = 0x75F7;
    private const ushort DgroupTempleCureNoneFmt = 0x766C;
    private const ushort DgroupTempleHealCostFmt = 0x76A7;
    private const ushort DgroupChestOpenedMsg = 0x7C4B;
    private const ushort DgroupNoItemHereMsg = 0x7CD3;
    private const ushort DgroupEmperorBusyMsg = 0x80EB;
    private const ushort DgroupWildCityOnlyMsg = 0x849A;
    private const ushort DgroupWildNoIdeaMsg = 0x84B0;
    private const ushort DgroupFlatGreetingTable = 0x84E4;
    private const ushort DgroupNonCasterRefusal = 0x8512;
    private const ushort DgroupTalkMenuTitle = 0x8523;
    private const ushort DgroupTalkMenuEntries = 0x8536;
    private const ushort DgroupRumorMenuTitle = 0x857B;
    private const ushort DgroupRumorMenuEntries = 0x858C;
    private const ushort DgroupTalkNotSureMsg = 0x85A9;
    private const ushort DgroupWhereIsCityList = 0x85D3;
    private const ushort DgroupWhereIsWildList = 0x8635;
    private const ushort DgroupUnknownCategoryTable = 0x8693;
    private const ushort DgroupStolenItemFmt = 0x8B29;
    private const ushort DgroupEquippedSellConfirm = 0x8B46;

    private const ushort DataArrivalPrefix = 0x4F05;
    private const ushort DataArrivalDatePrefix = 0x4F1A;
    private const ushort DataArrivalDaysFmt = 0x4F27;
    private const ushort DataDungeonTitleFmt = 0x4F4D;
    private const ushort DataImperialTitleFmt = 0x4F61;
    private const ushort DataPlaceTitleFmt = 0x4F74;
    private const ushort DataWeatherPrefix = 0x4F92;
    private const ushort DataDaysFmt = 0x4FB2;
    private const ushort DataDistanceFmt = 0x4FD8;
    private const ushort DataArrivalPrefixFmt = 0x4FF6;
    private const ushort DataAlreadyHereFmt = 0x500C;
    private const ushort DataSelectDestMsg = 0x5024;
    private const int RegionRecordStride = 0x62;

    /// <summary>Extracts <see cref="NpcTalkCatalog"/> from <paramref name="image"/>.</summary>
    public NpcTalkCatalog ExtractNpcTalk(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var messages = new NpcTalkMessages(
            image.ReadCString(dg, DgroupWildNoClueMsg),
            image.ReadCString(dg, DgroupBoatExitMsg),
            image.ReadCString(dg, DgroupBoatProwImgName),
            image.ReadCString(dg, DgroupChestOpenedMsg),
            image.ReadCString(dg, DgroupNoItemHereMsg),
            image.ReadCString(dg, DgroupWildCityOnlyMsg),
            image.ReadCString(dg, DgroupWildNoIdeaMsg),
            image.ReadCString(dg, DgroupTalkNotSureMsg));
        var menus = new NpcTalkMenus(
            image.ReadCString(dg, DgroupTalkMenuTitle),
            image.ReadNearPtrStrings(dg, DgroupTalkMenuEntries, 4),
            image.ReadCString(dg, DgroupRumorMenuTitle),
            image.ReadNearPtrStrings(dg, DgroupRumorMenuEntries, 2),
            image.ReadNullSeparatedStrings(dg, DgroupWhereIsCityList, 9),
            image.ReadNullSeparatedStrings(dg, DgroupWhereIsWildList, 9),
            image.ReadNullSeparatedStrings(dg, DgroupMainQuestPlaceNames, 8));
        var greetings = new NpcFlatGreetingSpec[16];

        for (var i = 0; i < greetings.Length; i++)
        {
            var off = (ushort)(DgroupFlatGreetingTable + (i << 1));
            greetings[i] = new(image.ReadU8(dg, off), image.ReadU8(dg, (ushort)(off + 1)));
        }

        var wildLists = new byte[3][];

        for (var i = 0; i < wildLists.Length; i++)
        {
            var ptr = image.ReadU16(dg, (ushort)(DgroupWildBlockLists + i * 2));
            var count = image.ReadU8(dg, ptr);
            wildLists[i] = count is > 0 and <= 32 ? image.ReadBytes(dg, (ushort)(ptr + 1), count) : [];
        }

        var tables = new NpcTalkTables(greetings, wildLists, image.ReadBytes(dg, DgroupUnknownCategoryTable, 64));
        return new(messages, menus, tables);
    }

    /// <summary>Extracts <see cref="ShopUiCatalog"/> from <paramref name="image"/>.</summary>
    public ShopUiCatalog ExtractShopUi(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var menus = new ShopUiMenus(
            ReadShopMenu(image, 0x8A74, [0x8A97, 0x8AA0, 0x8AAA, 0x8AB6, 0x8AC3]),
            ReadShopMenu(image, 0x8AD5, [0x8AEE, 0x8AFA]),
            ReadShopMenu(image, 0x6EAE, [0x6ED1, 0x6EDA, 0x6EEC, 0x6EFC, 0x6F07]),
            ReadShopMenu(image, 0x6EAE, [0x6F2C, 0x6F35, 0x6F47, 0x6F52]),
            ReadShopMenu(image, 0x6FCD, [0x6FE7, 0x6FF4, 0x7005]),
            ReadShopMenu(image, 0x6FCD, [0x701A, 0x7027]),
            ReadShopMenu(image, 0x6FCD, [0x711C, 0x7128]),
            ReadShopMenu(image, 0x723C, [0x72C4, 0x72D4, 0x72E0]));
        var messages = new ShopUiMessages(
            ReadShopMenu(image, 0x723C, [0x725F, 0x726F, 0x727F, 0x7296, 0x72A2]),
            image.ReadCString(dg, DgroupNonCasterRefusal),
            image.ReadCString(dg, DgroupEmperorBusyMsg),
            image.ReadCString(dg, DgroupEquippedSellConfirm),
            image.ReadCString(dg, DgroupMagesGuildName),
            image.ReadCString(dg, DgroupRoomsAvailableTitle),
            image.ReadCString(dg, DgroupTavernStayDaysPrompt),
            image.ReadCString(dg, DgroupTavernDrinkFinishFmt),
            image.ReadCString(dg, DgroupStealFailedMsg),
            image.ReadCString(dg, DgroupStolenItemFmt),
            image.ReadCString(dg, DgroupGuildPotionQtyPromptFmt),
            image.ReadCString(dg, DgroupGuildAlreadyIdentifiedMsg),
            image.ReadCString(dg, DgroupGuildDetectCostFmt),
            image.ReadCString(dg, DgroupGuildIdentifiedMsg),
            image.ReadCString(dg, DgroupGuildDetectFreeMsg),
            image.ReadCString(dg, DgroupTavernSneakFailedMsg),
            image.ReadCString(dg, DgroupTavernSneakPromptMsg),
            image.ReadCString(dg, DgroupTavernSneakRoomFmt),
            image.ReadCString(dg, DgroupTavernFreeRoomMsg));
        var templeEntries = image.ReadNearPtrStrings(dg, DgroupTempleMenuEntries, 4);

        for (var i = 0; i < templeEntries.Length; i++)
            templeEntries[i] = templeEntries[i].TrimEnd('\r', '\n');

        var templeMenu = new ShopMenuOptions(
            image.ReadCString(dg, DgroupTempleMenuTitle).TrimEnd('\r', '\n'),
            templeEntries);
        var temple = new ShopUiTempleMessages(
            templeMenu,
            image.ReadCString(dg, DgroupTempleBlessingMsg),
            image.ReadCString(dg, DgroupTempleHealedFmt),
            image.ReadCString(dg, DgroupTempleFullHealthFmt),
            image.ReadCString(dg, DgroupTempleDonationPrompt),
            image.ReadCString(dg, DgroupTempleCureNoneFmt),
            image.ReadCString(dg, DgroupTempleHealCostFmt));
        var questOfferOptions = image.ReadNearPtrStrings(dg, DgroupQuestOfferEntries, 2);
        return new(menus, messages, temple, questOfferOptions);
    }

    /// <summary>Extracts <see cref="TravelMapCatalog"/> from <paramref name="image"/>.</summary>
    public TravelMapCatalog ExtractTravelMap(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort ds = AcdImage.DataSegment;
        var assets = new TravelMapAssets(
            image.ReadCString(dg, DgroupTerrainImageName),
            image.ReadCString(dg, DgroupTravelAnimName),
            image.ReadCString(dg, DgroupBlinkMarkerName),
            image.ReadCString(dg, DgroupOutMarkerName),
            image.ReadCString(dg, DgroupStaffDungeonCifName),
            image.ReadCString(dg, DgroupProvinceOutlineCifName),
            image.ReadCString(dg, DgroupMapBtnsMnuName),
            image.ReadCString(dg, DgroupTamrielMnuName));
        var icons = new TravelMapIcons(
            image.ReadCString(dg, DgroupCityIconName),
            image.ReadCString(dg, DgroupTownIconName),
            image.ReadCString(dg, DgroupVillageIconName),
            image.ReadCString(dg, DgroupDungeonIconName),
            image.ReadBytes(dg, DgroupLabelAboveTable, 4),
            image.ReadBytes(dg, DgroupTerrainBaseCost, 152),
            ReadWindowRegionRects(image, DgroupWorldWindowRec),
            ReadWindowRegionRects(image, DgroupProvinceWindowRec));
        var guards = new TravelMapGuardMessages(
            image.ReadCString(dg, DgroupMsgCannotTravelHere),
            image.ReadCString(dg, DgroupMsgEnemiesNear),
            image.ReadCString(dg, DgroupMsgCannotTravelBoat),
            image.ReadCString(dg, DgroupSearchPromptText),
            image.ReadCString(dg, DgroupUnwellPromptText),
            image.ReadCString(dg, DgroupImperialCityPhrase),
            image.ReadNullSeparatedStrings(dg, DgroupPlaceKindNames, 5));
        var arrivals = new TravelMapArrivalFormats(
            image.ReadCString(ds, DataArrivalPrefix),
            image.ReadCString(ds, DataArrivalDatePrefix),
            image.ReadCString(ds, DataArrivalDaysFmt),
            image.ReadCString(ds, DataDungeonTitleFmt),
            image.ReadCString(ds, DataImperialTitleFmt),
            image.ReadCString(ds, DataPlaceTitleFmt),
            image.ReadCString(ds, DataWeatherPrefix),
            image.ReadCString(ds, DataDaysFmt));
        var routes = new TravelMapRouteFormats(
            image.ReadCString(ds, DataDistanceFmt),
            image.ReadCString(ds, DataArrivalPrefixFmt),
            image.ReadCString(ds, DataAlreadyHereFmt),
            image.ReadCString(ds, DataSelectDestMsg));
        return new(assets, icons, guards, arrivals, routes);
    }

    private static ShopMenuOptions ReadShopMenu(AcdImage image, ushort titleOff, ReadOnlySpan<ushort> entryOffsets)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var entries = new string[entryOffsets.Length];

        for (var i = 0; i < entryOffsets.Length; i++)
            entries[i] = image.ReadCString(dg, entryOffsets[i]).TrimEnd('\r', '\n');

        return new(image.ReadCString(dg, titleOff).TrimEnd('\r', '\n'), entries);
    }

    private static Box2i[] ReadWindowRegionRects(AcdImage image, ushort windowRecDgroupOff)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var regOff = image.ReadU16(dg, (ushort)(windowRecDgroupOff + 0x04));
        var regSeg = image.ReadU16(dg, (ushort)(windowRecDgroupOff + 0x06));
        var regCount = image.ReadU16(dg, (ushort)(windowRecDgroupOff + 0x10));

        if (regSeg == 0 || regCount == 0 || regCount > 32)
            return [];

        var result = new Box2i[regCount];

        for (var i = 0; i < regCount; i++)
        {
            var entryOff = (ushort)(regOff + i * RegionRecordStride);
            var x = image.ReadI16(regSeg, entryOff);
            var y = image.ReadI16(regSeg, (ushort)(entryOff + 2));
            var w = image.ReadI16(regSeg, (ushort)(entryOff + 4));
            var h = image.ReadI16(regSeg, (ushort)(entryOff + 6));
            result[i] = new(new(x, y), new(w, h));
        }

        return result;
    }
}
