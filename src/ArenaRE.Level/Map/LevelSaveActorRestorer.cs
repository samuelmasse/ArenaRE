namespace ArenaRE;

/// <summary>Restores active townsfolk, hostile creatures, fallen corpses, corpse loot, and spell timers from DOS saves.</summary>
[Level]
public class LevelSaveActorRestorer(
    AppArenaContent content,
    WorldSession session,
    LevelEntArena arena,
    LevelAiState aiState,
    LevelActorSlotIndex actorSlots,
    LevelLootStore lootStore,
    LevelMagicTimedFlags magicTimedFlags,
    LevelMagicTargetAccess magicTargets)
{
    /// <summary>Returns whether a classic in-game outdoor load during daytime respawns street townsfolk over saved slots.</summary>
    public bool ShouldRespawnDaytimeOutdoorTownsfolk(ArenaAreaKind areaKind) =>
        session.State.Carryover.PreserveClassicInGameLoadQuirks
        && session.State.Carryover.PreviousPeopleActiveCount == 0
        && areaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness
        && session.Clock.SkyTime is >= 0x0100 and <= 0x0300;

    /// <summary>Restores all active actor slots from SAVEENGN and active spell timers from the 288-byte timer block.</summary>
    public void RestoreActorsAndTimers(DosSaveSnapshot snap) => RestoreActorsAndTimers(snap, false);

    /// <summary>Restores active actor slots and spell timers, optionally skipping saved townsfolk for daytime outdoor respawn.</summary>
    public void RestoreActorsAndTimers(DosSaveSnapshot snap, bool skipTownsfolkSlots)
    {
        var slots = session.State.Save.Extras.LoadedActorSlots;
        var creatureBlock = snap.Blocks.CreatureRecords;

        if (slots != null)
        {
            var slotFrames = session.State.Carryover.ActorSlotFrames;

            for (var i = 0; i < slots.Length && i < slotFrames.Length; i++)
                slotFrames[i] = slots[i].Visual.Frame;

            var peopleCount = 0;

            if (!skipTownsfolkSlots)
            {
                for (var i = 0; i < DosActorSlotRecord.TownsfolkSlotCount && i < slots.Length; i++)
                {
                    if (slots[i].IsActive)
                    {
                        RestoreTownsfolkSlot(i, slots[i]);
                        peopleCount++;
                    }
                }
            }

            aiState.Counters.Slots.DosPeopleActiveCount = peopleCount;

            var creatureCount = 0;

            for (var c = 0; c < DosActorSlotRecord.CreatureSlotCount; c++)
            {
                var slotIdx = DosActorSlotRecord.TownsfolkSlotCount + c;

                if (slotIdx >= slots.Length || !slots[slotIdx].IsActive)
                    continue;

                if (RestoreCreatureSlot(slotIdx, slots[slotIdx], creatureBlock))
                    creatureCount++;
            }

            aiState.Counters.Slots.DosCreaturesActiveCount = creatureCount;
            aiState.Counters.Slots.LatchedNearCreatureCount = creatureCount;
        }

        LevelSaveSpellTimerCodec.ReadSpellTimers(snap.Blocks.SpellTimers, magicTimedFlags, magicTargets, actorSlots);
    }

    private void RestoreTownsfolkSlot(int slotIdx, DosActorSlotRecord slot)
    {
        var isFemale = (slot.Visual.Flags & DosActorSlotRecord.FlagFemaleTownsfolk) != 0
            || slot.Visual.GraphicsBase == DosActorSlotRecord.FemaleTownsfolkGraphicsBase;
        var flags = LevelEntFlags.Animated | (isFemale ? LevelEntFlags.Female : LevelEntFlags.None);

        if ((slot.Visual.Flags & DosActorSlotRecord.FlagBusy) != 0)
            flags |= LevelEntFlags.Busy;

        if ((slot.Visual.Flags & DosActorSlotRecord.FlagMirror) != 0)
            flags |= LevelEntFlags.Mirror;

        var npc = arena.Alloc();
        npc.Kind = LevelEntKind.Townsfolk;
        npc.Position = new(slot.Pose.X, slot.Pose.Y, (short)slot.Pose.Z);
        npc.Heading = slot.Pose.Heading & 0x01FF;
        npc.CreatureTypeId = isFemale
            ? ArenaCreatureCatalog.TownsfolkFemaleCreatureType
            : ArenaCreatureCatalog.TownsfolkMaleCreatureType;
        npc.PaletteSeed = slot.RecordOffset;
        npc.Hp = 10;
        npc.MaxHp = 10;
        npc.AnimFrame = slot.Visual.Frame;
        npc.ActorSlot = slotIdx;
        npc.Flags = flags;
        npc.IsActor = true;
    }

    private bool RestoreCreatureSlot(int slotIdx, DosActorSlotRecord slot, byte[] creatureBlock)
    {
        var recOff = slot.RecordOffset;

        if (recOff + LevelSaveCreatureCodec.CreatureRecordBytes > creatureBlock.Length)
            return false;

        var rec = creatureBlock.AsSpan(recOff, LevelSaveCreatureCodec.CreatureRecordBytes);
        var recFlags = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(LevelSaveActorRecordDecoder.RecFlags, 2));
        var isMonster = (recFlags & LevelSaveCreatureCodec.RecordFlagMonster) != 0;
        var rawHp = BinaryPrimitives.ReadInt16LittleEndian(rec.Slice(LevelSaveActorRecordDecoder.RecHp, 2));
        var maxHp = Math.Max(1, (int)BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(LevelSaveActorRecordDecoder.RecMaxHp, 2)));
        var isDead = (recFlags & LevelSaveCreatureCodec.RecordFlagDead) != 0
            || rawHp <= 0
            || slot.Visual.Sprite == DosActorSlotRecord.SpriteDying;
        var creatureTypeId = LevelSaveActorRecordDecoder.ResolveCreatureTypeId(
            rec, isMonster, session.Geography.Location.AreaKind);

        if (creatureTypeId <= 0)
            return false;

        var ent = SpawnCreatureEnt(slotIdx, slot, rec, recFlags, isMonster, isDead, creatureTypeId, rawHp, maxHp);
        AttachLootAndMagic(ent, rec, isMonster, isDead);
        RegisterRestoredCreatureCounters(slotIdx, ent, isDead);
        return true;
    }

    private EntMutIdx SpawnCreatureEnt(
        int slotIdx,
        DosActorSlotRecord slot,
        ReadOnlySpan<byte> rec,
        ushort recFlags,
        bool isMonster,
        bool isDead,
        int creatureTypeId,
        short rawHp,
        int maxHp)
    {
        var isGuard = creatureTypeId == ArenaCreatureCatalog.CityGuardCreatureType;
        var isFemale = !isMonster && rec[LevelSaveActorRecordDecoder.RecSex] != 0;
        var flags = LevelSaveActorRecordDecoder.BuildRestoredEntFlags(slot, recFlags, isMonster, isGuard, isFemale, isDead);
        var ent = arena.Alloc();
        ent.Kind = LevelEntKind.Creature;
        ent.Position = new(slot.Pose.X, slot.Pose.Y, (short)slot.Pose.Z);
        ent.Heading = slot.Pose.Heading & 0x01FF;
        ent.CreatureTypeId = creatureTypeId;
        ent.ActorLevel = rec[LevelSaveActorRecordDecoder.RecLevel];
        ent.NpcClassId = isMonster ? 0 : rec[LevelSaveActorRecordDecoder.RecClass];
        ent.Hp = rawHp;
        ent.MaxHp = maxHp;
        ent.SpellPoints = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(LevelSaveActorRecordDecoder.RecSp, 2));
        ent.GoldAmount = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(LevelSaveActorRecordDecoder.RecGold, 2));
        ent.AnimFrame = slot.Visual.Frame;
        ent.LootBagIndex = -1;
        ent.ActorSlot = slotIdx;
        ent.Flags = flags;
        ent.IsActor = true;

        HydrateRestoredComponents(ent, slot, rec, recFlags, isMonster, isDead);
        return ent;
    }

    private void HydrateRestoredComponents(
        EntMutIdx ent,
        DosActorSlotRecord slot,
        ReadOnlySpan<byte> rec,
        ushort recFlags,
        bool isMonster,
        bool isDead)
    {
        LevelAiActorHydrator.EnsureActorComponents(ent, content.Catalog);
        ent.ActorAttributes = LevelSaveActorRecordDecoder.ReadAttributes(ent.ActorAttributes, rec);
        ent.ActorIdentity = LevelSaveActorRecordDecoder.ReadIdentity(rec, isMonster);
        ent.ActorFlags = LevelSaveActorRecordDecoder.BuildRestoredBehaviorFlags(slot, recFlags, isMonster, isDead);
    }

    private void AttachLootAndMagic(EntMutIdx ent, ReadOnlySpan<byte> rec, bool isMonster, bool isDead)
    {
        LevelSaveEquipmentCodec.ReadCreatureEquipment(
            rec, content.Catalog, out var equip, out var armorRating, out var damageBonus, out var items);

        if (!isMonster)
        {
            ent.ActorEquipment = equip;
            ent.ArmorRating = armorRating;
            ent.DamageBonus = damageBonus;
        }

        AttachCorpseLootPile(ent, rec, isMonster, items);
        RestoreCreatureMagicRecord(ent, rec);

        if (!isDead && !isMonster && !aiState.ActiveFightHumanoidOutfit.Valid)
        {
            aiState.ActiveFightHumanoidOutfit = new(
                true,
                ent.NpcClassId & 0x1F,
                equip.WeaponType,
                equip.ArmorQuality,
                equip.ShieldType,
                (ent.Flags & LevelEntFlags.Female) != 0);
        }
    }

    private void AttachCorpseLootPile(EntMutIdx ent, ReadOnlySpan<byte> rec, bool isMonster, List<InventoryItem> items)
    {
        var gold = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(LevelSaveActorRecordDecoder.RecGold, 2));

        if (gold <= 0 && items.Count == 0)
            return;

        var title = LevelSaveActorRecordDecoder.ResolveCorpseTitle(content.Catalog, ent.CreatureTypeId, rec, isMonster);
        var pile = new LootPileData($"{title} Corpse", gold, 0, items)
        {
            Tile = new(ent.Position.X >> 7, ent.Position.Y >> 7),
            FloorLevel = (byte)session.Geography.Place.CurrentFloorLevel,
            PlaceKind = LevelSaveActorRecordDecoder.ResolvePilePlaceKind(
                session.Geography.Location.AreaKind, session.Geography.Place.BuildingKind),
            IsCorpse = true,
            CorpseName = title,
        };
        ent.LootBagIndex = lootStore.AddPile(pile);
    }

    private void RestoreCreatureMagicRecord(EntMutIdx ent, ReadOnlySpan<byte> rec)
    {
        var timedFlags = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(LevelSaveActorRecordDecoder.RecTimedFlags, 2));
        var shield = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(LevelSaveActorRecordDecoder.RecMagicShield, 2));
        var magicRec = magicTargets.GetOrCreateCreatureRecord(ent);
        magicRec.Derived = magicRec.Derived.WithTiers(
            rec[LevelSaveActorRecordDecoder.RecTierA1],
            rec[LevelSaveActorRecordDecoder.RecTierB],
            rec[LevelSaveActorRecordDecoder.RecTierC]);

        if (timedFlags != 0 || shield != 0)
        {
            magicRec.TimedSpellFlags = timedFlags;
            magicRec.MagicShield = shield;
            LevelMagicCreatureRecords.SyncCreatureTimedEntFlags(ent, timedFlags);
        }
    }

    private void RegisterRestoredCreatureCounters(int slotIdx, EntMutIdx ent, bool isDead)
    {
        if (slotIdx == DosActorSlotRecord.TownsfolkSlotCount)
            session.State.Carryover.DosSlot0CreatureType = LevelAiRules.GetEncounterCreatureType(ent);

        if (!isDead)
        {
            aiState.Counters.Slots.ActiveCreatureCount++;
            aiState.OccupiedSquares.Add(LevelAiRules.PackTileSquare(ent.Position.X, ent.Position.Y));
        }
    }
}
