namespace ArenaRE;

/// <summary>Spawns and removes elemental spell bolts, Light Ball missiles, and caster hand flat selections.</summary>
[Level]
public class LevelMagicProjectileSpawner(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelEntArena arena,
    LevelProjectileSlotIndex projectileSlots,
    LevelSoundQueue sounds,
    LevelMagicState state,
    LevelMagicProjectilePool pool)
{
    /// <summary>Selects the elemental missile flat index and caster hand animation CFA filename for <paramref name="spell"/>.</summary>
    public MagicHandAnimChoice LoadCastHandsAndSelectFlat(
        SpellDefinition spell, bool isCreature, ushort initialDelayPlusOne)
    {
        var elem = spell.Element;
        byte flatBase = 0;
        var delayPlusOne = initialDelayPlusOne;
        var handFile = string.Empty;

        if (elem < 5)
        {
            delayPlusOne = 1;
            var handNames = content.Catalog.Tables.Magic.ElementHandNames;

            if (elem < handNames.Length)
                handFile = handNames[elem];

            if (!isCreature)
            {
                if (!string.IsNullOrEmpty(handFile)
                    && content.Archive.TryReadAllBytes(handFile, out var cfaBytes)
                    && cfaBytes.Length > 0x0B
                    && cfaBytes[0x0B] > 0)
                {
                    delayPlusOne = cfaBytes[0x0B];
                }

                state.Events.RaisePlayerSpellCast(elem);
            }

            var randomBit = session.Rng.Next() & 1;
            var flats = content.Catalog.Tables.Magic.ElementMissileFlats;
            var flatIdx = (elem << 2) + (randomBit << 1) + 1;
            flatBase = flatIdx < flats.Length ? flats[flatIdx] : (byte)(elem * 4 + randomBit * 2 + 1);
        }
        else if (!isCreature)
            state.Events.RaisePlayerSpellCast(elem);

        return new(flatBase, delayPlusOne, handFile);
    }

    /// <summary>Launches a glowing Light Ball projectile ahead of the player.</summary>
    public EntMutIdx? LaunchLightMissile(int radiusHi)
    {
        if (pool.ActiveProjectileCount >= LevelMagicConstants.MaxProjectileSlots)
            return null;

        var radius = (ushort)((radiusHi << 8) + 0x64);
        var heading = motor.Heading & 0x01FF;
        var headingX2 = (ushort)(heading << 1);
        var pos = new Vec3i(motor.Position.X, motor.Position.Y, Math.Max(12, motor.Position.Z >> 1));
        var lightSlot = pool.AddLight(pos.X, pos.Y, radius);
        var trig = content.Catalog.TrigTables;

        var proj = arena.Alloc();
        proj.Kind = LevelEntKind.Projectile;
        proj.Position = pos;
        proj.Velocity = LevelMagicRules.ComputeProjectileVelocity(trig.Sine, trig.Cosine, headingX2);
        proj.Heading = heading;
        proj.FlatIndex = LevelMagicConstants.LightMissileFlat;
        proj.SpellId = 0;
        proj.AnimTimer = LevelMagicConstants.DefaultProjectileLife;
        proj.LightRadius = radius;
        proj.Flags = LevelEntFlags.EmitsLight | LevelEntFlags.ProjectileFromPlayer;
        proj.ProjectileFlight = new(
            -1,
            0,
            LevelMagicConstants.DefaultProjectileLife,
            LevelMagicConstants.LightMissileFlat,
            headingX2,
            lightSlot,
            ProjectileFlightFlags.IsLightMissile,
            default);
        proj.IsProjectile = true;
        AssignProjectileSlot(proj);
        pool.ActiveProjectileCount++;
        sounds.EnqueueSpatial("SLOWBALL.VOC", pos, 0.85f, LevelSoundQueue.AutoPriority, 7, 0);
        return proj;
    }

    /// <summary>Launches an elemental spell bolt for cast record <paramref name="castSlot"/>.</summary>
    public EntMutIdx? LaunchSpellProjectile(
        int castSlot, bool isCreature, Vec3i origin, int heading, ushort initialDelayPlusOne)
    {
        if ((uint)castSlot >= LevelMagicConstants.CastRecordCount
            || pool.ActiveProjectileCount >= LevelMagicConstants.MaxProjectileSlots)
        {
            return null;
        }

        var castRec = state.CastRecords[castSlot];
        var choice = LoadCastHandsAndSelectFlat(castRec.Spell, isCreature, initialDelayPlusOne);
        var flightFlat = (byte)(choice.FlatBase + LevelMagicConstants.FlightFlatOffset);
        var headingNorm = heading & 0x01FF;
        var headingX2 = (ushort)(headingNorm << 1);
        var startPos = new Vec3i(origin.X, origin.Y, -((-origin.Z) >> 1));
        var lightSlot = pool.AddLight(startPos.X, startPos.Y, LevelMagicConstants.SpellLightRadius);
        var proj = AllocateSpellProjectileEnt(castRec, isCreature, startPos, headingNorm, headingX2, flightFlat);
        var hasLaunchPreBucket = isCreature && choice.DelayPlusOne <= 1;

        if (hasLaunchPreBucket)
        {
            var casterSlot = !castRec.Caster.IsPlayer
                && castRec.Caster.Actor.IsAlive
                && castRec.Caster.Actor.HasActorSlot
                ? castRec.Caster.Actor.ActorSlot
                : -1;
            proj.LaunchOrigin = new(new(startPos.X >> 7, startPos.Y >> 7), casterSlot);
        }

        proj.ProjectileFlight = new(
            castSlot,
            choice.DelayPlusOne > 0 ? (ushort)(choice.DelayPlusOne - 1) : (ushort)0,
            LevelMagicConstants.DefaultProjectileLife,
            flightFlat,
            headingX2,
            lightSlot,
            BuildFlightFlags(castRec.Flags, isCreature, hasLaunchPreBucket),
            castRec);
        AssignProjectileSlot(proj);
        pool.ActiveProjectileCount++;
        sounds.EnqueueSpatial("SLOWBALL.VOC", startPos, 0.90f, LevelSoundQueue.AutoPriority, 7, 0);
        return proj;
    }

    private EntMutIdx AllocateSpellProjectileEnt(
        in MagicCastSnapshot castRec,
        bool isCreature,
        Vec3i startPos,
        int headingNorm,
        ushort headingX2,
        byte flightFlat)
    {
        var trig = content.Catalog.TrigTables;
        var proj = arena.Alloc();
        proj.Kind = LevelEntKind.Projectile;
        proj.Position = startPos;
        proj.Velocity = LevelMagicRules.ComputeProjectileVelocity(trig.Sine, trig.Cosine, headingX2);
        proj.Heading = headingNorm;
        proj.FlatIndex = flightFlat;
        proj.SpellId = castRec.SpellId;
        proj.AnimTimer = LevelMagicConstants.DefaultProjectileLife;
        proj.LightRadius = LevelMagicConstants.SpellLightRadius;
        proj.Flags = LevelEntFlags.EmitsLight | (isCreature ? LevelEntFlags.Hostile : LevelEntFlags.ProjectileFromPlayer);
        proj.IsProjectile = true;
        return proj;
    }

    /// <summary>Assigns a managed slot to a newly spawned projectile, or disposes it if all slots are occupied.</summary>
    public void AdoptManagedProjectile(EntMutIdx proj)
    {
        if (proj.HasProjectileSlot)
            return;

        if (pool.ActiveProjectileCount < LevelMagicConstants.MaxProjectileSlots && projectileSlots.TryFindFirstFree(out var slot))
        {
            proj.ProjectileSlot = slot;
            pool.ActiveProjectileCount++;
            return;
        }

        arena.TryDispose(proj);
    }

    /// <summary>Frees a managed projectile's dynamic light, releases any non-detonating cast record, and disposes its Ent.</summary>
    public void RemoveProjectile(EntMutIdx proj, ProjectileFlight flight)
    {
        if (!flight.IsArrow
            && (flight.Flags & ProjectileFlightFlags.IsDetonating) == 0
            && (uint)flight.CastSlot < (uint)state.CastRecords.Length)
        {
            state.CastRecords[flight.CastSlot].Flags =
                (ushort)(state.CastRecords[flight.CastSlot].Flags & ~LevelMagicConstants.CastFlagInUse);
        }

        if (flight.LightSlot >= 0)
            pool.FreeLight(flight.LightSlot);

        pool.ActiveProjectileCount = Math.Max(0, pool.ActiveProjectileCount - 1);
        arena.TryDispose(proj);
    }

    private void AssignProjectileSlot(EntMutIdx proj)
    {
        if (projectileSlots.TryFindFirstFree(out var slot))
            proj.ProjectileSlot = slot;
    }

    private static ProjectileFlightFlags BuildFlightFlags(ushort castFlags, bool isCreature, bool hasLaunchPreBucket)
    {
        var flightFlags = ProjectileFlightFlags.None;

        if ((castFlags & LevelMagicConstants.CastFlagAimed) != 0)
            flightFlags |= ProjectileFlightFlags.Explodes;

        if (isCreature)
            flightFlags |= ProjectileFlightFlags.IsCreatureShot;

        if (hasLaunchPreBucket)
            flightFlags |= ProjectileFlightFlags.JustLaunched;

        return flightFlags;
    }
}
