namespace ArenaRE;

/// <summary>Spawns humanoid class enemy encounters and city guards using rolled templates and equipment.</summary>
[Level]
public class LevelAiHumanoidSpawner(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelEntArena arena,
    LevelAiState state,
    LevelAiSlotPool pool,
    LevelAiHumanoidBuilder builder,
    LevelAiPlacement placement)
{
    /// <summary>Spawns <paramref name="count"/> humanoid class opponents and returns the last spawned Ent.</summary>
    public int SpawnHumanoidEnemy(
        int creatureTypeId, int level, int count, bool forceMale, out EntMutIdx lastSpawned)
    {
        lastSpawned = default;

        if (count <= 0)
            return 0;

        var freeSlots = pool.CountFreeCreatureSlots();

        if (freeSlots <= 0)
            return 0;

        var wasEmptyBeforeSpawn = state.Counters.DosCreaturesActiveCount == 0;
        var spawnCount = Math.Min(count, freeSlots);
        var rng = session.Rng;
        var classIdx = creatureTypeId < 0
            ? builder.RollNpcClassByte(rng) & 0x1F
            : Math.Clamp(creatureTypeId, ArenaCreatureCatalog.FirstHumanoidCreatureType,
                ArenaCreatureCatalog.LastHumanoidCreatureType) - ArenaCreatureCatalog.FirstHumanoidCreatureType;
        var template = builder.BuildHumanoidTemplate(classIdx, level, rng);
        var effectiveSex = forceMale ? (byte)0 : template.Stats.Sex;
        var goldPerActor = new int[spawnCount];
        goldPerActor[0] = builder.RollCreatureGold(template.Stats.ClassByte, rng);
        var equipRoll = builder.EquipNpcStats(template.Stats.ClassByte, template.Stats.Level, rng);

        for (var c = 1; c < spawnCount; c++)
            goldPerActor[c] = builder.RollCreatureGold(template.Stats.ClassByte, rng);

        var spawned = 0;

        for (var i = 0; i < spawnCount; i++)
        {
            if (!placement.TryFindFreeSquareNearPlayer(LevelAiRules.PlacementDefaultSpread, out var placeX, out var placeY))
                break;

            lastSpawned = AllocateHumanoidEnt(
                template, equipRoll, effectiveSex, goldPerActor[i], placeX, placeY, wasEmptyBeforeSpawn);
            pool.RegisterSpawnedCreature(lastSpawned, LevelAiRules.PackTileSquare(placeX, placeY), false);
            spawned++;
        }

        if (spawned > 0)
        {
            if (wasEmptyBeforeSpawn)
            {
                state.ActiveFightHumanoidOutfit = new(
                    true,
                    template.Stats.ClassByte & 0x1F,
                    equipRoll.Equipment.WeaponType,
                    equipRoll.Equipment.ArmorQuality,
                    equipRoll.Equipment.ShieldType,
                    effectiveSex != 0);
            }

            placement.ClearDungeonFlats();
        }

        return spawned;
    }

    /// <summary>Spawns one city guard for <paramref name="settlementSize"/> (0=City, 1=Town, 2=Village).</summary>
    public EntMutIdx SpawnCityGuard(int settlementSize)
    {
        if (pool.CountFreeCreatureSlots() <= 0)
            return default;

        var clampedSize = Math.Clamp(settlementSize, 0, 2);
        var rng = session.Rng;
        var rank = builder.RollGuardRank(rng);
        var level = builder.RollGuardLevel(clampedSize, rank, rng);
        return SpawnCityGuardWithRankAndLevel(clampedSize, rank, level);
    }

    /// <summary>Rolls 1..3 city guards of shared rank and level and spawns them near the player.</summary>
    public int SpawnGuards()
    {
        pool.CalmPeople();
        var settlementSize = Math.Clamp(session.Geography.Location.LocationKind, 0, 2);
        var rng = session.Rng;
        var rank = builder.RollGuardRank(rng);
        var level = builder.RollGuardLevel(settlementSize, rank, rng);
        var guardCount = Math.Min(rng.RollExclusive(3) + 1, pool.CountFreeCreatureSlots());
        var spawned = 0;

        for (var i = 0; i < guardCount; i++)
        {
            if (SpawnCityGuardWithRankAndLevel(settlementSize, rank, level).IsAlive)
                spawned++;
        }

        return spawned;
    }

    private EntMutIdx SpawnCityGuardWithRankAndLevel(int settlementSize, int rank, int level)
    {
        if (!placement.TryFindFreeSquareNearPlayer(LevelAiRules.PlacementDefaultSpread, out var placeX, out var placeY))
            return default;

        var rng = session.Rng;
        var guardAttrs = builder.ReadGuardAttributes(settlementSize, rank);
        var hitDie = builder.GetClassHitDie(LevelAiRules.GuardClassByte & 0x1F);
        var maxHp = LevelAiRules.RollNpcHitPoints(level, hitDie, rng);
        var equipRoll = builder.EquipGuardStats(rank, rng);
        var xpValue = LevelAiRules.ComputeNpcXpValue(
            LevelAiRules.GuardClassByte, level, content.Catalog.Tables.Encounters.NpcXpMultipliers);

        var ent = arena.Alloc();
        ent.Kind = LevelEntKind.Creature;
        ent.Position = new(placeX, placeY, 0);
        ent.Heading = LevelCombatMath.ComputeHeading(placeX, placeY, motor.CameraPosition.X, motor.CameraPosition.Y) & 0x01C0;
        ent.CreatureTypeId = ArenaCreatureCatalog.CityGuardCreatureType;
        ent.ActorLevel = level;
        ent.NpcClassId = LevelAiRules.GuardClassByte;
        ent.Hp = maxHp;
        ent.MaxHp = maxHp;
        ent.ArmorRating = equipRoll.ArmorRating;
        ent.DamageBonus = equipRoll.DamageBonus;
        ent.AiState = Math.Clamp(rank, 0, 2);
        ent.Flags = LevelEntFlags.Guard
            | LevelEntFlags.Hostile
            | LevelEntFlags.Humanoid
            | LevelEntFlags.Animated
            | LevelEntFlags.Solid
            | LevelEntFlags.Alerted;
        ent.IsActor = true;
        ent.ActorFlags = ActorBehaviorFlags.IsActiveSlot;
        ent.ActorAttributes = BuildAttributes(guardAttrs);
        ent.ActorIdentity = new()
        {
            RaceIndex = (byte)Math.Clamp(session.Geography.Location.ProvinceIndex, 0, 7),
            XpValue = xpValue,
        };
        ent.ActorEquipment = equipRoll.Equipment;
        ent.ActorBehavior = default;
        ent.ActorSpawnOrigin = default;

        pool.RegisterSpawnedCreature(ent, LevelAiRules.PackTileSquare(placeX, placeY), false);
        return ent;
    }

    private static ActorAttributes BuildAttributes(byte[] attrs) => new()
    {
        Strength = attrs[0],
        Intel = attrs[1],
        Willpower = attrs[2],
        Agility = attrs[3],
        Speed = attrs[4],
    };

    private EntMutIdx AllocateHumanoidEnt(
        in HumanoidTemplate template,
        in HumanoidEquipRoll equipRoll,
        byte effectiveSex,
        int gold,
        int placeX,
        int placeY,
        bool wasEmptyBeforeSpawn)
    {
        var stats = template.Stats;
        var ent = arena.Alloc();
        ent.Kind = LevelEntKind.Creature;
        ent.Position = new(placeX, placeY, 0);
        ent.Heading = LevelCombatMath.ComputeHeading(placeX, placeY, motor.CameraPosition.X, motor.CameraPosition.Y) & 0x01C0;
        ent.CreatureTypeId = ArenaCreatureCatalog.FirstHumanoidCreatureType + (stats.ClassByte & 0x1F);
        ent.ActorLevel = stats.Level;
        ent.NpcClassId = stats.ClassByte;
        ent.Hp = stats.MaxHp;
        ent.MaxHp = stats.MaxHp;
        ent.SpellPoints = stats.CurrentSp;
        ent.ArmorRating = equipRoll.ArmorRating;
        ent.DamageBonus = equipRoll.DamageBonus;
        ent.GoldAmount = gold;
        ent.AiState = 0;
        ent.AttackCooldown = 0;
        ent.Flags = LevelEntFlags.Hostile
            | LevelEntFlags.Animated
            | LevelEntFlags.Solid
            | LevelEntFlags.Humanoid
            | LevelEntFlags.Alerted
            | (effectiveSex != 0 ? LevelEntFlags.Female : LevelEntFlags.None);
        ent.IsActor = true;
        ent.ActorFlags = ActorBehaviorFlags.IsActiveSlot
            | (wasEmptyBeforeSpawn ? ActorBehaviorFlags.HasDrawnWeaponLayer : ActorBehaviorFlags.None);
        ent.ActorAttributes = template.Attributes;
        ent.ActorIdentity = new()
        {
            RaceIndex = stats.RaceIndex,
            PortraitId = stats.PortraitId,
            FaceIndex = stats.FaceIndex,
            Sex = effectiveSex,
            XpValue = template.XpValue,
        };
        ent.ActorEquipment = equipRoll.Equipment;
        ent.ActorBehavior = default;
        ent.ActorSpawnOrigin = default;
        return ent;
    }
}
