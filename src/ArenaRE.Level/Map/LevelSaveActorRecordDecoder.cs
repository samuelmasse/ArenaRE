namespace ArenaRE;

/// <summary>Pure binary decoding helpers for DOS 0x041E creature save records and actor slot flags.</summary>
public static class LevelSaveActorRecordDecoder
{
    public const int RecRaceOrType = 0x0004;
    public const int RecClass = 0x0005;
    public const int RecLevel = 0x0006;
    public const int RecSex = 0x0007;
    public const int RecPortrait = 0x0008;
    public const int RecName = 0x0009;
    public const int RecAttrs = 0x0029;
    public const int RecHp = 0x0059;
    public const int RecMaxHp = 0x005B;
    public const int RecTierA1 = 0x0060;
    public const int RecTierB = 0x0062;
    public const int RecTierC = 0x0064;
    public const int RecSp = 0x0066;
    public const int RecFace = 0x006B;
    public const int RecGold = 0x0407;
    public const int RecXp = 0x0409;
    public const int RecFlags = 0x040D;
    public const int RecTimedFlags = 0x041A;
    public const int RecMagicShield = 0x041C;

    /// <summary>Resolves the runtime creature type ID from a saved 0x041E creature record.</summary>
    public static int ResolveCreatureTypeId(ReadOnlySpan<byte> rec, bool isMonster, ArenaAreaKind areaKind)
    {
        if (isMonster)
            return rec[RecRaceOrType];

        var cls = rec[RecClass];

        if (cls == LevelAiRules.GuardClassByte && areaKind is ArenaAreaKind.City or ArenaAreaKind.Interior)
            return ArenaCreatureCatalog.CityGuardCreatureType;

        return ArenaCreatureCatalog.FirstHumanoidCreatureType + (cls & 0x1F);
    }

    /// <summary>Builds ECS <see cref="LevelEntFlags"/> for a restored creature or corpse slot.</summary>
    public static LevelEntFlags BuildRestoredEntFlags(
        DosActorSlotRecord slot,
        ushort recFlags,
        bool isMonster,
        bool isGuard,
        bool isFemale,
        bool isDead)
    {
        var flags = LevelEntFlags.Animated;

        if (isDead)
            flags |= LevelEntFlags.Dead;
        else flags |= LevelEntFlags.Solid | LevelEntFlags.Alerted;

        if ((slot.Visual.Flags & DosActorSlotRecord.FlagHostile) != 0 || !isDead)
            flags |= LevelEntFlags.Hostile;

        if (!isMonster)
            flags |= LevelEntFlags.Humanoid;

        if (isGuard)
            flags |= LevelEntFlags.Guard;

        if (isFemale)
            flags |= LevelEntFlags.Female;

        if ((recFlags & LevelSaveCreatureCodec.RecordFlagParalyzed) != 0)
            flags |= LevelEntFlags.Paralyzed;

        if ((slot.Visual.Flags & DosActorSlotRecord.FlagBusy) != 0)
            flags |= LevelEntFlags.Busy;

        if ((slot.Visual.Flags & DosActorSlotRecord.FlagMirror) != 0)
            flags |= LevelEntFlags.Mirror;

        return flags;
    }

    /// <summary>Builds <see cref="ActorBehaviorFlags"/> from restored slot visual and record flags.</summary>
    public static ActorBehaviorFlags BuildRestoredBehaviorFlags(
        DosActorSlotRecord slot, ushort recFlags, bool isMonster, bool isDead)
    {
        var bhFlags = isDead ? ActorBehaviorFlags.None : ActorBehaviorFlags.IsActiveSlot;

        if (!isMonster && (recFlags & LevelSaveCreatureCodec.RecordFlagWeaponDrawn) != 0)
            bhFlags |= ActorBehaviorFlags.HasDrawnWeaponLayer;

        if ((slot.Visual.Flags & DosActorSlotRecord.FlagBusy) != 0)
            bhFlags |= ActorBehaviorFlags.IsBusy;

        if ((slot.Visual.Flags & DosActorSlotRecord.FlagMirror) != 0)
            bhFlags |= ActorBehaviorFlags.IsMirror;

        if ((slot.Visual.Flags & DosActorSlotRecord.FlagAttacking) != 0)
            bhFlags |= ActorBehaviorFlags.IsAttacking;

        if ((slot.Visual.Flags & DosActorSlotRecord.FlagSeesPlayer) != 0)
            bhFlags |= ActorBehaviorFlags.SeesPlayer;

        if (slot.Sounded != 0)
            bhFlags |= ActorBehaviorFlags.DeathSoundPlayed;

        return bhFlags;
    }

    /// <summary>Reads primary attributes from a saved 0x041E creature record over an existing attribute struct.</summary>
    public static ActorAttributes ReadAttributes(ActorAttributes attrs, ReadOnlySpan<byte> rec)
    {
        attrs.Strength = rec[RecAttrs];
        attrs.Intel = rec[RecAttrs + 1];
        attrs.Willpower = rec[RecAttrs + 2];
        attrs.Agility = rec[RecAttrs + 3];
        attrs.Speed = rec[RecAttrs + 4];
        return attrs;
    }

    /// <summary>Reads identity metadata from a saved 0x041E creature record.</summary>
    public static ActorIdentity ReadIdentity(ReadOnlySpan<byte> rec, bool isMonster) => new()
    {
        RaceIndex = isMonster ? (byte)0 : rec[RecRaceOrType],
        Sex = isMonster ? (byte)0 : rec[RecSex],
        PortraitId = rec[RecPortrait],
        FaceIndex = rec[RecFace],
        XpValue = BinaryPrimitives.ReadUInt32LittleEndian(rec.Slice(RecXp, 4)),
    };

    /// <summary>Resolves the display title for a restored corpse pile.</summary>
    public static string ResolveCorpseTitle(ExeDataCatalog catalog, int creatureTypeId, ReadOnlySpan<byte> rec, bool isMonster)
    {
        if (isMonster)
            return ArenaCreatureCatalog.GetCreatureFromExe(catalog.Tables, creatureTypeId).Name;

        var name = Encoding.ASCII.GetString(rec.Slice(RecName, 31));
        var nul = name.IndexOf('\0');

        if (nul >= 0)
            name = name[..nul];

        return string.IsNullOrWhiteSpace(name) ? "Enemy" : name.Trim();
    }

    /// <summary>Maps active area and building kind to the loot pile placement bucket.</summary>
    public static PilePlaceKind ResolvePilePlaceKind(ArenaAreaKind areaKind, int buildingKind) => areaKind switch
    {
        ArenaAreaKind.Wilderness => PilePlaceKind.Wilderness,
        ArenaAreaKind.Interior => buildingKind == WorldGeography.BuildingKindPalace
            ? PilePlaceKind.BuildingKind1
            : PilePlaceKind.BuildingOther,
        _ => PilePlaceKind.Outdoors,
    };
}
