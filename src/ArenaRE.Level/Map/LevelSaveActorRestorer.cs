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
    private const int RecRaceOrType = 0x0004;
    private const int RecClass = 0x0005;
    private const int RecLevel = 0x0006;
    private const int RecSex = 0x0007;
    private const int RecPortrait = 0x0008;
    private const int RecName = 0x0009;
    private const int RecAttrs = 0x0029;
    private const int RecHp = 0x0059;
    private const int RecMaxHp = 0x005B;
    private const int RecTierA1 = 0x0060;
    private const int RecTierB = 0x0062;
    private const int RecTierC = 0x0064;
    private const int RecSp = 0x0066;
    private const int RecFace = 0x006B;
    private const int RecGold = 0x0407;
    private const int RecXp = 0x0409;
    private const int RecFlags = 0x040D;
    private const int RecTimedFlags = 0x041A;
    private const int RecMagicShield = 0x041C;

    /// <summary>Restores all active actor slots from SAVEENGN and active spell timers from the 288-byte timer block.</summary>
    public void RestoreActorsAndTimers(DosSaveSnapshot snap)
    {
        var slots = session.State.Save.Extras.LoadedActorSlots;
        var creatureBlock = snap.Blocks.CreatureRecords;

        if (slots != null)
        {
            var peopleCount = 0;

            for (var i = 0; i < DosActorSlotRecord.TownsfolkSlotCount && i < slots.Length; i++)
            {
                if (slots[i].IsActive)
                {
                    RestoreTownsfolkSlot(i, slots[i]);
                    peopleCount++;
                }
            }

            aiState.Counters.DosPeopleActiveCount = peopleCount;

            var creatureCount = 0;

            for (var c = 0; c < DosActorSlotRecord.CreatureSlotCount; c++)
            {
                var slotIdx = DosActorSlotRecord.TownsfolkSlotCount + c;

                if (slotIdx >= slots.Length || !slots[slotIdx].IsActive)
                    continue;

                if (RestoreCreatureSlot(slotIdx, slots[slotIdx], creatureBlock))
                    creatureCount++;
            }

            aiState.Counters.DosCreaturesActiveCount = creatureCount;
            aiState.Counters.LatchedNearCreatureCount = creatureCount;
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
        var recFlags = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(RecFlags, 2));
        var isMonster = (recFlags & LevelSaveCreatureCodec.RecordFlagMonster) != 0;
        var rawHp = BinaryPrimitives.ReadInt16LittleEndian(rec.Slice(RecHp, 2));
        var maxHp = Math.Max(1, (int)BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(RecMaxHp, 2)));
        var isDead = (recFlags & LevelSaveCreatureCodec.RecordFlagDead) != 0
            || rawHp <= 0
            || slot.Visual.Sprite == DosActorSlotRecord.SpriteDying;
        var creatureTypeId = ResolveCreatureTypeId(rec, isMonster);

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
        var isFemale = !isMonster && rec[RecSex] != 0;
        var flags = BuildRestoredEntFlags(slot, recFlags, isMonster, isGuard, isFemale, isDead);
        var ent = arena.Alloc();
        ent.Kind = LevelEntKind.Creature;
        ent.Position = new(slot.Pose.X, slot.Pose.Y, (short)slot.Pose.Z);
        ent.Heading = slot.Pose.Heading & 0x01FF;
        ent.CreatureTypeId = creatureTypeId;
        ent.ActorLevel = rec[RecLevel];
        ent.NpcClassId = isMonster ? 0 : rec[RecClass];
        ent.Hp = rawHp;
        ent.MaxHp = maxHp;
        ent.SpellPoints = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(RecSp, 2));
        ent.GoldAmount = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(RecGold, 2));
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
        var attrs = ent.ActorAttributes;
        attrs.Strength = rec[RecAttrs];
        attrs.Intel = rec[RecAttrs + 1];
        attrs.Willpower = rec[RecAttrs + 2];
        attrs.Agility = rec[RecAttrs + 3];
        attrs.Speed = rec[RecAttrs + 4];
        ent.ActorAttributes = attrs;

        ent.ActorIdentity = new()
        {
            RaceIndex = isMonster ? (byte)0 : rec[RecRaceOrType],
            Sex = isMonster ? (byte)0 : rec[RecSex],
            PortraitId = rec[RecPortrait],
            FaceIndex = rec[RecFace],
            XpValue = BinaryPrimitives.ReadUInt32LittleEndian(rec.Slice(RecXp, 4)),
        };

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

        ent.ActorFlags = bhFlags;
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

        var gold = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(RecGold, 2));

        if (gold > 0 || items.Count > 0)
        {
            var title = ResolveCorpseTitle(ent, rec, isMonster);
            var pile = new LootPileData($"{title} Corpse", gold, 0, items)
            {
                Tile = new(ent.Position.X >> 7, ent.Position.Y >> 7),
                FloorLevel = (byte)session.Geography.Place.CurrentFloorLevel,
                PlaceKind = ResolvePilePlaceKind(),
                IsCorpse = true,
                CorpseName = title,
            };
            ent.LootBagIndex = lootStore.AddPile(pile);
        }

        var timedFlags = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(RecTimedFlags, 2));
        var shield = BinaryPrimitives.ReadUInt16LittleEndian(rec.Slice(RecMagicShield, 2));
        var magicRec = magicTargets.GetOrCreateCreatureRecord(ent);
        magicRec.Derived = magicRec.Derived.WithTiers(rec[RecTierA1], rec[RecTierB], rec[RecTierC]);

        if (timedFlags != 0 || shield != 0)
        {
            magicRec.TimedSpellFlags = timedFlags;
            magicRec.MagicShield = shield;
            LevelMagicCreatureRecords.SyncCreatureTimedEntFlags(ent, timedFlags);
        }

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

    private void RegisterRestoredCreatureCounters(int slotIdx, EntMutIdx ent, bool isDead)
    {
        if (slotIdx == DosActorSlotRecord.TownsfolkSlotCount)
            aiState.Counters.DosSlot0CreatureType = LevelAiRules.GetEncounterCreatureType(ent);

        if (!isDead)
        {
            aiState.Counters.ActiveCreatureCount++;
            aiState.OccupiedSquares.Add(LevelAiRules.PackTileSquare(ent.Position.X, ent.Position.Y));
        }
    }

    private int ResolveCreatureTypeId(ReadOnlySpan<byte> rec, bool isMonster)
    {
        if (isMonster)
            return rec[RecRaceOrType];

        var cls = rec[RecClass];

        if (cls == LevelAiRules.GuardClassByte && session.Geography.Location.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Interior)
            return ArenaCreatureCatalog.CityGuardCreatureType;

        return ArenaCreatureCatalog.FirstHumanoidCreatureType + (cls & 0x1F);
    }

    private static LevelEntFlags BuildRestoredEntFlags(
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

    private string ResolveCorpseTitle(EntMutIdx ent, ReadOnlySpan<byte> rec, bool isMonster)
    {
        if (isMonster)
            return ArenaCreatureCatalog.GetCreatureFromExe(content.Catalog.Tables, ent.CreatureTypeId).Name;

        var name = Encoding.ASCII.GetString(rec.Slice(RecName, 31));
        var nul = name.IndexOf('\0');

        if (nul >= 0)
            name = name[..nul];

        return string.IsNullOrWhiteSpace(name) ? "Enemy" : name.Trim();
    }

    private PilePlaceKind ResolvePilePlaceKind() => session.Geography.Location.AreaKind switch
    {
        ArenaAreaKind.Wilderness => PilePlaceKind.Wilderness,
        ArenaAreaKind.Interior => session.Geography.Place.BuildingKind == WorldGeography.BuildingKindPalace
            ? PilePlaceKind.BuildingKind1
            : PilePlaceKind.BuildingOther,
        _ => PilePlaceKind.Outdoors,
    };
}
