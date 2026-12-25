namespace ArenaRE;

/// <summary>Extracts typed World domain catalogs (clock, player, shops, text macros, quests, spellmaker).</summary>
public class ExeWorldDomainExtractor
{
    private const ushort DgroupConfirmPicName = 0x132F;
    private const ushort DgroupNotEnoughGoldMsg = 0x198C;
    private const ushort DgroupInventoryFullMsg = 0x19DE;
    private const ushort DgroupArtifactQuestNames = 0x1CE4;
    private const ushort DgroupDrinkNames = 0x2112;
    private const ushort DgroupDrinkPrices = 0x21E8;
    private const ushort DgroupRegenKindBonusTable = 0x21FD;
    private const ushort DgroupWeightWords = 0x2413;
    private const ushort DgroupWeightStrings = 0x2419;
    private const ushort LevelTierTableA = 0x47D2;
    private const ushort LevelTierTableB = 0x47EA;
    private const ushort LevelTierTableC = 0x4802;
    private const ushort DgroupPeriodEarlyMorning = 0x4E6D;
    private const ushort DgroupPeriodMorning = 0x4E7B;
    private const ushort DgroupPeriodNoon = 0x4E8A;
    private const ushort DgroupPeriodAfternoon = 0x4E8F;
    private const ushort DgroupPeriodEvening = 0x4EA0;
    private const ushort DgroupPeriodNight = 0x4EAF;
    private const ushort DgroupPeriodMidnight = 0x4EB8;
    private const ushort DgroupPotionGenericName = 0x5E30;
    private const ushort DgroupHaggleOfferPrompt = 0x65CA;
    private const ushort DgroupAmbushChanceTable = 0x681A;
    private const ushort DgroupDayExcludedCreatures = 0x681D;
    private const ushort DgroupQuestAmountsTable = 0x6CE2;
    private const ushort DgroupQuestSizesTable = 0x6CE8;
    private const ushort DgroupQuestGoalsTable = 0x6CF1;
    private const ushort DgroupQuestPayLevels = 0x6CFB;
    private const ushort DgroupQuestPayPerDay = 0x6CFF;
    private const ushort DgroupQuestRankTable = 0x6D0B;
    private const ushort DgroupPersonTemplates = 0x6D27;
    private const ushort DgroupExcludedStoreKinds = 0x6D67;
    private const ushort DgroupCompletionTextTable = 0x6D99;
    private const ushort DgroupOddsTableDefault = 0x6DA4;
    private const ushort DgroupOddsTableSize7 = 0x6DA7;
    private const ushort DgroupDailyStageTextOffsets = 0x6DAC;
    private const ushort DgroupAmbushRowTable = 0x6DB0;
    private const ushort DgroupNearbySquareDeltas = 0x6DF4;
    private const ushort DgroupTakeQuestItemFmt = 0x6E0A;
    private const ushort DgroupDrunkFactors = 0x7349;
    private const ushort DgroupCureNamesList = 0x7653;
    private const ushort DgroupCurePriceFactors = 0x76A3;
    private const ushort DgroupInformantDialogueFile = 0x7873;
    private const ushort DgroupQuestProvinceTable = 0x7883;
    private const ushort DgroupQuestPieceTable = 0x78C3;
    private const ushort DgroupEndgameHouseAsset = 0x807B;
    private const ushort DgroupAudienceVisionAsset = 0x8090;
    private const ushort DgroupCutsceneMusicAsset = 0x80B0;
    private const ushort DgroupMainQuestAlreadyMetMsg = 0x80C9;
    private const ushort DgroupMainQuestProvinces = 0x80EC;
    private const ushort DgroupMainQuestTowns = 0x80F4;
    private const ushort DgroupMainQuestDungeons = 0x81B9;
    private const ushort DgroupMainQuestBuildings = 0x8223;
    private const ushort DgroupMainQuestTemples = 0x822B;
    private const ushort DgroupAudienceMovieAsset = 0x884C;
    private const ushort DgroupAudienceNextTemplate = 0x88C5;
    private const ushort DgroupImperialRulerName = 0x8A0E;
    private const ushort DgroupSettlementKindNames = 0x8A1B;
    private const ushort DgroupDungeonConnector = 0x8A5B;
    private const ushort DgroupProvinceOathIds = 0x8A60;
    private const ushort DataQuestRelations = 0x4931;
    private const ushort DataQuestMessageItems = 0x4A3B;
    private const ushort DataQuestErrandItems = 0x4A58;
    private const ushort DataAmbushTableBase = 0x4C65;
    private const ushort DataDsSkipMarker = 0x7308;
    private const ushort DataDsFormat = 0x7388;
    private const ushort DataCityStatus = 0x73AC;
    private const ushort DataAdvTable = 0x73B6;
    private const ushort DataAdjTable = 0x73FF;
    private const ushort DataDesTable = 0x7453;
    private const ushort DataPreTable = 0x7499;
    private const ushort DataSufTable = 0x74E9;
    private const ushort DataPronounsSubject = 0x7545;
    private const ushort DataPronounsObject = 0x754F;
    private const ushort DataPronounsPossessive = 0x755A;
    private const ushort DataCompassDirections = 0x7566;
    private const ushort DataQuestTasks = 0x75A4;
    private const int AmbushTableBytes = 8 * 0x45 + 24;

    private static readonly ushort[] HaggleDialogueOffsets = [0x65EF, 0x65F9, 0x6605, 0x6610, 0x661C, 0x6629];

    /// <summary>Extracts <see cref="WorldDomainCatalog"/> from <paramref name="image"/>.</summary>
    public WorldDomainCatalog Extract(AcdImage image) => new(
        ExtractClockAndPlayer(image),
        ExtractShops(image),
        ExtractTextMacros(image),
        ExtractQuests(image),
        new ExeSpellmakerExtractor().Extract(image));

    private ClockAndPlayerCatalog ExtractClockAndPlayer(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort dt = AcdImage.DataSegment;
        string[] periods =
        [
            image.ReadCString(dg, DgroupPeriodMidnight),
            image.ReadCString(dg, DgroupPeriodNight),
            image.ReadCString(dg, DgroupPeriodEarlyMorning),
            image.ReadCString(dg, DgroupPeriodMorning),
            image.ReadCString(dg, DgroupPeriodNoon),
            image.ReadCString(dg, DgroupPeriodAfternoon),
            image.ReadCString(dg, DgroupPeriodEvening),
        ];
        var rawRegen = image.ReadSlice(dg, DgroupRegenKindBonusTable, 256);
        var regen = new sbyte[256];

        for (var i = 0; i < regen.Length; i++)
            regen[i] = (sbyte)rawRegen[i];

        var weightWords = image.ReadU16Array(dg, DgroupWeightWords, 3);
        var weightStrings = image.ReadNullSeparatedStrings(dg, DgroupWeightStrings, 3);
        var levelTiers = new LevelTierTables(
            image.ReadBytes(dt, LevelTierTableA, 24),
            image.ReadBytes(dt, LevelTierTableB, 24),
            image.ReadBytes(dt, LevelTierTableC, 24),
            image.ReadBytes(dg, LevelTierTableA, 24),
            image.ReadBytes(dg, LevelTierTableB, 24),
            image.ReadBytes(dg, LevelTierTableC, 24));
        return new(periods, regen, weightWords, weightStrings, image.ReadCString(dg, DgroupPotionGenericName), levelTiers);
    }

    private ShopDomainCatalog ExtractShops(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var haggleFiles = new string[HaggleDialogueOffsets.Length];

        for (var i = 0; i < HaggleDialogueOffsets.Length; i++)
            haggleFiles[i] = image.ReadCString(dg, HaggleDialogueOffsets[i]);

        return new(
            image.ReadCString(dg, DgroupNotEnoughGoldMsg),
            image.ReadCString(dg, DgroupHaggleOfferPrompt),
            haggleFiles,
            image.ReadNullSeparatedStrings(dg, DgroupDrinkNames, 16),
            image.ReadBytes(dg, DgroupDrinkPrices, 16),
            image.ReadBytes(dg, DgroupDrunkFactors, 8),
            image.ReadNullSeparatedStrings(dg, DgroupCureNamesList, 3),
            image.ReadBytes(dg, DgroupCurePriceFactors, 3));
    }

    private TextMacroCatalog ExtractTextMacros(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort dt = AcdImage.DataSegment;
        var words = new MacroWordTables(
            image.ReadCString(dt, DataDsFormat),
            Encoding.ASCII.GetString(image.ReadSlice(dt, DataDsSkipMarker, 4)),
            image.ReadNullSeparatedStrings(dt, DataCityStatus, 2),
            ReadQuestWordTable(image, DataAdvTable),
            ReadQuestWordTable(image, DataAdjTable),
            ReadQuestWordTable(image, DataDesTable),
            ReadQuestWordTable(image, DataPreTable),
            ReadQuestWordTable(image, DataSufTable));
        var pronouns = new MacroPronounTables(
            image.ReadNullSeparatedStrings(dt, DataPronounsSubject, 3),
            image.ReadNullSeparatedStrings(dt, DataPronounsObject, 3),
            image.ReadNullSeparatedStrings(dt, DataPronounsPossessive, 3),
            image.ReadNullSeparatedStrings(dt, DataCompassDirections, 8),
            image.ReadNullSeparatedStrings(dg, DgroupSettlementKindNames, 4),
            image.ReadCString(dg, DgroupDungeonConnector));
        var quests = new MacroQuestTables(
            image.ReadNullSeparatedStrings(dt, DataQuestTasks, 8),
            image.ReadNullSeparatedStrings(dt, DataQuestRelations, 24),
            image.ReadNullSeparatedStrings(dt, DataQuestMessageItems, 5),
            image.ReadNullSeparatedStrings(dt, DataQuestErrandItems, 40),
            image.ReadNullSeparatedStrings(dg, DgroupArtifactQuestNames, 16),
            image.ReadBytes(dg, DgroupMainQuestProvinces, 8),
            image.ReadNullSeparatedStrings(dg, DgroupMainQuestTowns, 8),
            image.ReadNullSeparatedStrings(dg, DgroupMainQuestDungeons, 8));
        var ruler = image.ReadCString(dg, DgroupImperialRulerName);
        var oaths = image.ReadU16Array(dg, DgroupProvinceOathIds, 8);
        return new(words, pronouns, quests, ruler, oaths);
    }

    private QuestCatalog ExtractQuests(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort dt = AcdImage.DataSegment;
        var rolls = new QuestRollTables(
            image.ReadBytes(dg, DgroupAmbushChanceTable, 3),
            ReadNullTerminatedBytes(image, dg, DgroupDayExcludedCreatures, 32),
            ReadNullTerminatedBytes(image, dg, DgroupQuestAmountsTable, 16),
            ReadNullTerminatedBytes(image, dg, DgroupQuestSizesTable, 16),
            image.ReadBytes(dg, DgroupQuestGoalsTable, 10),
            image.ReadBytes(dg, DgroupQuestPayLevels, 4),
            image.ReadBytes(dg, DgroupQuestPayPerDay, 12),
            image.ReadBytes(dg, DgroupQuestRankTable, 28));
        var misc = new QuestMiscTables(
            image.ReadBytes(dg, DgroupExcludedStoreKinds, 7),
            image.ReadBytes(dg, DgroupCompletionTextTable, 11),
            image.ReadBytes(dg, DgroupOddsTableDefault, 3),
            image.ReadBytes(dg, DgroupOddsTableSize7, 5),
            image.ReadBytes(dg, DgroupDailyStageTextOffsets, 4),
            image.ReadBytes(dg, DgroupAmbushRowTable, 26),
            image.ReadU16Array(dg, DgroupNearbySquareDeltas, 8),
            image.ReadBytes(dt, DataAmbushTableBase, AmbushTableBytes));
        var main = new QuestMainTables(
            image.ReadBytes(dg, DgroupQuestProvinceTable, 16),
            image.ReadBytes(dg, DgroupQuestPieceTable, 16),
            image.ReadBytes(dg, DgroupMainQuestProvinces, 8),
            image.ReadBytes(dg, DgroupMainQuestBuildings, 8),
            image.ReadNullSeparatedStrings(dg, DgroupMainQuestTowns, 8),
            image.ReadNullSeparatedStrings(dg, DgroupMainQuestTemples, 8),
            image.ReadNullSeparatedStrings(dg, DgroupPersonTemplates, 3));
        var endgame = new QuestEndgameAssets(
            image.ReadCString(dg, DgroupEndgameHouseAsset),
            image.ReadCString(dg, DgroupAudienceVisionAsset),
            image.ReadCString(dg, DgroupCutsceneMusicAsset),
            image.ReadCString(dg, DgroupAudienceMovieAsset),
            image.ReadCString(dg, DgroupAudienceNextTemplate));
        var assets = new QuestAssetsAndMessages(
            image.ReadBytes(dt, DataDsSkipMarker, 4),
            image.ReadCString(dg, DgroupTakeQuestItemFmt),
            image.ReadCString(dg, DgroupInformantDialogueFile),
            image.ReadCString(dg, DgroupMainQuestAlreadyMetMsg),
            image.ReadCString(dg, DgroupInventoryFullMsg),
            image.ReadCString(dg, DgroupNotEnoughGoldMsg),
            image.ReadCString(dg, DgroupConfirmPicName),
            endgame);
        return new(rolls, misc, main, assets);
    }

    private QuestWordTable ReadQuestWordTable(AcdImage image, ushort dataOffset)
    {
        const ushort dt = AcdImage.DataSegment;
        var first = image.ReadU8(dt, dataOffset);
        var second = image.ReadU8(dt, (ushort)(dataOffset + 1));
        var words = image.ReadNullSeparatedStrings(dt, (ushort)(dataOffset + 2), first + 2 * second);
        return new(first, second, words);
    }

    private byte[] ReadNullTerminatedBytes(AcdImage image, ushort segment, ushort offset, int maxLen)
    {
        var list = new List<byte>(maxLen);

        for (var i = 0; i < maxLen; i++)
        {
            var b = image.ReadU8(segment, (ushort)(offset + i));
            list.Add(b);

            if (b == 0)
                break;
        }

        return [.. list];
    }
}
