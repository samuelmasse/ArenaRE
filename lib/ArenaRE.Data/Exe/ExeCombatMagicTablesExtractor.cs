namespace ArenaRE;

/// <summary>Extracts static <see cref="CombatTables"/> and <see cref="MagicTables"/> from ACD.EXE.</summary>
internal class ExeCombatMagicTablesExtractor
{
    private const ushort DataGuardRankStats = 0x3AE3;
    private const ushort DataMonsterAttrs = 0x3B2B;
    private const ushort DataEffectYouAreFormat = 0x481A;
    private const ushort DataEffectIsFormat = 0x4826;
    private const ushort DataEffectMessageNames = 0x4830;
    private const ushort DataGuardArmor = 0x6169;
    private const ushort DataGuardShields = 0x616D;
    private const ushort DataSpellmakerCompatMatrix = 0x6430;
    private const ushort DataMissileWeaponTypes = 0x6CC0;
    private const ushort DataDiseaseFieldLists = 0x78B0;

    private const ushort DgroupPotionSpellIds = 0x2A11;
    private const ushort DgroupEffectBits = 0x2BE7;
    private const ushort DgroupMonsterSoundIds = 0x2BF2;
    private const ushort DgroupCreatureFlyerTable = 0x2C0A;
    private const ushort DgroupMonsterTableF83 = 0x2C22;
    private const ushort DgroupMonsterScaleTable = 0x2C3A;
    private const ushort DgroupMonsterLevels = 0x2C6A;
    private const ushort DgroupMonsterSpellFlags = 0x2C82;
    private const ushort DgroupMonsterHpRanges = 0x2CB2;
    private const ushort DgroupMonsterBaseXp = 0x2D12;
    private const ushort DgroupMonsterXpPerHp = 0x2D72;
    private const ushort DgroupMonsterDamageRanges = 0x2D8A;
    private const ushort DgroupMonsterSpecialKind = 0x2DBA;
    private const ushort DgroupMonsterSpecialData = 0x2DC4;
    private const ushort DgroupMonsterType2aData = 0x2DCD;
    private const ushort DgroupMonsterClasses = 0x2DD3;
    private const ushort DgroupMonsterPortraits = 0x2DDD;
    private const ushort DgroupCreatureAuraTable = 0x2DE6;
    private const ushort DgroupMonsterGraphicNames = 0x2DFE;
    private const ushort DgroupGuardBaseLevels = 0x41AA;
    private const ushort DgroupGuardRankChances = 0x41AD;
    private const ushort DgroupSpellmakerEffectNames = 0x52C1;
    private const ushort DgroupClassFactorsHealer = 0x53DB;
    private const ushort DgroupClassFactorsMage = 0x53F4;
    private const ushort DgroupClassFactorsNightblade = 0x540D;
    private const ushort DgroupEffectTakesElement = 0x5458;
    private const ushort DgroupSpellmakerEffectFormTable = 0x5507;
    private const ushort DgroupSpellmakerElementNames = 0x566F;
    private const ushort DgroupSpellmakerTargetNames = 0x5691;
    private const ushort DgroupSpellmakerCostFactorPool = 0x58B7;
    private const ushort DgroupShieldCoveragePtrs = 0x5DC5;
    private const ushort DgroupSwingFramesWeapon = 0x67BA;
    private const ushort DgroupSwingFramesHands = 0x67CA;
    private const ushort DgroupElementHandNames = 0x7D49;
    private const ushort DgroupElementMissileFlats = 0x7F21;
    private const ushort DgroupFistDamageTable = 0x8270;
    private const ushort DgroupMaterialWearRates = 0x8276;
    private const ushort DgroupHitLocationTable = 0x8291;
    private const ushort DgroupSlayableCreatureIds = 0x8298;
    private const ushort DgroupMaterialNeededTable = 0x829F;
    private const ushort DgroupBloodFlatTable = 0x82A3;
    private const ushort DgroupDiseaseCarrierTypes = 0x82BB;
    private const ushort DgroupDiseaseLists = 0x82BF;
    private const ushort DgroupAreaSpellOffsets = 0x8451;
    private const ushort DgroupDiseaseRanges = 0x8BBC;
    private const ushort DgroupTimedDiseaseIds = 0x8BE8;

    private const int MonsterCount = 24;
    private const int MaterialCount = 8;
    private const int PotionCount = 15;

    internal CombatTables ExtractCombatTables(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort ds = AcdImage.DataSegment;
        return new()
        {
            HitLocationTable = image.ReadBytes(dg, DgroupHitLocationTable, 7),
            ShieldCoverageMasks = ExeReadHelpers.ReadNearPtrFixedByteTables(image, dg, DgroupShieldCoveragePtrs, 4, 7),
            MaterialWearRates = image.ReadBytes(dg, DgroupMaterialWearRates, MaterialCount),
            SlayableCreatureIds = image.ReadBytes(dg, DgroupSlayableCreatureIds, 7),
            MaterialNeededTable = image.ReadBytes(dg, DgroupMaterialNeededTable, 4),
            FistDamageTable = image.ReadBytes(dg, DgroupFistDamageTable, 6),
            BloodFlatTable = image.ReadBytes(dg, DgroupBloodFlatTable, MonsterCount),
            CreatureFlyerTable = image.ReadBytes(dg, DgroupCreatureFlyerTable, MonsterCount),
            CreatureAuraOrSpecialTable = image.ReadBytes(dg, DgroupCreatureAuraTable, MonsterCount),
            MonsterSpellFlags = image.ReadU16Array(dg, DgroupMonsterSpellFlags, MonsterCount),
            SwingFramesWeapon = image.ReadBytes(dg, DgroupSwingFramesWeapon, 16),
            SwingFramesHands = image.ReadBytes(dg, DgroupSwingFramesHands, 16),
            GuardRankStats = image.ReadBytes(ds, DataGuardRankStats, 72),
            GuardArmor = image.ReadBytes(ds, DataGuardArmor, 4),
            GuardShields = image.ReadBytes(ds, DataGuardShields, 3),
            GuardBaseLevels = image.ReadBytes(dg, DgroupGuardBaseLevels, 3),
            GuardRankChances = image.ReadBytes(dg, DgroupGuardRankChances, 3),
            MissileWeaponTypes = image.ReadBytes(ds, DataMissileWeaponTypes, 3),
            MonsterSoundIds = image.ReadBytes(dg, DgroupMonsterSoundIds, MonsterCount),
            MonsterTableF83 = image.ReadBytes(dg, DgroupMonsterTableF83, MonsterCount),
            MonsterScaleTable = image.ReadU16Array(dg, DgroupMonsterScaleTable, MonsterCount),
            MonsterLevels = image.ReadBytes(dg, DgroupMonsterLevels, MonsterCount),
            MonsterHpRanges = image.ReadU16Array(dg, DgroupMonsterHpRanges, MonsterCount * 2),
            MonsterBaseXp = ExeReadHelpers.ReadU32Array(image, dg, DgroupMonsterBaseXp, MonsterCount),
            MonsterXpPerHp = image.ReadBytes(dg, DgroupMonsterXpPerHp, MonsterCount),
            MonsterDamageRanges = image.ReadBytes(dg, DgroupMonsterDamageRanges, MonsterCount * 2),
            MonsterSpecialKind = image.ReadBytes(dg, DgroupMonsterSpecialKind, 10),
            MonsterSpecialData = image.ReadBytes(dg, DgroupMonsterSpecialData, 9),
            MonsterType2aData = image.ReadBytes(dg, DgroupMonsterType2aData, 6),
            MonsterClasses = image.ReadBytes(dg, DgroupMonsterClasses, 10),
            MonsterPortraits = image.ReadBytes(dg, DgroupMonsterPortraits, 9),
            MonsterGraphicNames = image.ReadNullSeparatedStrings(dg, DgroupMonsterGraphicNames, 25),
            MonsterAttrs = image.ReadBytes(ds, DataMonsterAttrs, MonsterCount * 8),
        };
    }

    internal MagicTables ExtractMagicTables(AcdImage image)
    {
        const ushort dg = AcdImage.DgroupSegment;
        const ushort ds = AcdImage.DataSegment;
        const int effects = MagicTables.SpellmakerEffectCount;
        return new()
        {
            SpellmakerCompatMatrix = image.ReadBytes(ds, DataSpellmakerCompatMatrix, effects * effects),
            ClassSpellCostFactors = image.ReadBytes(dg, DgroupClassFactorsHealer, effects * 3),
            HealerSpellCostFactors = image.ReadBytes(dg, DgroupClassFactorsHealer, effects),
            MageSpellCostFactors = image.ReadBytes(dg, DgroupClassFactorsMage, effects),
            NightbladeSpellCostFactors = image.ReadBytes(dg, DgroupClassFactorsNightblade, effects),
            ElementMissileFlats = image.ReadBytes(dg, DgroupElementMissileFlats, 20),
            ElementHandNames = image.ReadNullSeparatedStrings(dg, DgroupElementHandNames, 5),
            PotionSpellIds = image.ReadBytes(dg, DgroupPotionSpellIds, PotionCount),
            DiseaseCarrierTypes = image.ReadBytes(dg, DgroupDiseaseCarrierTypes, 4),
            DiseaseLists = ExeReadHelpers.ReadNearPtrTerminatedByteLists(image, dg, DgroupDiseaseLists, 4),
            DiseaseRanges = image.ReadBytes(dg, DgroupDiseaseRanges, 44),
            TimedDiseaseIds = image.ReadBytes(dg, DgroupTimedDiseaseIds, 3),
            DiseaseFieldLists = ExeReadHelpers.ReadNearPtrTerminatedByteLists(image, ds, DataDiseaseFieldLists, 17),
            EffectTakesElement = image.ReadBytes(dg, DgroupEffectTakesElement, effects),
            EffectBits = image.ReadBytes(dg, DgroupEffectBits, 11),
            AreaSpellOffsets = image.ReadI16Array(dg, DgroupAreaSpellOffsets, 21),
            SpellmakerEffectNames = image.ReadNullSeparatedStrings(dg, DgroupSpellmakerEffectNames, effects),
            SpellmakerElementNames = image.ReadNullSeparatedStrings(dg, DgroupSpellmakerElementNames, 6),
            SpellmakerTargetNames = image.ReadNullSeparatedStrings(dg, DgroupSpellmakerTargetNames, 5),
            SpellmakerEffectFormTable = image.ReadBytes(dg, DgroupSpellmakerEffectFormTable, effects),
            SpellmakerCostFactorPool = image.ReadU16Array(dg, DgroupSpellmakerCostFactorPool, 117),
            EffectYouAreFormat = image.ReadCString(ds, DataEffectYouAreFormat),
            EffectIsFormat = image.ReadCString(ds, DataEffectIsFormat),
            EffectMessageNames = image.ReadNullSeparatedStrings(ds, DataEffectMessageNames, 25),
        };
    }
}
