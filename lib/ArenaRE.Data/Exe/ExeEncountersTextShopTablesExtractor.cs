namespace ArenaRE;

/// <summary>Extracts static <see cref="EncounterTables"/>, <see cref="TextTables"/>, and <see cref="ShopTables"/>.</summary>
internal class ExeEncountersTextShopTablesExtractor
{
    private const ushort DataTavernPrefixes = 0x3CB6;
    private const ushort DataTavernPlainSuffixes = 0x3D5D;
    private const ushort DataTavernWalledSuffixes = 0x3DF7;
    private const ushort DataTemplePrefixes = 0x3E81;
    private const ushort DataTempleSuffixes0 = 0x3EAC;
    private const ushort DataTempleSuffixes1 = 0x3EE9;
    private const ushort DataTempleSuffixes2 = 0x3F28;
    private const ushort DataStorePrefixes = 0x3F71;
    private const ushort DataStoreSuffixes = 0x403E;
    private const ushort DataEncounterLevelMatrix = 0x40B8;
    private const ushort DataEncounterEntries = 0x455E;
    private const ushort DataCreatureNames = 0x465D;
    private const ushort DataCorpseLootChances = 0x4EA5;
    private const ushort DataNpcClassChances = 0x6157;
    private const ushort DataPlaceKind6Default = 0x72F0;
    private const ushort DataPlaceKind7Literal = 0x72FB;
    private const ushort DataPlaceKind7Label = 0x7301;
    private const ushort DataPlaceKind6AltNames = 0x730F;
    private const ushort DataPlaceKindNames = 0x7615;

    private const ushort DgroupDaytimeTemplateLetters = 0x1C5E;
    private const ushort DgroupTrinketSubKindSteps = 0x1DEB;
    private const ushort DgroupTrinketSubKindMinLevels = 0x1DEF;
    private const ushort DgroupTrinketBasePrices = 0x1DF3;
    private const ushort DgroupTrinketValueRanges = 0x1DFB;
    private const ushort DgroupTrinketVar0Spells = 0x1ECE;
    private const ushort DgroupTrinketVar0MinLevels = 0x1EDD;
    private const ushort DgroupTrinketVar0UnitPrices = 0x1EEC;
    private const ushort DgroupTrinketVar1Spells = 0x1F7B;
    private const ushort DgroupTrinketVar1MinLevels = 0x1F84;
    private const ushort DgroupTrinketVar1UnitPrices = 0x1F8D;
    private const ushort DgroupTrinketVar2Spells = 0x2008;
    private const ushort DgroupTrinketVar2MinLevels = 0x2010;
    private const ushort DgroupTrinketVar2UnitPrices = 0x2018;
    private const ushort DgroupKind1SubKindSteps = 0x2042;
    private const ushort DgroupKind1SubKindMinLevels = 0x2046;
    private const ushort DgroupKind1SubKindPrices = 0x204A;
    private const ushort DgroupKind1MinLevels = 0x20B3;
    private const ushort DgroupKind1TypePrices = 0x20BB;
    private const ushort DgroupKind1Spells = 0x20CB;
    private const ushort DgroupKind2GradeSteps = 0x20D3;
    private const ushort DgroupKind2GradePrices = 0x20D8;
    private const ushort DgroupInnRoomNames = 0x2892;
    private const ushort DgroupInnRoomPrices = 0x28C3;
    private const ushort DgroupRulerTitlesMale = 0x33CB;
    private const ushort DgroupRulerTitlesFemale = 0x33F5;
    private const ushort DgroupNamesDatFilename = 0x3978;
    private const ushort DgroupNpcNameSkipCounts = 0x3985;
    private const ushort DgroupNpcNameTitleSuffix = 0x398D;
    private const ushort DgroupNpcLevelChances = 0x419A;
    private const ushort DgroupNpcXpMultipliers = 0x419D;
    private const ushort DgroupShopLevelSteps = 0x4B72;
    private const ushort DgroupShopLevelRangesCity0 = 0x4B76;
    private const ushort DgroupShopLevelRangesCity1 = 0x4B7E;
    private const ushort DgroupShopLevelRangesOther = 0x4B86;
    private const ushort DgroupLootConditionSteps = 0x4F07;
    private const ushort DgroupLootConditionPct = 0x4F0A;
    private const ushort DgroupCreatureGoldChances = 0x4F0D;
    private const ushort DgroupNpcBaseArmorPieces = 0x4F10;
    private const ushort DgroupNpcBonusArmorPieces = 0x4F14;
    private const ushort DgroupMonthOrderTable = 0x5204;
    private const ushort DgroupSeasonRegionTable = 0x5210;
    private const ushort DgroupNpcArmorQualityClasses = 0x5D78;
    private const ushort DgroupEncounterChances = 0x6810;
    private const ushort DgroupNightTemplateLetters = 0x6E8B;

    private const int ClassCount = 18;
    private const int RaceCount = 8;
    private const int MonsterCount = 24;

    internal EncounterTables ExtractEncounterTables(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort ds = AcdImage.DataSegment;
        const int matrixBytes = EncounterTables.MatrixRows * EncounterTables.MatrixCols;
        const int entryCount = EncounterTables.MatrixCols;
        return new()
        {
            EncounterLevelMatrix = image.ReadBytes(ds, DataEncounterLevelMatrix, matrixBytes),
            EncounterTable = image.ReadBytes(ds, DataEncounterEntries, entryCount * 3),
            EncounterEntries = ReadEncounterEntries(image, DataEncounterEntries, entryCount),
            EncounterChances = image.ReadBytes(dg, DgroupEncounterChances, 9),
            NpcClassChances = image.ReadBytes(ds, DataNpcClassChances, ClassCount),
            NpcLevelChances = image.ReadBytes(dg, DgroupNpcLevelChances, 3),
            NpcXpMultipliers = image.ReadBytes(dg, DgroupNpcXpMultipliers, 3),
            CorpseLootChances = image.ReadBytes(ds, DataCorpseLootChances, MonsterCount * 4),
            LootConditionSteps = image.ReadBytes(dg, DgroupLootConditionSteps, 3),
            LootConditionPct = image.ReadBytes(dg, DgroupLootConditionPct, 3),
            CreatureGoldChances = image.ReadBytes(dg, DgroupCreatureGoldChances, 3),
            NpcBaseArmorPieces = image.ReadBytes(dg, DgroupNpcBaseArmorPieces, 4),
            NpcBonusArmorPieces = image.ReadBytes(dg, DgroupNpcBonusArmorPieces, 3),
            NpcArmorQualityClasses = image.ReadBytes(dg, DgroupNpcArmorQualityClasses, 4),
        };
    }

    internal TextTables ExtractTextTables(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort ds = AcdImage.DataSegment;
        return new()
        {
            RulerTitlesMale = image.ReadNullSeparatedStrings(dg, DgroupRulerTitlesMale, 7),
            RulerTitlesFemale = image.ReadNullSeparatedStrings(dg, DgroupRulerTitlesFemale, 7),
            CreatureNames = image.ReadNullSeparatedStrings(ds, DataCreatureNames, 43),
            TavernPrefixes = image.ReadNullSeparatedStrings(ds, DataTavernPrefixes, 23),
            TavernPlainSuffixes = image.ReadNullSeparatedStrings(ds, DataTavernPlainSuffixes, 23),
            TavernWalledSuffixes = image.ReadNullSeparatedStrings(ds, DataTavernWalledSuffixes, 23),
            TemplePrefixes = image.ReadNullSeparatedStrings(ds, DataTemplePrefixes, 3),
            TempleSuffixes =
            [
                image.ReadNullSeparatedStrings(ds, DataTempleSuffixes0, 5),
                image.ReadNullSeparatedStrings(ds, DataTempleSuffixes1, 9),
                image.ReadNullSeparatedStrings(ds, DataTempleSuffixes2, 10),
            ],
            StorePrefixes = image.ReadNullSeparatedStrings(ds, DataStorePrefixes, 20),
            StoreSuffixes = image.ReadNullSeparatedStrings(ds, DataStoreSuffixes, 10),
            PlaceKindNames = image.ReadNullSeparatedStrings(ds, DataPlaceKindNames, 7),
            PlaceKind6Default = image.ReadCString(ds, DataPlaceKind6Default),
            PlaceKind7Literal = image.ReadCString(ds, DataPlaceKind7Literal),
            PlaceKind7Label = image.ReadCString(ds, DataPlaceKind7Label),
            PlaceKind6AltNames = image.ReadNullSeparatedStrings(ds, DataPlaceKind6AltNames, 16),
            NpcNameSkipCounts = image.ReadBytes(dg, DgroupNpcNameSkipCounts, RaceCount),
            NpcNameTitleSuffix = image.ReadCString(dg, DgroupNpcNameTitleSuffix),
            NamesDatFilename = image.ReadCString(dg, DgroupNamesDatFilename),
            DaytimeTemplateLetters = image.ReadBytes(dg, DgroupDaytimeTemplateLetters, 32),
            NightTemplateLetters = image.ReadBytes(dg, DgroupNightTemplateLetters, 4),
            MonthOrderTable = image.ReadBytes(dg, DgroupMonthOrderTable, 12),
            SeasonRegionTable = image.ReadBytes(dg, DgroupSeasonRegionTable, 4),
        };
    }

    internal ShopTables ExtractShopTables(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        return new()
        {
            ShopLevelSteps = image.ReadBytes(dg, DgroupShopLevelSteps, 4),
            ShopLevelRangesCity0 = image.ReadBytes(dg, DgroupShopLevelRangesCity0, 8),
            ShopLevelRangesCity1 = image.ReadBytes(dg, DgroupShopLevelRangesCity1, 8),
            ShopLevelRangesOther = image.ReadBytes(dg, DgroupShopLevelRangesOther, 8),
            TrinketSubKindSteps = image.ReadBytes(dg, DgroupTrinketSubKindSteps, 4),
            TrinketSubKindMinLevels = image.ReadBytes(dg, DgroupTrinketSubKindMinLevels, 4),
            TrinketBasePrices = image.ReadU16Array(dg, DgroupTrinketBasePrices, 4),
            TrinketValueRanges = image.ReadBytes(dg, DgroupTrinketValueRanges, 8),
            TrinketVar0Spells = image.ReadBytes(dg, DgroupTrinketVar0Spells, 15),
            TrinketVar0MinLevels = image.ReadBytes(dg, DgroupTrinketVar0MinLevels, 15),
            TrinketVar0UnitPrices = image.ReadU16Array(dg, DgroupTrinketVar0UnitPrices, 15),
            TrinketVar1Spells = image.ReadBytes(dg, DgroupTrinketVar1Spells, 9),
            TrinketVar1MinLevels = image.ReadBytes(dg, DgroupTrinketVar1MinLevels, 9),
            TrinketVar1UnitPrices = image.ReadU16Array(dg, DgroupTrinketVar1UnitPrices, 9),
            TrinketVar2Spells = image.ReadBytes(dg, DgroupTrinketVar2Spells, 8),
            TrinketVar2MinLevels = image.ReadBytes(dg, DgroupTrinketVar2MinLevels, 8),
            TrinketVar2UnitPrices = image.ReadU16Array(dg, DgroupTrinketVar2UnitPrices, 8),
            Kind1SubKindSteps = image.ReadBytes(dg, DgroupKind1SubKindSteps, 4),
            Kind1SubKindMinLevels = image.ReadBytes(dg, DgroupKind1SubKindMinLevels, 4),
            Kind1SubKindPrices = image.ReadU16Array(dg, DgroupKind1SubKindPrices, 4),
            Kind1MinLevels = image.ReadBytes(dg, DgroupKind1MinLevels, 8),
            Kind1TypePrices = image.ReadU16Array(dg, DgroupKind1TypePrices, 8),
            Kind1Spells = image.ReadBytes(dg, DgroupKind1Spells, 8),
            Kind2GradeSteps = image.ReadBytes(dg, DgroupKind2GradeSteps, 5),
            Kind2GradePrices = image.ReadU16Array(dg, DgroupKind2GradePrices, 5),
            InnRoomNames = image.ReadNullSeparatedStrings(dg, DgroupInnRoomNames, 5),
            InnRoomPrices = image.ReadU16Array(dg, DgroupInnRoomPrices, 5),
        };
    }

    private static EncounterEntry[] ReadEncounterEntries(AcdImage image, ushort off, int count)
    {
        const ushort ds = AcdImage.DataSegment;
        var result = new EncounterEntry[count];

        for (var i = 0; i < count; i++)
        {
            var entryOff = (ushort)(off + i * 3);
            result[i] = new(image.ReadU8(ds, entryOff), image.ReadU8(ds, (ushort)(entryOff + 1)), image.ReadU8(ds, (ushort)(entryOff + 2)));
        }

        return result;
    }
}
