namespace ArenaRE;

/// <summary>Creates and derives ECS <see cref="ActorMagicState"/> records for monsters and humanoid actors.</summary>
[Level]
public class LevelMagicCreatureRecords(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelMagicState state)
{
    /// <summary>Recomputes derived stat tiers and class-scaled max spell points for the player.</summary>
    public void RecomputePlayerDerived()
    {
        ClassDef? classDef = null;

        if (content.IsLoaded)
        {
            var classes = content.Catalog.Characters.Classes;
            var classIdx = session.Player.Identity.ClassIndex;

            if ((uint)classIdx < (uint)classes.Count)
                classDef = classes[classIdx];
        }

        session.Player.RecomputeDerived(classDef);
    }

    /// <summary>Returns or initializes the ECS <see cref="ActorMagicState"/> record for <paramref name="actor"/>.</summary>
    public ActorMagicState GetOrCreate(EntMutIdx actor)
    {
        if (actor.HasActorMagic)
            return actor.ActorMagic;

        var def = ArenaCreatureCatalog.GetCreature(actor.CreatureTypeId);
        var recId = actor.HasActorSlot && actor.ActorSlot >= LevelAiRules.MaxTownsfolkSlots
            ? (ushort)((actor.ActorSlot - LevelAiRules.MaxTownsfolkSlots) * 0x041E)
            : state.PlayerTimers.AllocateCreatureRecordId();
        var isHumanoid = (actor.Flags & LevelEntFlags.Humanoid) != 0;
        var attrs = new byte[WorldPlayer.AttributeCount];
        ushort spellFlags = 0;
        byte classByte = 0;
        var raceOrType = (byte)actor.CreatureTypeId;
        var level = actor.ActorLevel > 0 ? actor.ActorLevel : def.Combat.Level;

        if (isHumanoid && LevelActorRules.TryGetHumanoidMagicStats(actor, out var humAttrs, out var humClass, out var humRace))
        {
            humAttrs.AsSpan(0, Math.Min(humAttrs.Length, WorldPlayer.AttributeCount)).CopyTo(attrs);
            classByte = humClass;
            raceOrType = humRace;
        }
        else PopulateMonsterMagicProfile(actor.CreatureTypeId, def, attrs, out spellFlags, out classByte);

        var baseAttrs = new byte[WorldPlayer.AttributeCount];
        attrs.AsSpan().CopyTo(baseAttrs);
        var derived = ComputeCreatureDerivedStats(attrs, classByte, level, !isHumanoid, true);
        var status = isHumanoid ? (ushort)0 : LevelMagicConstants.StatusFlagCreature;

        if ((actor.Flags & LevelEntFlags.Paralyzed) != 0)
            status |= LevelMagicConstants.StatusFlagParalysis;

        if ((actor.Flags & LevelEntFlags.Silenced) != 0)
            spellFlags |= LevelMagicConstants.TimedFlagSilence;

        var profile = new ActorMagicProfile(recId, attrs, baseAttrs, classByte, raceOrType);
        var timers = new ActorMagicTimers(
            new byte[11],
            new ushort[LevelMagicConstants.TimedFlagBitCount],
            new ushort[LevelMagicConstants.TimedFlagBitCount]);
        var rec = new ActorMagicState(profile, timers, status, spellFlags, (attrs[0] + attrs[5]) << 6, derived);
        actor.ActorMagic = rec;
        actor.MagicRecordId = recId;
        return rec;
    }

    /// <summary>Recomputes derived stat tiers for a creature actor after attribute modification.</summary>
    public void RecomputeDerived(EntMutIdx actor)
    {
        var rec = GetOrCreate(actor);
        var lvl = actor.ActorLevel > 0
            ? actor.ActorLevel
            : ArenaCreatureCatalog.GetCreature(actor.CreatureTypeId).Combat.Level;
        var isCreature = (rec.StatusFlags & LevelMagicConstants.StatusFlagCreature) != 0;
        rec.Derived = ComputeCreatureDerivedStats(rec.Profile.Attrs256, rec.Profile.ClassByte, lvl, isCreature, false);
    }

    /// <summary>Resolves the display name of a monster or humanoid actor from loaded game tables.</summary>
    public string ResolveActorDisplayName(EntMutIdx actor)
    {
        if ((actor.Flags & LevelEntFlags.Humanoid) != 0)
        {
            var classIdx = actor.NpcClassId & LevelCombatRules.ClassIndexMask;
            var classes = content.Catalog.Characters.Classes;
            return (uint)classIdx < (uint)classes.Count ? classes[classIdx].Name : "Target";
        }

        var names = content.Catalog.Tables.Text.CreatureNames;

        if ((uint)actor.CreatureTypeId < (uint)names.Length && names[actor.CreatureTypeId].Length > 0)
            return names[actor.CreatureTypeId];

        return ArenaCreatureCatalog.GetCreature(actor.CreatureTypeId).Name;
    }

    /// <summary>Synchronizes Silence and Invisibility flags on a creature Ent from its timed spell bitmask.</summary>
    public static void SyncCreatureTimedEntFlags(EntMutIdx actor, ushort timedFlags)
    {
        if ((timedFlags & LevelMagicConstants.TimedFlagSilence) != 0)
            actor.Flags |= LevelEntFlags.Silenced;
        else actor.Flags &= ~LevelEntFlags.Silenced;

        if ((timedFlags & LevelMagicConstants.TimedFlagInvisibility) != 0)
            actor.Flags |= LevelEntFlags.Invisible;
        else actor.Flags &= ~LevelEntFlags.Invisible;
    }

    private void PopulateMonsterMagicProfile(
        int creatureTypeId,
        in CreatureDef def,
        byte[] attrs,
        out ushort spellFlags,
        out byte classByte)
    {
        var combatTables = content.Catalog.Tables.Combat;
        var typeIdx = Math.Clamp(creatureTypeId - 1, 0, 23);
        combatTables.MonsterAttrs.AsSpan(typeIdx * 8, WorldPlayer.AttributeCount).CopyTo(attrs);
        spellFlags = typeIdx < combatTables.MonsterSpellFlags.Length
            ? combatTables.MonsterSpellFlags[typeIdx]
            : def.Attrs.SpellFlags;
        classByte = typeIdx >= 14 && typeIdx - 14 < combatTables.MonsterClasses.Length
            ? combatTables.MonsterClasses[typeIdx - 14]
            : (byte)0;
    }

    private PlayerDerivedStats ComputeCreatureDerivedStats(
        ReadOnlySpan<byte> attrs256,
        byte classByte,
        int level,
        bool isCreature,
        bool preserveModifierTiers)
    {
        var classGroup = isCreature ? 0 : (classByte & 0x1F);
        var clampedLevel = Math.Clamp(level, 0, 255);
        var tableIndex = 0;
        var levelThreshold = 0;

        for (var step = 0; step < 7; step++)
        {
            if (clampedLevel <= levelThreshold)
                break;

            levelThreshold += 3;
            tableIndex++;
        }

        if (classGroup > 6)
        {
            tableIndex += 6;

            if (classGroup > 12)
                tableIndex += 6;
        }

        var derived = PlayerDerivedStats.Compute(attrs256);
        var tierA = ReadCreatureSegmentByte(0x47D2 + tableIndex);

        if (preserveModifierTiers)
            return derived.WithTierA(tierA);

        var tierB = classByte == PlayerDerivedStats.BarbarianClassByte
            ? (byte)0
            : ReadCreatureSegmentByte(0x47EA + tableIndex);
        var tierC = ReadCreatureSegmentByte(0x4802 + tableIndex);
        return derived.WithTiers(tierA, tierB, tierC);
    }

    /// <summary>Reads a byte from the active creature record segment layout, accounting for map-plane overlap.</summary>
    public byte ReadCreatureSegmentByte(int creatureSegOffset)
    {
        var isFloorZero = session.Geography.Place.CurrentFloorLevel == 0;

        if (TryReadScratchSegmentByte(creatureSegOffset, isFloorZero, out var scratchByte))
            return scratchByte;

        if (grid.Meta.AreaKind == ArenaAreaKind.StartDungeon
            && isFloorZero
            && session.Geography.Location.ActiveMifName.Equals(LevelDoorRules.ImperialPalaceMif, StringComparison.OrdinalIgnoreCase))
        {
            return session.State.Carryover.Render.SpellPreviewPinnedBlock ? (byte)0x70 : (byte)0;
        }

        if (grid.Meta.AreaKind is ArenaAreaKind.Dungeon or ArenaAreaKind.StartDungeon && isFloorZero)
            return 0x70;

        return ReadWallPlaneSegmentByte(creatureSegOffset, session.State.Carryover.Render);
    }

    private bool TryReadScratchSegmentByte(int creatureSegOffset, bool isFloorZero, out byte value)
    {
        var isProceduralNonZeroFloor = grid.Meta.AreaKind == ArenaAreaKind.Dungeon
            && !isFloorZero
            && DungeonLocationRules.IsProceduralDungeonMarker(session.Geography.Location.ActiveMifName);
        var renderCarry = session.State.Carryover.Render;
        var scratchAtBase = !renderCarry.SpellPreviewPinnedBlock
            && ((grid.Meta.AreaKind != ArenaAreaKind.City && !isProceduralNonZeroFloor)
                || renderCarry.SubscreenRelocatedPlanes);
        var scratchIdx = creatureSegOffset - 0x47D2;

        if (scratchAtBase
            && renderCarry.HasScratchTierWindow
            && (uint)scratchIdx < (uint)WorldRenderCarryover.ScratchTierWindowBytes)
        {
            value = renderCarry.ReadScratchTierByte(scratchIdx);
            return true;
        }

        var armorIdx = creatureSegOffset - 0x5D7E;

        if (scratchAtBase
            && grid.Meta.AreaKind != ArenaAreaKind.City
            && (uint)armorIdx < (uint)WorldRenderCarryover.ScratchArmorWindowBytes)
        {
            if (renderCarry.HasScratchArmorWindow)
            {
                value = renderCarry.ReadScratchArmorByte(armorIdx);
                return true;
            }

            if (grid.Meta.AreaKind is ArenaAreaKind.Wilderness or ArenaAreaKind.Dungeon or ArenaAreaKind.StartDungeon)
            {
                var entryOff = creatureSegOffset - 0x5B54;
                var tableWord = (ushort)(entryOff & ~1);
                value = (entryOff & 1) == 0 ? (byte)(tableWord & 0xFF) : (byte)(tableWord >> 8);
                return true;
            }
        }

        value = 0;
        return false;
    }

    private byte ReadWallPlaneSegmentByte(int creatureSegOffset, WorldRenderCarryover renderCarry)
    {
        var wallSegByteOffset = creatureSegOffset - 0x2100;
        var tx = (wallSegByteOffset & 0xFF) >> 1;
        var ty = (wallSegByteOffset >> 8) & 0x7F;
        var word = grid.WallPlane[(ty << 7) | tx];

        if (word == 0
            && (!renderCarry.SubscreenRelocatedPlanes || renderCarry.SpellPreviewPinnedBlock)
            && (tx >= grid.Meta.MapSize.X || ty >= grid.Meta.MapSize.Y))
        {
            word = 0xE000;
        }

        return (wallSegByteOffset & 1) == 0 ? (byte)(word & 0xFF) : (byte)(word >> 8);
    }
}
