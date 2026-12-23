namespace ArenaRE;

/// <summary>Spawns humanoid class enemy encounters and city guards using rolled templates and equipment.</summary>
[Level]
public class LevelAiHumanoidSpawner(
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

        var wasEmptyBeforeSpawn = state.Counters.Slots.DosCreaturesActiveCount == 0;
        var spawnCount = Math.Min(count, freeSlots);
        var rng = session.Rng;
        var classIdx = creatureTypeId < 0
            ? builder.RollNpcClassByte(rng) & 0x1F
            : Math.Clamp(creatureTypeId, ArenaCreatureCatalog.FirstHumanoidCreatureType,
                ArenaCreatureCatalog.LastHumanoidCreatureType) - ArenaCreatureCatalog.FirstHumanoidCreatureType;
        var template = builder.BuildHumanoidTemplate(classIdx, level, rng, true);
        placement.ApplyHumanoidPortraitRngWallSideEffect();
        var effectiveSex = forceMale ? (byte)0 : template.Stats.Sex;
        var goldPerActor = new int[spawnCount];
        goldPerActor[0] = builder.RollCreatureGold(template.Stats.ClassByte, rng);
        var equipRoll = builder.EquipNpcStats(
            template.Stats.ClassByte, template.Stats.Level, rng, placement.ReadCreatureSegmentByte);

        for (var c = 1; c < spawnCount; c++)
            goldPerActor[c] = builder.RollCreatureGold(template.Stats.ClassByte, rng);

        var spawned = PlaceHumanoidGroup(
            in template, in equipRoll, effectiveSex, goldPerActor, wasEmptyBeforeSpawn, out lastSpawned);

        if (spawned > 0)
        {
            if (wasEmptyBeforeSpawn)
                LatchActiveFightOutfit(template.Stats.ClassByte & 0x1F, equipRoll.Equipment, effectiveSex != 0);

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
        session.State.Flags.CharSheetPointsOffered = false;
        var template = builder.BuildHumanoidTemplate(LevelAiRules.GuardClassByte & 0x1F, level, rng, false);
        placement.ApplyHumanoidPortraitRngWallSideEffect();
        var equipRoll = builder.EquipGuardStats(rank, rng);
        var guardAttrs = builder.ReadGuardAttributes(clampedSize, rank);

        if (!placement.TryFindFreeSquareNearPlayer(LevelAiRules.PlacementDefaultSpread, out var placeX, out var placeY))
            return default;

        return AllocateGuardEnt(in template, in equipRoll, guardAttrs, rank, placeX, placeY);
    }

    /// <summary>Rolls 1..3 city guards of shared rank and level and spawns them near the player.</summary>
    public int SpawnGuards()
    {
        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~LevelClockRules.GameFlagClearOnEncounter);
        pool.CalmPeople();
        var wasEmptyBeforeSpawn = state.Counters.Slots.DosCreaturesActiveCount == 0;
        var settlementSize = Math.Clamp(session.Geography.Location.LocationKind, 0, 2);
        var rng = session.Rng;
        var rank = builder.RollGuardRank(rng);
        var level = builder.RollGuardLevel(settlementSize, rank, rng);
        session.State.Flags.CharSheetPointsOffered = false;
        var guardCount = rng.RollExclusive(3) + 1;
        var templates = new HumanoidTemplate[guardCount];
        var equips = new HumanoidEquipRoll[guardCount];

        for (var i = 0; i < guardCount; i++)
        {
            templates[i] = builder.BuildHumanoidTemplate(LevelAiRules.GuardClassByte & 0x1F, level, rng, false);
            placement.ApplyHumanoidPortraitRngWallSideEffect();
            equips[i] = builder.EquipGuardStats(rank, rng);
        }

        if (wasEmptyBeforeSpawn && guardCount > 0)
            LatchActiveFightOutfit(LevelAiRules.GuardClassByte & 0x1F, equips[0].Equipment, templates[0].Stats.Sex != 0);

        var guardAttrs = builder.ReadGuardAttributes(settlementSize, rank);
        var spawned = 0;

        for (var i = 0; i < guardCount; i++)
        {
            if (pool.CountFreeCreatureSlots() <= 0)
                break;

            if (!placement.TryFindFreeSquareNearPlayer(LevelAiRules.PlacementDefaultSpread, out var placeX, out var placeY))
                break;

            if (AllocateGuardEnt(in templates[i], in equips[i], guardAttrs, rank, placeX, placeY).IsAlive)
                spawned++;
        }

        return spawned;
    }

    private int PlaceHumanoidGroup(
        in HumanoidTemplate template,
        in HumanoidEquipRoll equipRoll,
        byte effectiveSex,
        int[] goldPerActor,
        bool wasEmptyBeforeSpawn,
        out EntMutIdx lastSpawned)
    {
        lastSpawned = default;
        var spawned = 0;

        for (var i = 0; i < goldPerActor.Length; i++)
        {
            if (!placement.TryFindFreeSquareNearPlayer(LevelAiRules.PlacementDefaultSpread, out var placeX, out var placeY))
                break;

            lastSpawned = AllocateHumanoidEnt(
                template, equipRoll, effectiveSex, goldPerActor[i], placeX, placeY, wasEmptyBeforeSpawn);
            pool.RegisterSpawnedCreature(lastSpawned, LevelAiRules.PackTileSquare(placeX, placeY), false);
            placement.InitializeSpawnedCreatureMagic(lastSpawned);
            spawned++;
        }

        return spawned;
    }

    private void LatchActiveFightOutfit(int classIdx, in ActorEquipment equip, bool isFemale) =>
        state.ActiveFightHumanoidOutfit = new(
            true, classIdx, equip.WeaponType, equip.ArmorQuality, equip.ShieldType, isFemale);

    private EntMutIdx AllocateGuardEnt(
        in HumanoidTemplate template,
        in HumanoidEquipRoll equipRoll,
        byte[] guardAttrs,
        int rank,
        int placeX,
        int placeY)
    {
        var stats = template.Stats;
        var ent = arena.Alloc();
        ent.Kind = LevelEntKind.Creature;
        ent.Position = new(placeX, placeY, 0);
        ent.Heading = LevelCombatMath.ComputeHeading(placeX, placeY, motor.CameraPosition.X, motor.CameraPosition.Y) & 0x01C0;
        ent.CreatureTypeId = ArenaCreatureCatalog.CityGuardCreatureType;
        ent.ActorLevel = stats.Level;
        ent.NpcClassId = LevelAiRules.GuardClassByte;
        ent.Hp = stats.MaxHp;
        ent.MaxHp = stats.MaxHp;
        ent.SpellPoints = stats.CurrentSp;
        ent.ArmorRating = equipRoll.ArmorRating;
        ent.DamageBonus = equipRoll.DamageBonus;
        ent.AiState = Math.Clamp(rank, 0, 2);
        ent.Flags = LevelEntFlags.Guard
            | LevelEntFlags.Hostile
            | LevelEntFlags.Humanoid
            | LevelEntFlags.Animated
            | LevelEntFlags.Solid
            | LevelEntFlags.Alerted
            | (stats.Sex != 0 ? LevelEntFlags.Female : LevelEntFlags.None);
        ent.IsActor = true;
        ent.ActorFlags = ActorBehaviorFlags.IsActiveSlot;
        ent.ActorAttributes = BuildGuardAttributes(guardAttrs, template.Attributes);
        ent.ActorIdentity = new()
        {
            RaceIndex = (byte)Math.Clamp(session.Geography.Location.ProvinceIndex, 0, 7),
            PortraitId = stats.PortraitId,
            FaceIndex = stats.FaceIndex,
            Sex = stats.Sex,
            XpValue = template.XpValue,
        };
        ent.ActorEquipment = equipRoll.Equipment;
        ent.ActorBehavior = default;
        ent.ActorSpawnOrigin = default;

        pool.RegisterSpawnedCreature(ent, LevelAiRules.PackTileSquare(placeX, placeY), false);
        placement.InitializeSpawnedCreatureMagic(ent);
        return ent;
    }

    private static ActorAttributes BuildGuardAttributes(byte[] attrs, ActorAttributes derivedSource) => new()
    {
        Strength = attrs[0],
        Intel = attrs[1],
        Willpower = attrs[2],
        Agility = attrs[3],
        Speed = attrs[4],
        CombatStrength = derivedSource.Strength,
        CombatAgility = derivedSource.Agility,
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
