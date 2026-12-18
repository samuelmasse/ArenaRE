namespace ArenaRE;

/// <summary>Extracts static <see cref="ItemTables"/> and <see cref="WorldTables"/> from ACD.EXE.</summary>
internal class ExeItemsWorldTablesExtractor
{
    private const ushort DgroupTerrainPaletteBytes = 0x1920;
    private const ushort DgroupRingAccessoryNames = 0x1DD1;
    private const ushort DgroupRingSuffixes0 = 0x1E03;
    private const ushort DgroupRingSuffixes1 = 0x1F0A;
    private const ushort DgroupRingSuffixes2 = 0x1F9F;
    private const ushort DgroupBraceletAccessoryNames = 0x2028;
    private const ushort DgroupAttributeSuffixes = 0x2052;
    private const ushort DgroupWeaponNames = 0x2204;
    private const ushort DgroupWeaponHands = 0x229E;
    private const ushort DgroupWeaponConditions = 0x22B0;
    private const ushort DgroupWeaponPrices = 0x22D4;
    private const ushort DgroupWeaponMinLevels = 0x22E6;
    private const ushort DgroupQualitySteps = 0x22F8;
    private const ushort DgroupWeaponDamages = 0x22FB;
    private const ushort DgroupWeaponSuffixes = 0x231F;
    private const ushort DgroupWeaponEnchantSpells = 0x23DB;
    private const ushort DgroupWeaponEnchantMinLevels = 0x23E9;
    private const ushort DgroupWeaponEnchantPrices = 0x23F7;
    private const ushort DgroupArmorPartNames = 0x2424;
    private const ushort DgroupArmorBodyPartNames = 0x2491;
    private const ushort DgroupArmorLeatherPrices = 0x24DE;
    private const ushort DgroupArmorChainPrices = 0x24E9;
    private const ushort DgroupArmorPlatePrices = 0x24F4;
    private const ushort DgroupArmorLeatherConditions = 0x24FF;
    private const ushort DgroupArmorChainConditions = 0x2515;
    private const ushort DgroupArmorPlateConditions = 0x252B;
    private const ushort DgroupArmorMagicMinLevels = 0x2541;
    private const ushort DgroupArmorSuffixes = 0x254D;
    private const ushort DgroupArmorEnchantSpells = 0x2607;
    private const ushort DgroupArmorEnchantMinLevels = 0x2615;
    private const ushort DgroupArmorEnchantPrices = 0x2623;
    private const ushort DgroupMaterialNames = 0x263F;
    private const ushort DgroupMaterialBonuses = 0x2678;
    private const ushort DgroupMaterialSteps = 0x2680;
    private const ushort DgroupArmorPlateMinLevels = 0x2725;
    private const ushort DgroupArmorChainMinLevels = 0x27C7;
    private const ushort DgroupArmorLeatherMinLevels = 0x2877;
    private const ushort DgroupMaterialPrices = 0x2882;
    private const ushort DgroupPotionNames = 0x28CD;
    private const ushort DgroupPotionPrices = 0x2A20;
    private const ushort DgroupClassLockpickDivisors = 0x2A3E;
    private const ushort DgroupAttributeNames = 0x2B00;
    private const ushort DgroupHolidayNames = 0x3261;
    private const ushort DgroupHolidayShopData = 0x3353;
    private const ushort DgroupKeyNames = 0x342B;
    private const ushort DgroupTerrainBaseSpeeds = 0x349A;
    private const ushort DgroupTerrainWeatherPct = 0x34EE;
    private const ushort DgroupWeatherSeasonGroups = 0x3526;
    private const ushort DgroupRegionClimates = 0x3532;
    private const ushort DgroupWeatherSeasonTables = 0x3556;
    private const ushort DgroupArtifactNames = 0x35F0;
    private const ushort DgroupMagicBaseTypes = 0x36DD;
    private const ushort DgroupArtifactMaterials = 0x36ED;
    private const ushort DgroupCityBlockVariationCounts = 0x36FE;
    private const ushort DgroupCityBlockCodes = 0x3723;
    private const ushort DgroupCityBlockFillTable = 0x3731;
    private const ushort DgroupPlainCityTemplateIds = 0x47E2;
    private const ushort DgroupCityTemplateFormats = 0x481C;
    private const ushort DgroupTownWalledStarts = 0x488F;
    private const ushort DgroupTownPlainStarts = 0x4899;
    private const ushort DgroupVillageWalledStarts = 0x489D;
    private const ushort DgroupVillagePlainStarts = 0x48A7;
    private const ushort DgroupCityWalledStarts = 0x48AB;
    private const ushort DgroupCityPlainStarts = 0x48B5;
    private const ushort DgroupImperialTemplateName = 0x48BB;
    private const ushort DgroupReservedCityBlockLists = 0x48C8;
    private const ushort DgroupRingBonusTable = 0x4AFE;
    private const ushort DgroupArmorNameLists = 0x5D7C;
    private const ushort DgroupConditionSteps = 0x5DEA;
    private const ushort DgroupConditionNames = 0x5DF1;
    private const ushort DgroupArtifactAccessoryRatings = 0x7870;
    private const ushort DgroupArtifactBonusTable = 0x78B3;
    private const ushort DgroupQuestPieceTable = 0x78C3;
    private const ushort DgroupAccessoryCastLevels = 0x7F81;
    private const ushort DgroupShieldRatings = 0x86FD;

    private const int ClassCount = 18;
    private const int WeaponCount = 18;
    private const int ArmorPartCount = 11;
    private const int EnchantCount = 14;
    private const int MaterialCount = 8;
    private const int PotionCount = 15;
    private const int ArtifactCount = 16;

    internal ItemTables ExtractItemTables(AcdImage image)
    {
        var accAndArt = ExtractAccessoriesAndArtifacts(image);
        return PopulateEquipmentTables(image, accAndArt);
    }

    internal WorldTables ExtractWorldTables(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var townWalled = ExeReadHelpers.ReadBytePairsAsVec2i(image, dg, DgroupTownWalledStarts, 5);
        var townPlain = ExeReadHelpers.ReadBytePairsAsVec2i(image, dg, DgroupTownPlainStarts, 2);
        var villageWalled = ExeReadHelpers.ReadBytePairsAsVec2i(image, dg, DgroupVillageWalledStarts, 5);
        var villagePlain = ExeReadHelpers.ReadBytePairsAsVec2i(image, dg, DgroupVillagePlainStarts, 2);
        var cityWalled = ExeReadHelpers.ReadBytePairsAsVec2i(image, dg, DgroupCityWalledStarts, 5);
        var cityPlain = ExeReadHelpers.ReadBytePairsAsVec2i(image, dg, DgroupCityPlainStarts, 3);
        Vec2i[] allStarts = [.. townWalled, .. townPlain, .. villageWalled, .. villagePlain, .. cityWalled, .. cityPlain];

        return new()
        {
            PlainCityTemplateIds = image.ReadBytes(dg, DgroupPlainCityTemplateIds, 58),
            ReservedCityBlockLists = ExeReadHelpers.ReadNullTerminatedByteLists(image, dg, DgroupReservedCityBlockLists, 8),
            CityFieldStartPositions = allStarts,
            TownWalledStartPositions = townWalled,
            TownPlainStartPositions = townPlain,
            VillageWalledStartPositions = villageWalled,
            VillagePlainStartPositions = villagePlain,
            CityWalledStartPositions = cityWalled,
            CityPlainStartPositions = cityPlain,
            CityTemplateFormats = image.ReadNullSeparatedStrings(dg, DgroupCityTemplateFormats, 6),
            ImperialTemplateName = image.ReadCString(dg, DgroupImperialTemplateName),
            RegionClimates = image.ReadBytes(dg, DgroupRegionClimates, 36),
            WeatherSeasonGroups = image.ReadBytes(dg, DgroupWeatherSeasonGroups, 12),
            WeatherSeasonTables = ExeReadHelpers.ReadNearPtrFixedByteTables(image, dg, DgroupWeatherSeasonTables, 7, 20),
            HolidayShopData = image.ReadBytes(dg, DgroupHolidayShopData, WorldTables.HolidayCount * WorldTables.HolidayEntryBytes),
            HolidayNames = image.ReadNullSeparatedStrings(dg, DgroupHolidayNames, WorldTables.HolidayCount),
            TerrainBaseSpeeds = image.ReadBytes(dg, DgroupTerrainBaseSpeeds, WorldTables.TerrainClassCount * 12),
            TerrainWeatherPct = ExeReadHelpers.ReadByteGrid(
                image,
                dg,
                DgroupTerrainWeatherPct,
                WorldTables.TerrainClassCount,
                WorldTables.WeatherStateCount),
            TerrainPaletteBytes = image.ReadBytes(dg, DgroupTerrainPaletteBytes, WorldTables.TerrainClassCount),
            CityBlockVariationCounts = image.ReadU16Array(dg, DgroupCityBlockVariationCounts, 7),
            CityBlockCodes = ExeReadHelpers.ReadFixedAsciiStrings(image, dg, DgroupCityBlockCodes, 7, 2),
            CityBlockFillTable = ReadCityBlockFillTable(image, DgroupCityBlockFillTable, 5),
        };
    }

    private static ItemTables ExtractAccessoriesAndArtifacts(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var ringNames = image.ReadNullSeparatedStrings(dg, DgroupRingAccessoryNames, 4);
        var braceletNames = image.ReadNullSeparatedStrings(dg, DgroupBraceletAccessoryNames, 4);
        string[] accessoryNames = [.. ringNames, .. braceletNames];

        return default(ItemTables) with
        {
            KeyNames = image.ReadNullSeparatedStrings(dg, DgroupKeyNames, 12),
            ConditionSteps = image.ReadBytes(dg, DgroupConditionSteps, 7),
            ConditionNames = image.ReadNullSeparatedStrings(dg, DgroupConditionNames, 8),
            AccessoryNames = accessoryNames,
            RingAccessoryNames = ringNames,
            BraceletAccessoryNames = braceletNames,
            AccessoryCastLevels = image.ReadBytes(dg, DgroupAccessoryCastLevels, 4),
            RingBonusTable = image.ReadBytes(dg, DgroupRingBonusTable, 4),
            ArtifactAccessoryRatings = image.ReadBytes(dg, DgroupArtifactAccessoryRatings, 3),
            MagicBaseTypes = image.ReadBytes(dg, DgroupMagicBaseTypes, ArtifactCount),
            ArtifactMaterials = image.ReadBytes(dg, DgroupArtifactMaterials, 9),
            ArtifactNames = image.ReadNullSeparatedStrings(dg, DgroupArtifactNames, ArtifactCount),
            ArtifactBonusTable = image.ReadBytes(dg, DgroupArtifactBonusTable, ArtifactCount),
            QuestPieceTable = image.ReadBytes(dg, DgroupQuestPieceTable, ArtifactCount),
            ClassLockpickDivisors = image.ReadBytes(dg, DgroupClassLockpickDivisors, ClassCount),
        };
    }

    private static ItemTables PopulateEquipmentTables(AcdImage image, ItemTables seed)
    {
        var withWeapons = PopulateWeaponAndMaterialTables(image, seed);
        return PopulateArmorTables(image, withWeapons);
    }

    private static ItemTables PopulateWeaponAndMaterialTables(AcdImage image, ItemTables seed)
    {
        const ushort dg = AcdImage.DgroupSegment;
        return seed with
        {
            WeaponNames = image.ReadNullSeparatedStrings(dg, DgroupWeaponNames, WeaponCount),
            WeaponHands = image.ReadBytes(dg, DgroupWeaponHands, WeaponCount),
            WeaponConditions = image.ReadU16Array(dg, DgroupWeaponConditions, WeaponCount),
            WeaponPrices = image.ReadBytes(dg, DgroupWeaponPrices, WeaponCount),
            WeaponMinLevels = image.ReadBytes(dg, DgroupWeaponMinLevels, WeaponCount),
            QualitySteps = image.ReadBytes(dg, DgroupQualitySteps, 3),
            WeaponDamages = image.ReadBytes(dg, DgroupWeaponDamages, WeaponCount * 2),
            WeaponSuffixes = image.ReadNullSeparatedStrings(dg, DgroupWeaponSuffixes, EnchantCount),
            WeaponEnchantSpells = image.ReadBytes(dg, DgroupWeaponEnchantSpells, EnchantCount),
            WeaponEnchantMinLevels = image.ReadBytes(dg, DgroupWeaponEnchantMinLevels, EnchantCount),
            WeaponEnchantPrices = image.ReadU16Array(dg, DgroupWeaponEnchantPrices, EnchantCount),
            MaterialNames = image.ReadNullSeparatedStrings(dg, DgroupMaterialNames, MaterialCount),
            MaterialBonuses = ExeReadHelpers.ReadSBytes(image, dg, DgroupMaterialBonuses, MaterialCount),
            MaterialSteps = image.ReadBytes(dg, DgroupMaterialSteps, MaterialCount),
            MaterialPrices = image.ReadU16Array(dg, DgroupMaterialPrices, MaterialCount),
            ShieldRatings = image.ReadBytes(dg, DgroupShieldRatings, 4),
            PotionNames = image.ReadNullSeparatedStrings(dg, DgroupPotionNames, PotionCount),
            PotionPrices = image.ReadU16Array(dg, DgroupPotionPrices, PotionCount),
            AttributeNames = image.ReadNullSeparatedStrings(dg, DgroupAttributeNames, 8),
            AttributeSuffixes = image.ReadNullSeparatedStrings(dg, DgroupAttributeSuffixes, 8),
            RingSuffixes0 = image.ReadNullSeparatedStrings(dg, DgroupRingSuffixes0, 15),
            RingSuffixes1 = image.ReadNullSeparatedStrings(dg, DgroupRingSuffixes1, 9),
            RingSuffixes2 = image.ReadNullSeparatedStrings(dg, DgroupRingSuffixes2, 8),
        };
    }

    private static ItemTables PopulateArmorTables(AcdImage image, ItemTables seed)
    {
        const ushort dg = AcdImage.DgroupSegment;
        return seed with
        {
            ArmorNameLists = ExeReadHelpers.ReadNearPtrNullSeparatedStringLists(image, dg, DgroupArmorNameLists, 3, ArmorPartCount),
            ArmorPartNames = image.ReadNullSeparatedStrings(dg, DgroupArmorPartNames, ArmorPartCount),
            ArmorBodyPartNames = image.ReadNullSeparatedStrings(dg, DgroupArmorBodyPartNames, ArmorPartCount),
            ArmorLeatherPrices = image.ReadBytes(dg, DgroupArmorLeatherPrices, ArmorPartCount),
            ArmorChainPrices = image.ReadBytes(dg, DgroupArmorChainPrices, ArmorPartCount),
            ArmorPlatePrices = image.ReadBytes(dg, DgroupArmorPlatePrices, ArmorPartCount),
            ArmorLeatherConditions = image.ReadU16Array(dg, DgroupArmorLeatherConditions, ArmorPartCount),
            ArmorChainConditions = image.ReadU16Array(dg, DgroupArmorChainConditions, ArmorPartCount),
            ArmorPlateConditions = image.ReadU16Array(dg, DgroupArmorPlateConditions, ArmorPartCount),
            ArmorMagicMinLevels = image.ReadBytes(dg, DgroupArmorMagicMinLevels, ArmorPartCount),
            ArmorPlateMinLevels = image.ReadBytes(dg, DgroupArmorPlateMinLevels, ArmorPartCount),
            ArmorChainMinLevels = image.ReadBytes(dg, DgroupArmorChainMinLevels, ArmorPartCount),
            ArmorLeatherMinLevels = image.ReadBytes(dg, DgroupArmorLeatherMinLevels, ArmorPartCount),
            ArmorSuffixes = image.ReadNullSeparatedStrings(dg, DgroupArmorSuffixes, EnchantCount),
            ArmorEnchantSpells = image.ReadBytes(dg, DgroupArmorEnchantSpells, EnchantCount),
            ArmorEnchantMinLevels = image.ReadBytes(dg, DgroupArmorEnchantMinLevels, EnchantCount),
            ArmorEnchantPrices = image.ReadU16Array(dg, DgroupArmorEnchantPrices, EnchantCount),
        };
    }

    private static CityBlockFillEntry[] ReadCityBlockFillTable(AcdImage image, ushort off, int count)
    {
        const ushort dg = AcdImage.DgroupSegment;
        var result = new CityBlockFillEntry[count];

        for (var i = 0; i < count; i++)
        {
            var entryOff = (ushort)(off + i * 3);
            result[i] = new(image.ReadU16(dg, entryOff), image.ReadU8(dg, (ushort)(entryOff + 2)));
        }

        return result;
    }
}
