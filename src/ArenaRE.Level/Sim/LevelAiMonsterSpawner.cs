namespace ArenaRE;

/// <summary>Spawns monster encounter packs, individual monsters with corpse loot, and activated flat creatures.</summary>
[Level]
public class LevelAiMonsterSpawner(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelEntArena arena,
    LevelLootRegistry lootRegistry,
    LevelAiSlotPool pool,
    LevelAiPlacement placement)
{
    /// <summary>Spawns <paramref name="count"/> monsters, rolling all stats and loot before placing each tile.</summary>
    public int SpawnMonsters(int monsterType, int count)
    {
        var freeSlots = pool.CountFreeCreatureSlots();

        if (freeSlots <= 0)
            return 0;

        var spawnCount = Math.Min(count, freeSlots);
        var pendingEnts = new EntMutIdx[spawnCount];
        var def = ArenaCreatureCatalog.GetCreatureFromExe(content.Catalog.Tables, monsterType);

        for (var i = 0; i < spawnCount; i++)
            pendingEnts[i] = CreatePendingMonster(monsterType, def, 0, 0);

        var spawned = 0;

        for (var i = 0; i < spawnCount; i++)
        {
            var ent = pendingEnts[i];

            if (ent == default)
                continue;

            if (!placement.TryFindFreeSquareNearPlayer(LevelAiRules.PlacementDefaultSpread, out var placeX, out var placeY))
            {
                for (var rem = i; rem < spawnCount; rem++)
                {
                    if (pendingEnts[rem] != default)
                        arena.TryDispose(pendingEnts[rem]);
                }

                break;
            }

            ent.Position = new(placeX, placeY, ent.Position.Z);
            ent.Heading = LevelCombatMath.ComputeHeading(placeX, placeY, motor.CameraPosition.X, motor.CameraPosition.Y) & 0x01C0;

            if (ent.LootBagIndex >= 0 && lootRegistry.TryGet(ent.LootBagIndex) is { } pile)
                pile.Tile = new(placeX >> 7, placeY >> 7);

            RegisterPlacedMonster(ent, def.Id, placeX, placeY);
            spawned++;
        }

        if (spawned > 0)
            placement.ClearDungeonFlats();

        return spawned;
    }

    /// <summary>Spawns a single monster Ent with rolled HP, corpse loot, light remap, and active slot registration.</summary>
    public EntMutIdx SpawnSingleMonster(int monsterType, int worldX, int worldY, bool runPlacementSearch)
    {
        var def = ArenaCreatureCatalog.GetCreatureFromExe(content.Catalog.Tables, monsterType);
        var ent = CreatePendingMonster(monsterType, def, worldX, worldY);
        var placedX = worldX;
        var placedY = worldY;

        if (runPlacementSearch
            && placement.TryFindFreeSquareNearPlayer(LevelAiRules.PlacementDefaultSpread, out var foundX, out var foundY))
        {
            placedX = foundX;
            placedY = foundY;
        }

        RegisterPlacedMonster(ent, def.Id, placedX, placedY);
        return ent;
    }

    private EntMutIdx CreatePendingMonster(int monsterType, CreatureDef def, int worldX, int worldY)
    {
        var rng = session.Rng;
        var flyerZ = ArenaCreatureRules.GetCreatureFlyerOffset(content.Catalog.Tables, monsterType);
        rng.RollCappedDice(6);

        var minHp = Math.Max(1, def.Combat.MinHp);
        var maxHp = Math.Max(minHp, def.Combat.MaxHp);
        var hp = rng.Range(minHp, maxHp + 1);
        var regen = ArenaCreatureRules.GetMonsterRegenProfile(def.Id);
        var xpValue = def.Combat.BaseXp + (uint)(ushort)(hp * def.Combat.XpPerHp);
        var corpseLootIdx = lootRegistry.CreateCorpseLoot(new(worldX, worldY, 0), def, def.Name, true);
        var ent = AllocateMonsterEnt(def, worldX, worldY, flyerZ, hp, corpseLootIdx, regen.ResurrectableOnDeath, xpValue);
        ApplyMonsterLightRemap(monsterType);
        return ent;
    }

    private void RegisterPlacedMonster(EntMutIdx ent, int creatureDefId, int placedX, int placedY)
    {
        pool.RegisterSpawnedCreature(ent, LevelAiRules.PackTileSquare(placedX, placedY), true);
        placement.InitializeSpawnedCreatureMagic(ent);

        if (creatureDefId is 0x0E or 0x16 or 0x17)
            placement.ApplyMonsterRegenerationEffect(ent, creatureDefId);
    }

    /// <summary>Clears the source wall flat, repositions <paramref name="spawnedEnt"/>, and attaches flat trigger marks.</summary>
    public void FinalizeFlatCreatureActivation(EntMutIdx spawnedEnt, int flatWorldX, int flatWorldY, byte flatId)
    {
        var tx = flatWorldX >> 7;
        var ty = flatWorldY >> 7;

        if (grid.InBounds(tx, ty))
            grid.SetWall(tx, ty, 0);

        spawnedEnt.Position = new(flatWorldX, flatWorldY, spawnedEnt.Position.Z);
        spawnedEnt.Heading = LevelCombatMath.ComputeHeading(
            flatWorldX, flatWorldY, motor.CameraPosition.X, motor.CameraPosition.Y) & 0x01C0;
        pool.EnsureActorComponents(spawnedEnt);

        if ((spawnedEnt.Flags & LevelEntFlags.Humanoid) != 0
            && grid.Meta.AreaKind != ArenaAreaKind.City
            && grid.Meta.AreaKind != ArenaAreaKind.Interior)
        {
            spawnedEnt.Flags &= ~LevelEntFlags.Female;
            var id = spawnedEnt.ActorIdentity;
            id.Sex = 0;
            spawnedEnt.ActorIdentity = id;
        }

        var savedFlat = session.State.Carryover.FlatCreatureNumber != 0
            ? session.State.Carryover.FlatCreatureNumber
            : flatId;
        session.State.Carryover.SavedFlatCreatureByte = savedFlat;

        var origin = spawnedEnt.ActorSpawnOrigin;
        origin.FlatSourceTileKey = LevelAiRules.PackTileSquare(flatWorldX, flatWorldY);
        origin.FlatSourceByte = savedFlat;
        spawnedEnt.ActorSpawnOrigin = origin;
        placement.AttachFlatCreatureItem(spawnedEnt, flatWorldX, flatWorldY);
    }

    private EntMutIdx AllocateMonsterEnt(
        CreatureDef def,
        int worldX,
        int worldY,
        int flyerZ,
        int hp,
        int corpseLootIdx,
        bool resurrectable,
        uint xpValue)
    {
        var flags = LevelEntFlags.Hostile | LevelEntFlags.Animated | LevelEntFlags.Solid | LevelEntFlags.Alerted;

        if (def.Traits.SeeInvisible)
            flags |= LevelEntFlags.SeeInvisible;

        if (def.Traits.IsUndead)
            flags |= LevelEntFlags.Undead;

        if (flyerZ != 0)
            flags |= LevelEntFlags.Flying;

        if (resurrectable)
            flags |= LevelEntFlags.Resurrectable;

        var ent = arena.Alloc();
        ent.Kind = LevelEntKind.Creature;
        ent.Position = new(worldX, worldY, flyerZ);
        ent.Heading = LevelCombatMath.ComputeHeading(worldX, worldY, motor.CameraPosition.X, motor.CameraPosition.Y) & 0x01C0;
        ent.CreatureTypeId = def.Id;
        ent.ActorLevel = def.Combat.Level;
        ent.Hp = hp;
        ent.MaxHp = hp;
        ent.LootBagIndex = corpseLootIdx;
        ent.Flags = flags;
        ent.IsActor = true;
        ent.ActorFlags = ActorBehaviorFlags.IsActiveSlot;
        ent.ActorAttributes = new()
        {
            Speed = def.Attrs.Spd,
            Strength = def.Attrs.Str,
            Agility = def.Attrs.Agi,
            SpellFlags = def.Attrs.SpellFlags,
        };
        ent.ActorIdentity = new() { XpValue = xpValue };
        ent.ActorEquipment = default;
        ent.ActorBehavior = default;
        ent.ActorSpawnOrigin = default;
        ent.InnateSpells = def.Traits.SpecialSpells;
        return ent;
    }

    private void ApplyMonsterLightRemap(int monsterType)
    {
        session.State.Carryover.Render.LastLoadedMonsterSpriteTypeId = (byte)Math.Clamp(monsterType, 0, 255);

        if (monsterType == 12)
        {
            session.State.Carryover.Render.ActiveLightTableRemapPrimary = 0x9E;
            session.State.Carryover.Render.ActiveLightTableRemapSecondary = 0x9E;
            session.State.Carryover.Render.ActiveLightTableRow15OddByte = 0;
        }
        else if (monsterType == 15)
        {
            session.State.Carryover.Render.ActiveLightTableRemapPrimary = 0x9E;
            session.State.Carryover.Render.ActiveLightTableRemapSecondary = 0x9F;
            session.State.Carryover.Render.ActiveLightTableRow15OddByte = 0;
        }
    }
}
