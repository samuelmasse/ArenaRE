namespace ArenaRE;

/// <summary>Extracts typed Level simulation catalogs (worldgen, AI, combat, rest, magic, doors, loot).</summary>
public class ExeLevelSimExtractor
{
    private const ushort DgroupGuardMurderSoundFile = 0x1A8E;
    private const ushort DgroupGuardCallSoundFile = 0x1A97;
    private const ushort DgroupSpecialAttackChances = 0x2DE6;
    private const ushort DgroupWildBlockLists = 0x3900;
    private const ushort DgroupWildBlockListCount = 0x392D;
    private const ushort DgroupWildBlockList = 0x392E;
    private const ushort DgroupCityInfTable = 0x3C98;
    private const ushort DgroupWildInfTable = 0x3CF8;
    private const ushort DgroupGoldCharmMsgFmt = 0x41C7;
    private const ushort DgroupCharmUsedMsg = 0x41E8;
    private const ushort DgroupDungeonInfoName = 0x4718;
    private const ushort DgroupMifExtension = 0x4866;
    private const ushort DgroupBannerHourPassed = 0x48E3;
    private const ushort DgroupBannerHoursPassed = 0x48F6;
    private const ushort DgroupBannerHourLeft = 0x4909;
    private const ushort DgroupBannerHoursLeft = 0x491E;
    private const ushort DgroupTextRested = 0x49B1;
    private const ushort DgroupTextDone = 0x49C3;
    private const ushort DgroupTextEnemies = 0x49E9;
    private const ushort DgroupTooHeavyMsg = 0x4B33;
    private const ushort DgroupGoldByClimate = 0x4BEE;
    private const ushort DgroupStaffPieceLabelList = 0x4C12;
    private const ushort DgroupCorpseEmptyFmt = 0x4C70;
    private const ushort DgroupStaffPieceLabelFmt = 0x4C92;
    private const ushort DgroupKeyFoundFmt = 0x4CA5;
    private const ushort DgroupKeyOpenDoorFmt = 0x4CBC;
    private const ushort DgroupNothingHereMsg = 0x4CD7;
    private const ushort DgroupCorpseGoldFmt = 0x4CFA;
    private const ushort DgroupGoldRoutineTable = 0x4D22;
    private const ushort DgroupLevelRoutineTable = 0x4D2C;
    private const ushort DgroupGoldSingleFmt = 0x4D36;
    private const ushort DgroupGoldPluralFmt = 0x4D44;
    private const ushort DgroupPileChances = 0x4D5A;
    private const ushort DgroupPileFineFlags = 0x4D6E;
    private const ushort DgroupPileConditionShares = 0x4D73;
    private const ushort DgroupTextVisionFirstMovie = 0x4E16;
    private const ushort DgroupPilferMsg = 0x5B5C;
    private const ushort DgroupTextEnemiesNear = 0x5CD2;
    private const ushort DgroupTextNotHere = 0x5CF8;
    private const ushort DgroupNpcSpellList = 0x6259;
    private const ushort DgroupRandomMifName = 0x6540;
    private const ushort DgroupBlankMifName = 0x654C;
    private const ushort DgroupStairOffsets = 0x6564;
    private const ushort DgroupGoldFormat = 0x6728;
    private const ushort DgroupCityTriggerKinds = 0x67EE;
    private const ushort DgroupWildTriggerKinds = 0x67FE;
    private const ushort DgroupQuestPersonLinkText = 0x6E04;
    private const ushort DgroupTextRoomOnlyHours = 0x7444;
    private const ushort DgroupTextRoomGone = 0x747A;
    private const ushort DgroupTextNoRoom = 0x74DF;
    private const ushort DgroupExhaustCollapseText = 0x7AE0;
    private const ushort DgroupExhaustDrownText = 0x7B2F;
    private const ushort DgroupExhaustFightText = 0x7B6A;
    private const ushort DgroupActionFailText = 0x7BFA;
    private const ushort DgroupActionSuccessText = 0x7C05;
    private const ushort DgroupCritMessage = 0x7C10;
    private const ushort DgroupDungeonPicIndices = 0x7C6C;
    private const ushort DgroupDungeonPicNames = 0x7C74;
    private const ushort DgroupDungeonTextName = 0x7CEE;
    private const ushort DgroupElementFlagMasks = 0x7D44;
    private const ushort DgroupErrorSilencedText = 0x7D77;
    private const ushort DgroupErrorLowSpText = 0x7D9D;
    private const ushort DgroupPromptTouchText = 0x7F35;
    private const ushort DgroupPromptAimText = 0x7F4A;
    private const ushort DgroupPromptAreaText = 0x7F62;
    private const ushort DgroupEndMovie0 = 0x803D;
    private const ushort DgroupEndMovie1 = 0x8046;
    private const ushort DgroupEndMovie2 = 0x805D;
    private const ushort DgroupEndMovie3 = 0x8067;
    private const ushort DgroupTextVisionDefaultMovie = 0x8085;
    private const ushort DgroupBrokenItemFormat = 0x827E;
    private const ushort DgroupSurrenderTemplate = 0x82E6;
    private const ushort DgroupMsgAttrDrained = 0x83B6;
    private const ushort DgroupCurseDiseasesTable = 0x83D5;
    private const ushort DgroupStealFailMsg = 0x8480;
    private const ushort DgroupInteriorFmt = 0x871C;
    private const ushort DgroupCryptSpawnTable = 0x8732;
    private const ushort DgroupInteriorPrefixTable = 0x876E;
    private const ushort DgroupMsgEmperorBusy = 0x8888;
    private const ushort DgroupMsgPalaceClosed = 0x88D0;
    private const ushort DgroupAheadSquareOffsets = 0xE38C;
    private const ushort DataWeaponListOffsets = 0x3C25;
    private const ushort DataShieldListOffsets = 0x3C71;
    private const ushort DataMinArmorKinds = 0x3CA4;
    private const ushort DataCorpseLootChances = 0x4EA5;
    private const ushort DataLockedSkillMessages = 0x5074;
    private const ushort DataLockedMagicMessage = 0x528B;

    /// <summary>Extracts <see cref="LevelSimCatalog"/> from <paramref name="image"/>.</summary>
    public LevelSimCatalog Extract(AcdImage image) => new(
        ExtractWorldGen(image),
        ExtractCombatAndAi(image),
        ExtractRestAndVision(image),
        ExtractDoors(image),
        ExtractLoot(image));

    private WorldGenCatalog ExtractWorldGen(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var wildLists = new WildWeightedBlockList[5];
        var cursor = DgroupWildBlockLists;

        for (var i = 0; i < wildLists.Length; i++)
        {
            var weight = image.ReadU16(dg, cursor);
            var listOff = image.ReadU16(dg, (ushort)(cursor + 2));
            var count = image.ReadU8(dg, listOff);
            wildLists[i] = new(weight, image.ReadBytes(dg, (ushort)(listOff + 1), count));
            cursor = (ushort)(cursor + 4);
        }

        var cityInfs = ReadFixedWidthStrings(image, dg, DgroupCityInfTable, 12, 8);
        var wildInfs = ReadFixedWidthStrings(image, dg, DgroupWildInfTable, 9, 8);
        var inhabitedCount = image.ReadU8(dg, DgroupWildBlockListCount);
        var inhabited = inhabitedCount > 0 ? image.ReadBytes(dg, DgroupWildBlockList, inhabitedCount) : [];
        var cryptSpawns = image.ReadBytes(dg, DgroupCryptSpawnTable, 60);
        return new(wildLists, cityInfs, wildInfs, ExtractDungeonAssets(image), inhabited, cryptSpawns);
    }

    private DungeonAssetCatalog ExtractDungeonAssets(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var picIndices = image.ReadBytes(dg, DgroupDungeonPicIndices, 8);
        var maxIdx = 7;

        for (var i = 0; i < picIndices.Length; i++)
        {
            if (picIndices[i] > maxIdx)
                maxIdx = picIndices[i];
        }

        return new(
            image.ReadCString(dg, DgroupDungeonInfoName),
            image.ReadCString(dg, DgroupMifExtension),
            image.ReadCString(dg, DgroupRandomMifName),
            image.ReadCString(dg, DgroupBlankMifName),
            image.ReadU16Array(dg, DgroupStairOffsets, 16),
            picIndices,
            image.ReadNullSeparatedStrings(dg, DgroupDungeonPicNames, maxIdx + 1),
            image.ReadCString(dg, DgroupDungeonTextName));
    }

    private CombatAndAiCatalog ExtractCombatAndAi(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var rawSpecial = image.ReadSlice(dg, DgroupSpecialAttackChances, 48);
        var special = new sbyte[48];

        for (var i = 0; i < special.Length; i++)
            special[i] = (sbyte)rawSpecial[i];

        var triggers = new CombatMessagesAndTriggers(
            image.ReadBytes(dg, DgroupCityTriggerKinds, 16),
            image.ReadBytes(dg, DgroupWildTriggerKinds, 16),
            image.ReadCString(dg, DgroupCritMessage),
            image.ReadCString(dg, DgroupBrokenItemFormat),
            image.ReadCString(dg, DgroupGoldFormat));

        return new(
            image.ReadCString(dg, DgroupGuardMurderSoundFile),
            image.ReadCString(dg, DgroupGuardCallSoundFile),
            image.ReadBytes(dg, DgroupNpcSpellList, 16),
            image.ReadCString(dg, DgroupSurrenderTemplate),
            image.ReadCString(dg, DgroupStealFailMsg),
            special,
            image.ReadI16Array(dg, DgroupAheadSquareOffsets, 8),
            triggers);
    }

    private RestAndVisionCatalog ExtractRestAndVision(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var rest = new RestMessagesCatalog(
            image.ReadCString(dg, DgroupTextEnemies),
            image.ReadCString(dg, DgroupTextEnemiesNear),
            image.ReadCString(dg, DgroupTextNotHere),
            image.ReadCString(dg, DgroupTextNoRoom),
            image.ReadCString(dg, DgroupTextRoomGone),
            image.ReadCString(dg, DgroupTextRoomOnlyHours),
            image.ReadCString(dg, DgroupTextRested),
            image.ReadCString(dg, DgroupTextDone));
        var exhaust = new ExhaustMessagesCatalog(
            image.ReadCString(dg, DgroupExhaustCollapseText),
            image.ReadCString(dg, DgroupExhaustDrownText),
            image.ReadCString(dg, DgroupExhaustFightText));
        var banners = new RestBannerFormats(
            image.ReadCString(dg, DgroupBannerHourLeft),
            image.ReadCString(dg, DgroupBannerHoursLeft),
            image.ReadCString(dg, DgroupBannerHourPassed),
            image.ReadCString(dg, DgroupBannerHoursPassed));
        var magic = new MagicMessagesCatalog(
            image.ReadCString(dg, DgroupErrorSilencedText),
            image.ReadCString(dg, DgroupErrorLowSpText),
            image.ReadCString(dg, DgroupPromptTouchText),
            image.ReadCString(dg, DgroupPromptAimText),
            image.ReadCString(dg, DgroupPromptAreaText),
            image.ReadCString(dg, DgroupMsgAttrDrained),
            image.ReadCString(dg, DgroupCharmUsedMsg),
            image.ReadCString(dg, DgroupGoldCharmMsgFmt));

        return new(
            rest,
            exhaust,
            banners,
            image.ReadCString(dg, DgroupTextVisionFirstMovie),
            image.ReadCString(dg, DgroupTextVisionDefaultMovie),
            image.ReadBytes(dg, DgroupElementFlagMasks, 5),
            image.ReadBytes(dg, DgroupCurseDiseasesTable, 14),
            magic);
    }

    private DoorAndLockCatalog ExtractDoors(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort ds = AcdImage.DataSegment;
        var lockMessages = new DoorLockMessages(
            image.ReadCString(dg, DgroupMsgEmperorBusy),
            image.ReadCString(dg, DgroupMsgPalaceClosed),
            image.ReadNullSeparatedStrings(ds, DataLockedSkillMessages, 13),
            image.ReadCString(ds, DataLockedMagicMessage));

        return new(
            image.ReadCString(dg, DgroupKeyFoundFmt),
            image.ReadCString(dg, DgroupKeyOpenDoorFmt),
            image.ReadCString(dg, DgroupPilferMsg),
            image.ReadCString(dg, DgroupActionFailText),
            image.ReadCString(dg, DgroupActionSuccessText),
            image.ReadCString(dg, DgroupInteriorFmt),
            image.ReadNullSeparatedStrings(dg, DgroupInteriorPrefixTable, 11),
            lockMessages);
    }

    private LootSimCatalog ExtractLoot(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort ds = AcdImage.DataSegment;
        var piles = new LootPileTables(
            image.ReadU16Array(dg, DgroupGoldByClimate, 3),
            image.ReadU16Array(dg, DgroupGoldRoutineTable, 6),
            image.ReadU16Array(dg, DgroupLevelRoutineTable, 6),
            image.ReadBytes(dg, DgroupPileChances, 24),
            image.ReadBytes(dg, DgroupPileFineFlags, 6),
            image.ReadBytes(dg, DgroupPileConditionShares, 3));
        var messages = new LootMessagesCatalog(
            image.ReadCString(dg, DgroupTooHeavyMsg),
            image.ReadCString(dg, DgroupCorpseEmptyFmt),
            image.ReadCString(dg, DgroupStaffPieceLabelFmt),
            image.ReadCString(dg, DgroupNothingHereMsg),
            image.ReadCString(dg, DgroupCorpseGoldFmt),
            image.ReadCString(dg, DgroupGoldSingleFmt),
            image.ReadCString(dg, DgroupGoldPluralFmt));
        var equip = new MonsterEquipRawTable(
            image.ReadU16Array(ds, DataWeaponListOffsets, 64),
            image.ReadU16Array(ds, DataShieldListOffsets, 64),
            image.ReadBytes(ds, DataMinArmorKinds, 64),
            image.ReadBytes(ds, 0, 0x10000));
        string[] endMovies =
        [
            image.ReadCString(dg, DgroupEndMovie0),
            image.ReadCString(dg, DgroupEndMovie1),
            image.ReadCString(dg, DgroupEndMovie2),
            image.ReadCString(dg, DgroupEndMovie3),
        ];

        return new(
            piles,
            messages,
            image.ReadBytes(ds, DataCorpseLootChances, 48 * 4),
            endMovies,
            image.ReadCString(dg, DgroupQuestPersonLinkText),
            equip,
            image.ReadNullSeparatedStrings(dg, DgroupStaffPieceLabelList, 9));
    }

    private static string[] ReadFixedWidthStrings(AcdImage image, ushort segment, ushort tableOffset, int count, int stride)
    {
        var result = new string[count];

        for (var i = 0; i < count; i++)
        {
            var slice = image.ReadSlice(segment, (ushort)(tableOffset + i * stride), stride);
            var len = slice.IndexOf((byte)0);
            var actual = len >= 0 ? slice[..len] : slice;
            result[i] = Encoding.Latin1.GetString(actual);
        }

        return result;
    }
}
