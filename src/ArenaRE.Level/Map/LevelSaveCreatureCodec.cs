namespace ArenaRE;

/// <summary>Binary codec mapping live actor Ents, DOS 0x041E creature records, and 28-byte actor slots.</summary>
internal static class LevelSaveCreatureCodec
{
    public const int CreatureRecordBytes = 0x041E;
    public const ushort RecordFlagParalyzed = 0x0040;
    public const ushort RecordFlagDead = 0x0100;
    public const ushort RecordFlagWeaponDrawn = 0x0400;
    public const ushort RecordFlagShieldDrawn = 0x0800;
    public const ushort RecordFlagMonster = 0x1000;

    private const int RecRaceOrType = 0x0004;
    private const int RecClass = 0x0005;
    private const int RecLevel = 0x0006;
    private const int RecSex = 0x0007;
    private const int RecPortrait = 0x0008;
    private const int RecName = 0x0009;
    private const int RecAttrs = 0x0029;
    private const int RecBaseAttrs = 0x0031;
    private const int RecHp = 0x0059;
    private const int RecMaxHp = 0x005B;
    private const int RecFatigue = 0x005D;
    private const int RecSp = 0x0066;
    private const int RecMaxSp = 0x0068;
    private const int RecFace = 0x006B;
    private const int RecGold = 0x0407;
    private const int RecXp = 0x0409;
    private const int RecFlags = 0x040D;
    private const int RecTimedFlags = 0x041A;
    private const int RecMagicShield = 0x041C;

    /// <summary>Encodes a live townsfolk or creature Ent into a 28-byte <see cref="DosActorSlotRecord"/>.</summary>
    public static DosActorSlotRecord BuildActorSlot(EntMutIdx ent, int creatureRecIndex, ExeDataCatalog catalog)
    {
        var isTownsfolk = ent.Kind == LevelEntKind.Townsfolk;
        var isDead = (ent.Flags & LevelEntFlags.Dead) != 0;
        var isFemale = (ent.Flags & LevelEntFlags.Female) != 0;
        var speed = ResolveActorSpeed(ent, isTownsfolk, catalog);
        var pose = new DosActorSlotPose(
            (ushort)Math.Clamp(ent.Position.X, 0, ushort.MaxValue),
            (ushort)Math.Clamp(ent.Position.Y, 0, ushort.MaxValue),
            (ushort)ent.Position.Z,
            speed,
            (ushort)(ent.Heading & 0x01FF));

        var sprite = isDead
            ? DosActorSlotRecord.SpriteDying
            : (byte)(DosActorSlotRecord.SpriteStandingBase + ((ent.Heading >> 6) & 3));
        var frame = (byte)Math.Clamp(ent.AnimFrame, 0, 255);
        var flags = BuildSlotFlags(ent, isTownsfolk, isFemale);
        var gfxBase = isTownsfolk && isFemale
            ? DosActorSlotRecord.FemaleTownsfolkGraphicsBase
            : DosActorSlotRecord.DefaultGraphicsBase;
        var recOffset = isTownsfolk
            ? (ent.HasPaletteSeed ? ent.PaletteSeed : (ushort)0)
            : (ushort)(creatureRecIndex * CreatureRecordBytes);
        var sounded = ent.HasActorFlags && (ent.ActorFlags & ActorBehaviorFlags.DeathSoundPlayed) != 0 ? (byte)1 : (byte)0;
        return new(pose, new(sprite, frame, DosActorSlotRecord.NoFrameLimit, flags, gfxBase), recOffset, 0, sounded);
    }

    /// <summary>Encodes a live creature or corpse Ent into its 0x041E-byte DOS creature record.</summary>
    public static void WriteCreatureRecord(EntMutIdx ent, LootPileData? corpsePile, ExeDataCatalog catalog, Span<byte> dst)
    {
        dst[..CreatureRecordBytes].Clear();
        var isMonster = ArenaCreatureCatalog.IsMonsterCreatureType(ent.CreatureTypeId);
        var isDead = (ent.Flags & LevelEntFlags.Dead) != 0;

        WriteIdentityAndStats(ent, corpsePile, isMonster, catalog, dst);
        LevelSaveEquipmentCodec.WriteRecordInventory(ent, corpsePile, isMonster, dst);

        var gold = corpsePile != null ? corpsePile.Gold : ent.GoldAmount;
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(RecGold, 2), (ushort)Math.Clamp(gold, 0, ushort.MaxValue));
        var xp = ent.HasActorIdentity ? ent.ActorIdentity.XpValue : 0u;
        BinaryPrimitives.WriteUInt32LittleEndian(dst.Slice(RecXp, 4), xp);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(RecFlags, 2), BuildRecordFlags(ent, isMonster, isDead));

        if (ent.HasActorMagic)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(RecTimedFlags, 2), ent.ActorMagic.TimedSpellFlags);
            BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(RecMagicShield, 2), ent.ActorMagic.MagicShield);
        }
    }

    private static ushort ResolveActorSpeed(EntMutIdx ent, bool isTownsfolk, ExeDataCatalog catalog)
    {
        if (isTownsfolk)
            return 10;

        var spd256 = ent.HasActorAttributes && ent.ActorAttributes.Speed > 0
            ? ent.ActorAttributes.Speed
            : (byte)128;

        if (ArenaCreatureCatalog.IsMonsterCreatureType(ent.CreatureTypeId))
            spd256 = ArenaCreatureCatalog.GetCreatureFromExe(catalog.Tables, ent.CreatureTypeId).Attrs.Spd;

        return (ushort)Math.Clamp(20 + ((spd256 - 128) >> 3), 12, 48);
    }

    private static ushort BuildSlotFlags(EntMutIdx ent, bool isTownsfolk, bool isFemale)
    {
        ushort flags = DosActorSlotRecord.FlagActiveWorld;

        if (isTownsfolk)
        {
            flags |= DosActorSlotRecord.FlagTownsfolk;

            if (isFemale)
                flags |= DosActorSlotRecord.FlagFemaleTownsfolk;
        }
        else
        {
            if (ArenaCreatureCatalog.IsMonsterCreatureType(ent.CreatureTypeId))
                flags |= DosActorSlotRecord.FlagCreature;

            if ((ent.Flags & LevelEntFlags.Hostile) != 0)
                flags |= DosActorSlotRecord.FlagHostile;
        }

        if ((ent.Flags & LevelEntFlags.Busy) != 0)
            flags |= DosActorSlotRecord.FlagBusy;

        if ((ent.Flags & LevelEntFlags.Mirror) != 0)
            flags |= DosActorSlotRecord.FlagMirror;

        if (ent.HasActorFlags)
        {
            if ((ent.ActorFlags & ActorBehaviorFlags.IsAttacking) != 0)
                flags |= DosActorSlotRecord.FlagAttacking;

            if ((ent.ActorFlags & ActorBehaviorFlags.SeesPlayer) != 0)
                flags |= DosActorSlotRecord.FlagSeesPlayer;
        }

        return flags;
    }

    private static void WriteIdentityAndStats(
        EntMutIdx ent,
        LootPileData? corpsePile,
        bool isMonster,
        ExeDataCatalog catalog,
        Span<byte> dst)
    {
        var id = ent.HasActorIdentity ? ent.ActorIdentity : default;
        var attrs = ent.HasActorAttributes ? ent.ActorAttributes : default;

        if (isMonster)
        {
            var def = ArenaCreatureCatalog.GetCreatureFromExe(catalog.Tables, ent.CreatureTypeId);
            dst[RecRaceOrType] = (byte)ent.CreatureTypeId;
            dst[RecClass] = 0;
            dst[RecLevel] = (byte)Math.Clamp(ent.ActorLevel, 0, 255);
            dst[RecName] = (byte)Math.Clamp(def.Combat.MinDmg, 1, 255);
            dst[RecName + 1] = (byte)Math.Clamp(def.Combat.MaxDmg, 1, 255);
        }
        else
        {
            dst[RecRaceOrType] = id.RaceIndex;
            dst[RecClass] = ResolveHumanoidClassByte(ent.NpcClassId, catalog);
            dst[RecLevel] = (byte)Math.Clamp(ent.ActorLevel, 0, 255);
            dst[RecSex] = (ent.Flags & LevelEntFlags.Female) != 0 ? (byte)1 : id.Sex;
            dst[RecPortrait] = id.PortraitId;
            dst[RecFace] = id.FaceIndex;
            WriteHumanoidName(corpsePile, ent.NpcClassId, catalog, dst.Slice(RecName, 31));
        }

        WriteAttributeArray(attrs, dst.Slice(RecAttrs, 8));
        WriteAttributeArray(attrs, dst.Slice(RecBaseAttrs, 8));
        BinaryPrimitives.WriteInt16LittleEndian(dst.Slice(RecHp, 2), (short)Math.Clamp(ent.Hp, short.MinValue, short.MaxValue));
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(RecMaxHp, 2), (ushort)Math.Clamp(Math.Max(1, ent.MaxHp), 1, ushort.MaxValue));
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(RecFatigue, 2), 16384);
        var sp = (ushort)Math.Clamp(ent.SpellPoints, 0, ushort.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(RecSp, 2), sp);
        BinaryPrimitives.WriteUInt16LittleEndian(dst.Slice(RecMaxSp, 2), sp);
    }

    private static byte ResolveHumanoidClassByte(int npcClassId, ExeDataCatalog catalog)
    {
        if ((npcClassId & ~0x1F) != 0)
            return (byte)npcClassId;

        var classIdx = npcClassId & 0x1F;
        var classes = catalog.Characters.Classes;
        return (uint)classIdx < (uint)classes.Count
            ? (byte)(classes[classIdx].ClassId & 0x3F)
            : (byte)classIdx;
    }

    private static void WriteHumanoidName(LootPileData? corpsePile, int npcClassId, ExeDataCatalog catalog, Span<byte> dst)
    {
        dst.Clear();
        var name = corpsePile != null && !string.IsNullOrWhiteSpace(corpsePile.CorpseName)
            ? corpsePile.CorpseName
            : ResolveFallbackHumanoidName(npcClassId, catalog);
        var len = Math.Min(name.Length, dst.Length - 1);

        for (var i = 0; i < len; i++)
            dst[i] = (byte)name[i];
    }

    private static string ResolveFallbackHumanoidName(int npcClassId, ExeDataCatalog catalog)
    {
        var classIdx = npcClassId & 0x1F;
        var classes = catalog.Characters.Classes;
        return (uint)classIdx < (uint)classes.Count && !string.IsNullOrWhiteSpace(classes[classIdx].Name)
            ? classes[classIdx].Name
            : "Enemy";
    }

    private static void WriteAttributeArray(ActorAttributes attrs, Span<byte> dst)
    {
        dst[0] = attrs.Strength > 0 ? attrs.Strength : (byte)128;
        dst[1] = attrs.Intel > 0 ? attrs.Intel : (byte)128;
        dst[2] = attrs.Willpower > 0 ? attrs.Willpower : (byte)128;
        dst[3] = attrs.Agility > 0 ? attrs.Agility : (byte)128;
        dst[4] = attrs.Speed > 0 ? attrs.Speed : (byte)128;
        dst[5] = 128;
        dst[6] = 128;
        dst[7] = 128;
    }

    private static ushort BuildRecordFlags(EntMutIdx ent, bool isMonster, bool isDead)
    {
        ushort flags = 0;

        if (isMonster)
            flags |= RecordFlagMonster;
        else if (ent.HasActorFlags && (ent.ActorFlags & ActorBehaviorFlags.HasDrawnWeaponLayer) != 0)
            flags |= RecordFlagWeaponDrawn;

        if (isDead)
            flags |= RecordFlagDead;

        if ((ent.Flags & LevelEntFlags.Paralyzed) != 0)
            flags |= RecordFlagParalyzed;

        return flags;
    }
}
