namespace ArenaRE;

/// <summary>Pure monster trait, spell, audio, attribute, and weapon-material lookup rules.</summary>
public static class ArenaCreatureRules
{
    private static readonly byte[] SeeInvisibleCreatureTypes = [0x14, 0x0C, 0x0F, 0x17, 0x16, 0x2A];

    /// <summary>Returns the signed vertical flyer offset for <paramref name="creatureTypeId"/>.</summary>
    public static int GetCreatureFlyerOffset(ExeGameTables tables, int creatureTypeId)
    {
        var tableIdx = ArenaCreatureCatalog.GetMonsterTableIndex(creatureTypeId);

        if (tableIdx < 0 || tableIdx >= tables.Combat.CreatureFlyerTable.Length)
            return 0;

        return (sbyte)tables.Combat.CreatureFlyerTable[tableIdx];
    }

    /// <summary>Returns whether <paramref name="creatureTypeId"/> flies above chasms.</summary>
    public static bool IsCreatureFlyer(ExeGameTables tables, int creatureTypeId) =>
        GetCreatureFlyerOffset(tables, creatureTypeId) != 0;

    /// <summary>Returns the innate monster spell and resistance bitflags.</summary>
    public static ushort GetMonsterSpellFlags(ExeGameTables tables, int creatureTypeId)
    {
        var tableIdx = ArenaCreatureCatalog.GetMonsterTableIndex(creatureTypeId);
        return (uint)tableIdx < (uint)tables.Combat.MonsterSpellFlags.Length
            ? tables.Combat.MonsterSpellFlags[tableIdx]
            : (ushort)0;
    }

    /// <summary>Returns the innate known-spell count byte assigned during monster creation.</summary>
    public static byte GetMonsterSpecialKind(ExeGameTables tables, int creatureTypeId)
    {
        if (creatureTypeId == ArenaCreatureCatalog.JagarTharnCreatureType)
            return 6;

        var tableIdx = ArenaCreatureCatalog.GetMonsterTableIndex(creatureTypeId);

        if (tableIdx < 0)
            return 0;

        if (tableIdx is 4 or 10 or 11)
            return 1;

        if (tableIdx >= 14)
        {
            var extIdx = tableIdx - 14;
            return (uint)extIdx < (uint)tables.Combat.MonsterSpecialKind.Length
                ? tables.Combat.MonsterSpecialKind[extIdx]
                : (byte)0;
        }

        return 0;
    }

    /// <summary>Returns the innate special spell or data byte assigned during monster creation.</summary>
    public static byte GetMonsterSpecialData(ExeGameTables tables, int creatureTypeId)
    {
        if (creatureTypeId == ArenaCreatureCatalog.JagarTharnCreatureType)
            return tables.Combat.MonsterType2aData.Length > 0 ? tables.Combat.MonsterType2aData[0] : (byte)0;

        var tableIdx = ArenaCreatureCatalog.GetMonsterTableIndex(creatureTypeId);

        if (tableIdx < 0)
            return 0;

        if (tableIdx == 4)
            return 0x0C;

        if (tableIdx == 10)
            return 0x10;

        if (tableIdx == 11)
            return 0x3F;

        if (tableIdx >= 14)
        {
            var extIdx = tableIdx - 14;
            return (uint)extIdx < (uint)tables.Combat.MonsterSpecialData.Length
                ? tables.Combat.MonsterSpecialData[extIdx]
                : (byte)0;
        }

        return 0;
    }

    /// <summary>Returns the innate spell ID list populated during monster creation.</summary>
    public static int[] GetMonsterInnateSpells(ExeGameTables tables, int creatureTypeId)
    {
        if (creatureTypeId == ArenaCreatureCatalog.JagarTharnCreatureType)
        {
            var src = tables.Combat.MonsterType2aData;
            var count = Math.Min(6, src.Length);
            var spells = new int[count];

            for (var i = 0; i < count; i++)
                spells[i] = src[i];

            return spells;
        }

        var kindCount = GetMonsterSpecialKind(tables, creatureTypeId);

        if (kindCount == 0)
            return [];

        var firstSpell = GetMonsterSpecialData(tables, creatureTypeId);

        if (kindCount == 1)
            return [firstSpell];

        var list = new int[kindCount];
        list[0] = firstSpell;
        return list;
    }

    /// <summary>Returns whether <paramref name="creatureTypeId"/> vanishes on death without leaving a corpse.</summary>
    public static bool DoesCreatureVanishOnDeath(ExeGameTables tables, int creatureTypeId)
    {
        var tableIdx = ArenaCreatureCatalog.GetMonsterTableIndex(creatureTypeId);
        return (uint)tableIdx < (uint)tables.Combat.MonsterTableF83.Length
            && tables.Combat.MonsterTableF83[tableIdx] != 0;
    }

    /// <summary>Returns the monster sprite scale word.</summary>
    public static ushort GetMonsterScale(ExeGameTables tables, int creatureTypeId)
    {
        var tableIdx = ArenaCreatureCatalog.GetMonsterTableIndex(creatureTypeId);
        return (uint)tableIdx < (uint)tables.Combat.MonsterScaleTable.Length
            ? tables.Combat.MonsterScaleTable[tableIdx]
            : (ushort)0;
    }

    /// <summary>Returns the monster fight sound table index.</summary>
    public static byte GetMonsterSoundId(ExeGameTables tables, int creatureTypeId)
    {
        var tableIdx = ArenaCreatureCatalog.GetMonsterTableIndex(creatureTypeId);
        return (uint)tableIdx < (uint)tables.Combat.MonsterSoundIds.Length
            ? tables.Combat.MonsterSoundIds[tableIdx]
            : (byte)0xFF;
    }

    /// <summary>Returns the creature aura or special marker byte (0xFE = aura, 0xFF = breath/special).</summary>
    public static byte GetMonsterAuraOrSpecial(ExeGameTables tables, int creatureTypeId)
    {
        var tableIdx = ArenaCreatureCatalog.GetMonsterTableIndex(creatureTypeId);
        return (uint)tableIdx < (uint)tables.Combat.CreatureAuraOrSpecialTable.Length
            ? tables.Combat.CreatureAuraOrSpecialTable[tableIdx]
            : (byte)0;
    }

    /// <summary>Returns whether <paramref name="creatureTypeId"/> radiates a periodic proximity elemental aura.</summary>
    public static bool HasMonsterElementalAura(ExeGameTables tables, int creatureTypeId) =>
        GetMonsterAuraOrSpecial(tables, creatureTypeId) == 0xFE;

    /// <summary>Returns whether <paramref name="creatureTypeId"/> can detect an invisible player.</summary>
    public static bool CanCreatureSeeInvisible(int creatureTypeId)
    {
        for (var i = 0; i < SeeInvisibleCreatureTypes.Length; i++)
        {
            if (SeeInvisibleCreatureTypes[i] == creatureTypeId)
                return true;
        }

        return false;
    }

    /// <summary>Returns the innate regeneration and resurrection profile for Troll, Vampire, or Lich.</summary>
    public static MonsterRegenProfile GetMonsterRegenProfile(int creatureTypeId) => creatureTypeId switch
    {
        22 => new(1, 1, true),
        14 => new(1, 2, true),
        23 => new(2, 3, false),
        _ => default,
    };

    /// <summary>Returns the 8-byte 256-scale attribute block for <paramref name="creatureTypeId"/>.</summary>
    public static ReadOnlySpan<byte> GetMonsterAttributes(ExeGameTables tables, int creatureTypeId)
    {
        var tableIdx = ArenaCreatureCatalog.GetMonsterTableIndex(creatureTypeId);

        if (tableIdx < 0)
            return [];

        var offset = tableIdx * 8;
        return offset + 8 <= tables.Combat.MonsterAttrs.Length
            ? tables.Combat.MonsterAttrs.AsSpan(offset, 8)
            : [];
    }

    /// <summary>Returns the class override byte assigned during monster creation.</summary>
    public static byte GetMonsterClassOverride(ExeGameTables tables, int creatureTypeId)
    {
        var tableIdx = ArenaCreatureCatalog.GetMonsterTableIndex(creatureTypeId);

        if (tableIdx < 0 || creatureTypeId == ArenaCreatureCatalog.JagarTharnCreatureType)
            return 0;

        if (tableIdx is 4 or 10)
            return 6;

        if (tableIdx == 11)
            return 5;

        if (tableIdx >= 14)
        {
            var extIdx = tableIdx - 14;
            return (uint)extIdx < (uint)tables.Combat.MonsterClasses.Length
                ? tables.Combat.MonsterClasses[extIdx]
                : (byte)0;
        }

        return 0;
    }

    /// <summary>Returns the portrait override byte assigned during monster creation.</summary>
    public static byte GetMonsterPortraitOverride(ExeGameTables tables, int creatureTypeId)
    {
        var tableIdx = ArenaCreatureCatalog.GetMonsterTableIndex(creatureTypeId);

        if (tableIdx < 0 || creatureTypeId == ArenaCreatureCatalog.JagarTharnCreatureType)
            return 0;

        if (tableIdx is 4 or 10 or 11)
            return 0xFF;

        if (tableIdx >= 14)
        {
            var extIdx = tableIdx - 14;
            return (uint)extIdx < (uint)tables.Combat.MonsterPortraits.Length
                ? tables.Combat.MonsterPortraits[extIdx]
                : (byte)0;
        }

        return 0;
    }

    /// <summary>Returns whether <paramref name="creatureTypeId"/> is listed in the undead/slayable creature list.</summary>
    public static bool IsCreatureUndead(ExeGameTables tables, int creatureTypeId)
    {
        var slayable = tables.Combat.SlayableCreatureIds;

        for (var i = 0; i < slayable.Length; i++)
        {
            if (slayable[i] == creatureTypeId)
                return true;
        }

        return false;
    }

    /// <summary>Returns the minimum weapon material tier required to damage <paramref name="creatureTypeId"/>.</summary>
    public static int GetCreatureMinWeaponMaterial(ExeGameTables tables, int creatureTypeId)
    {
        if (creatureTypeId == ArenaCreatureCatalog.JagarTharnCreatureType)
            return 5;

        if (creatureTypeId is >= 17 and <= 19)
            return creatureTypeId - 14;

        if (creatureTypeId is >= 20 and <= 23)
        {
            var idx = creatureTypeId - 20;
            return (uint)idx < (uint)tables.Combat.MaterialNeededTable.Length
                ? tables.Combat.MaterialNeededTable[idx]
                : 0;
        }

        return 0;
    }

    /// <summary>Resolves the monster fight vocalization .VOC filename from <paramref name="tables"/>.</summary>
    public static string GetCreatureSoundFilename(ExeGameTables tables, int creatureTypeId)
    {
        var soundId = GetMonsterSoundId(tables, creatureTypeId);
        var names = tables.Domains.Media.Audio.SoundEffects.FightNames;

        if (soundId != 0xFF && soundId < names.Length && !string.IsNullOrEmpty(names[soundId]))
            return names[soundId];

        return ArenaCreatureCatalog.IsMonsterCreatureType(creatureTypeId)
            ? ArenaCreatureCatalog.GetCreature(creatureTypeId).Traits.SoundName
            : string.Empty;
    }
}
