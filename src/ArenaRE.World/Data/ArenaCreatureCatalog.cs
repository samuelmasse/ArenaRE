namespace ArenaRE;

/// <summary>Monster definitions and runtime creature/humanoid-class descriptor lookups.</summary>
public static class ArenaCreatureCatalog
{
    /// <summary>First humanoid class encounter creature type ID (24 = Mage).</summary>
    public const int FirstHumanoidCreatureType = 24;
    /// <summary>Last humanoid class encounter creature type ID (41 = Knight).</summary>
    public const int LastHumanoidCreatureType = 41;
    /// <summary>Jagar Tharn encounter creature type ID (42, aliased to table index 23).</summary>
    public const int JagarTharnCreatureType = 42;
    /// <summary>Synthetic creature type ID for Male Townsfolk sprites.</summary>
    public const int TownsfolkMaleCreatureType = 100;
    /// <summary>Synthetic creature type ID for Female Townsfolk sprites.</summary>
    public const int TownsfolkFemaleCreatureType = 101;
    /// <summary>Synthetic creature type ID for City Guards.</summary>
    public const int CityGuardCreatureType = 102;
    /// <summary>Number of rows in the monster stat tables (types 1..23 plus type 42 at index 23).</summary>
    public const int MonsterTableCount = 24;
    /// <summary>Number of playable and humanoid enemy classes (types 24..41).</summary>
    public const int HumanoidClassCount = 18;

    /// <summary>Twenty-four static monster definitions (types 1..23 plus 42 Jagar Tharn).</summary>
    public static readonly IReadOnlyList<CreatureDef> Creatures =
    [
        Make(1, "Rat", 1, 1, 6, 1, 4, 35, 5, 51, 90, 76, 0x0000, "RATS.VOC", 5, false,
            0, 0, 0, 0, "RAT@.CFA", 0, false, false, 0, []),
        Make(2, "Goblin", 2, 1, 8, 1, 5, 60, 5, 76, 102, 76, 0x0000, "LICH.VOC", 0, false,
            25, 0, 25, 0, "GOBLIN@.CFA", 0, false, false, 0, []),
        Make(3, "Lizard Man", 2, 10, 20, 1, 8, 75, 10, 179, 154, 179, 0x0000, "MONSTER.VOC", 10, false,
            35, 0, 25, 0, "LIZARD@.CFA", 0, false, false, 0, []),
        Make(4, "Wolf", 3, 10, 25, 1, 10, 100, 10, 153, 192, 153, 0x0000, "WOLF.VOC", 0, false,
            0, 0, 0, 0, "WOLF0@.CFA", 0, false, false, 0, []),
        Make(5, "Snow Wolf", 4, 15, 30, 1, 12, 150, 10, 65, 192, 179, 0x0008, "WOLF.VOC", 255, false,
            0, 0, 0, 0, "SWOLF0@.CFA", 0, false, false, 0, [16]),
        Make(6, "Orc", 4, 15, 40, 2, 12, 200, 15, 153, 166, 128, 0x0000, "ORC.VOC", 0, false,
            50, 15, 50, 5, "ORC@.CFA", 0, false, false, 0, []),
        Make(7, "Skeleton", 5, 25, 45, 2, 16, 250, 15, 128, 166, 153, 0x0000, "MEDUSA.VOC", 0, false,
            10, 0, 25, 0, "SKELE@.CFA", 0, true, false, 0, []),
        Make(8, "Minotaur", 6, 30, 60, 3, 18, 300, 20, 204, 192, 153, 0x0000, "GROWL2.VOC", 0, false,
            50, 20, 25, 0, "PAT@.CFA", 0, false, false, 0, []),
        Make(9, "Spider", 6, 40, 70, 4, 20, 500, 20, 65, 192, 204, 0x0000, "SKELETON.VOC", 15, false,
            20, 0, 0, 0, "SPIDER@.CFA", 0, false, false, 0, []),
        Make(10, "Ghoul", 7, 45, 75, 5, 20, 1000, 20, 179, 205, 128, 0x0000, "GHOUL.VOC", 10, false,
            60, 0, 5, 0, "GHOUL@.CFA", 0, true, false, 0, []),
        Make(11, "Hell Hound", 8, 50, 75, 5, 25, 1250, 25, 153, 192, 153, 0x0004, "GROWL.VOC", 255, false,
            0, 0, 0, 0, "HOUND@.CFA", 0, false, false, 0, [28]),
        Make(12, "Ghost", 9, 60, 80, 5, 25, 1500, 25, 76, 179, 179, 0x0000, "GHOST.VOC", 10, true,
            0, 0, 0, 0, "GHOST@.CFA", 0, true, true, 0, [35]),
        Make(13, "Zombie", 9, 70, 90, 5, 30, 2000, 35, 179, 192, 102, 0x0000, "ZOMBIE.VOC", 10, false,
            50, 0, 0, 0, "ZOMBIE@.CFA", 0, true, false, 0, []),
        Make(14, "Troll", 11, 75, 100, 10, 30, 2500, 35, 204, 205, 128, 0x0000, "TROLL.VOC", 0, false,
            0, 0, 70, 20, "TROLL@.CFA", 0, false, false, 1, []),
        Make(15, "Wraith", 12, 80, 110, 10, 35, 5000, 45, 128, 218, 179, 0x0000, "WRAITH.VOC", 0, true,
            0, 0, 0, 0, "WRAITH@.CFA", 0, true, true, 0, [42]),
        Make(16, "Homonculus", 13, 90, 120, 10, 35, 7500, 45, 51, 218, 153, 0x0000, "HOMO.VOC", 0, true,
            20, 90, 0, 0, "HOM@.CFA", 0, false, false, 0, []),
        Make(17, "Ice Golem", 14, 150, 200, 10, 35, 10000, 55, 204, 218, 128, 0x0008, "ICEGOLEM.VOC", 254, false,
            90, 0, 0, 0, "ICE@.CFA", 3, false, false, 0, [16]),
        Make(18, "Stone Golem", 15, 175, 250, 10, 35, 12500, 55, 230, 231, 153, 0x0000, "STONEGOL.VOC", 0, false,
            90, 0, 0, 0, "STONE@.CFA", 4, false, false, 0, []),
        Make(19, "Iron Golem", 16, 200, 300, 10, 40, 15000, 65, 255, 231, 179, 0x0000, "GROWL1.VOC", 0, false,
            90, 0, 0, 0, "IRON@.CFA", 5, false, false, 0, []),
        Make(20, "Fire Daemon", 17, 225, 350, 10, 40, 20000, 65, 230, 231, 204, 0x0004, "FIREDAEM.VOC", 254, true,
            70, 75, 50, 50, "DEAMON@.CFA", 5, false, true, 0, [28]),
        Make(21, "Medusa", 18, 250, 400, 10, 50, 25000, 75, 179, 231, 153, 0x0000, "MEDUSA.VOC", 0, false,
            90, 60, 90, 0, "MEDUSA@.CFA", 4, false, false, 0, []),
        Make(22, "Vampire", 19, 500, 500, 10, 50, 30000, 75, 204, 243, 179, 0x0000, "VAMPIRE.VOC", 254, false,
            95, 40, 50, 85, "VAMPIRE@.CFA", 4, true, true, 1, []),
        Make(23, "Lich", 20, 750, 750, 10, 75, 50000, 100, 230, 231, 204, 0x0000, "MINOTAUR.VOC", 254, true,
            90, 90, 90, 90, "LICH@.CFA", 5, true, true, 2, [20, 28, 32]),
        Make(42, "Jagar Tharn", 20, 500, 500, 15, 75, 75000, 0, 153, 243, 217, 0x1C7C, "FIREDAEM.VOC", 0, false,
            0, 0, 0, 0, "THARN0@.CFA", 5, false, true, 0, [6, 12, 20, 28, 32, 63]),
    ];

    /// <summary>Returns whether <paramref name="creatureTypeId"/> identifies a monster table entry (1..23 or 42).</summary>
    public static bool IsMonsterCreatureType(int creatureTypeId) =>
        creatureTypeId is (>= 1 and <= 23) or JagarTharnCreatureType;

    /// <summary>Returns whether <paramref name="creatureTypeId"/> identifies a humanoid enemy class (24..41).</summary>
    public static bool IsHumanoidCreatureType(int creatureTypeId) =>
        creatureTypeId is >= FirstHumanoidCreatureType and <= LastHumanoidCreatureType;

    /// <summary>Maps a 1-based monster creature type ID (1..23 or 42) to its 0..23 table index, or -1 otherwise.</summary>
    public static int GetMonsterTableIndex(int creatureTypeId)
    {
        if (creatureTypeId == JagarTharnCreatureType)
            return MonsterTableCount - 1;

        return creatureTypeId is >= 1 and <= 23 ? creatureTypeId - 1 : -1;
    }

    /// <summary>Looks up a <see cref="CreatureDef"/> by 1-based creature type ID (1..23 or 42).</summary>
    public static CreatureDef GetCreature(int creatureId)
    {
        for (var i = 0; i < Creatures.Count; i++)
        {
            if (Creatures[i].Id == creatureId)
                return Creatures[i];
        }

        return Creatures[0];
    }

    /// <summary>Builds a <see cref="CreatureDef"/> directly from unpacked runtime <see cref="ExeGameTables"/>.</summary>
    public static CreatureDef GetCreatureFromExe(ExeGameTables tables, int creatureTypeId)
    {
        var tableIdx = GetMonsterTableIndex(creatureTypeId);

        if (tableIdx < 0)
            return BuildFallbackOpponent(tables, creatureTypeId);

        var name = (uint)creatureTypeId < (uint)tables.Text.CreatureNames.Length
            && !string.IsNullOrEmpty(tables.Text.CreatureNames[creatureTypeId])
            ? tables.Text.CreatureNames[creatureTypeId]
            : GetCreature(creatureTypeId).Name;

        return new(
            creatureTypeId,
            name,
            ReadCombatStats(tables.Combat, tableIdx),
            ReadCreatureAttrs(tables, creatureTypeId, tableIdx),
            ReadLootChances(tables.Encounters, tableIdx),
            ReadCreatureTraits(tables, creatureTypeId, tableIdx));
    }

    /// <summary>Returns complete runtime metadata for a humanoid enemy class (<paramref name="creatureTypeId"/> in 24..41).</summary>
    public static HumanoidClassEnemyInfo GetHumanoidClassEnemyInfo(ExeDataCatalog catalog, int creatureTypeId) =>
        GetHumanoidClassEnemyInfo(catalog.Characters, catalog.Tables, creatureTypeId);

    /// <summary>Returns complete runtime metadata for a humanoid enemy class (<paramref name="creatureTypeId"/> in 24..41).</summary>
    public static HumanoidClassEnemyInfo GetHumanoidClassEnemyInfo(
        CharacterCatalog characters,
        ExeGameTables tables,
        int creatureTypeId)
    {
        var classIdx = Math.Clamp(creatureTypeId - FirstHumanoidCreatureType, 0, Math.Max(0, characters.Classes.Count - 1));
        var cls = characters.Classes[classIdx];
        var resolvedTypeId = FirstHumanoidCreatureType + cls.Index;
        var name = (uint)resolvedTypeId < (uint)tables.Text.CreatureNames.Length
            && !string.IsNullOrEmpty(tables.Text.CreatureNames[resolvedTypeId])
            ? tables.Text.CreatureNames[resolvedTypeId]
            : cls.Name;
        var xpGroup = cls.ClassId < 6 ? 0 : cls.ClassId < 12 ? 1 : 2;
        var xpMult = (uint)xpGroup < (uint)tables.Encounters.NpcXpMultipliers.Length
            ? tables.Encounters.NpcXpMultipliers[xpGroup]
            : (byte)1;
        var lockDiv = (uint)cls.Index < (uint)tables.Items.ClassLockpickDivisors.Length
            ? tables.Items.ClassLockpickDivisors[cls.Index]
            : (byte)4;

        return new(
            new(resolvedTypeId, cls.Index, cls.ClassId, name, cls.HitDie, cls.SpellPointsKind, cls.BaseXp),
            new(cls.MinArmorKind, cls.MinArmorKind == 3, cls.CanCastMagic, cls.IsStealth, cls.IsThief,
                cls.Index == 13, cls.ClassId == 0x23),
            new(xpGroup, xpMult, lockDiv, cls.AllowedWeapons, cls.AllowedShields));
    }

    /// <summary>Returns complete runtime metadata for humanoid enemy class index <paramref name="classIndex"/> (0..17).</summary>
    public static HumanoidClassEnemyInfo GetHumanoidClassEnemyInfoByClassIndex(ExeDataCatalog catalog, int classIndex) =>
        GetHumanoidClassEnemyInfo(
            catalog.Characters,
            catalog.Tables,
            FirstHumanoidCreatureType + Math.Clamp(classIndex, 0, HumanoidClassCount - 1));

    private static CreatureDef BuildFallbackOpponent(ExeGameTables tables, int creatureTypeId)
    {
        var npcName = (uint)creatureTypeId < (uint)tables.Text.CreatureNames.Length
            && !string.IsNullOrEmpty(tables.Text.CreatureNames[creatureTypeId])
            ? tables.Text.CreatureNames[creatureTypeId]
            : creatureTypeId == CityGuardCreatureType ? "City Guard" : "Opponent";

        return new(
            creatureTypeId,
            npcName,
            new(1, 25, 45, 1, 8, 100, 0),
            new(128, 128, 128, 0, 0, 0),
            default,
            new(string.Empty, string.Empty, false, false, false, 0, []));
    }

    private static CreatureCombatStats ReadCombatStats(CombatTables combat, int tableIdx)
    {
        var level = tableIdx < combat.MonsterLevels.Length ? combat.MonsterLevels[tableIdx] : 1;
        var pairBase = tableIdx * 2;
        var minHp = pairBase + 1 < combat.MonsterHpRanges.Length ? combat.MonsterHpRanges[pairBase] : 1;
        var maxHp = pairBase + 1 < combat.MonsterHpRanges.Length ? combat.MonsterHpRanges[pairBase + 1] : minHp;
        var minDmg = pairBase + 1 < combat.MonsterDamageRanges.Length ? combat.MonsterDamageRanges[pairBase] : 1;
        var maxDmg = pairBase + 1 < combat.MonsterDamageRanges.Length ? combat.MonsterDamageRanges[pairBase + 1] : minDmg;
        var baseXp = tableIdx < combat.MonsterBaseXp.Length ? combat.MonsterBaseXp[tableIdx] : 0u;
        var xpPerHp = tableIdx < combat.MonsterXpPerHp.Length ? combat.MonsterXpPerHp[tableIdx] : 0;
        return new(level, minHp, maxHp, minDmg, maxDmg, baseXp, xpPerHp);
    }

    private static CreatureAttributes ReadCreatureAttrs(ExeGameTables tables, int creatureTypeId, int tableIdx)
    {
        var attrs = tables.Combat.MonsterAttrs;
        var attrBase = tableIdx * 8;
        byte str = attrBase + 4 < attrs.Length ? attrs[attrBase] : (byte)128;
        byte agi = attrBase + 4 < attrs.Length ? attrs[attrBase + 3] : (byte)128;
        byte spd = attrBase + 4 < attrs.Length ? attrs[attrBase + 4] : (byte)128;
        return new(
            str,
            agi,
            spd,
            ArenaCreatureRules.GetMonsterSpellFlags(tables, creatureTypeId),
            ArenaCreatureRules.GetMonsterAuraOrSpecial(tables, creatureTypeId),
            ArenaCreatureRules.GetCreatureMinWeaponMaterial(tables, creatureTypeId));
    }

    private static CreatureLootChances ReadLootChances(EncounterTables enc, int tableIdx)
    {
        var b = tableIdx * 4;

        if (b + 3 >= enc.CorpseLootChances.Length)
            return default;

        return new(enc.CorpseLootChances[b], enc.CorpseLootChances[b + 1],
            enc.CorpseLootChances[b + 2], enc.CorpseLootChances[b + 3]);
    }

    private static CreatureTraits ReadCreatureTraits(ExeGameTables tables, int creatureTypeId, int tableIdx)
    {
        var graphicIdx = tableIdx + 1;
        var animTemplate = (uint)graphicIdx < (uint)tables.Combat.MonsterGraphicNames.Length
            ? tables.Combat.MonsterGraphicNames[graphicIdx]
            : GetCreature(creatureTypeId).Traits.AnimTemplate;

        return new(
            ArenaCreatureRules.GetCreatureSoundFilename(tables, creatureTypeId),
            animTemplate,
            ArenaCreatureRules.DoesCreatureVanishOnDeath(tables, creatureTypeId),
            ArenaCreatureRules.IsCreatureUndead(tables, creatureTypeId),
            ArenaCreatureRules.CanCreatureSeeInvisible(creatureTypeId),
            ArenaCreatureRules.GetMonsterRegenProfile(creatureTypeId).RegenPerTick,
            ArenaCreatureRules.GetMonsterInnateSpells(tables, creatureTypeId));
    }

    private static CreatureDef Make(
        int id, string name, int level, int minHp, int maxHp, int minDmg, int maxDmg, uint baseXp, int xpPerHp,
        byte str, byte agi, byte spd, ushort spellFlags, string soundName, int specialChance, bool noCorpse,
        int lootGold, int lootTrinket, int lootEquip, int lootMagic, string animTemplate, int minMat,
        bool isUndead, bool seeInvis, int regenPerMin, int[] specialSpells) =>
        new(
            id,
            name,
            new(level, minHp, maxHp, minDmg, maxDmg, baseXp, xpPerHp),
            new(str, agi, spd, spellFlags, specialChance, minMat),
            new(lootGold, lootTrinket, lootEquip, lootMagic),
            new(soundName, animTemplate, noCorpse, isUndead, seeInvis, regenPerMin, specialSpells));
}
