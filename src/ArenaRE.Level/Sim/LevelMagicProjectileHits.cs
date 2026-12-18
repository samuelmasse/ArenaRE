namespace ArenaRE;

/// <summary>Evaluates projectile wall and actor collisions, arrow impacts, and spell bolt detonations.</summary>
[Level]
public class LevelMagicProjectileHits(
    LevelVoxelGrid grid,
    LevelCombatSystem combat,
    LevelSoundQueue sounds,
    LevelMagicState state,
    LevelMagicProjectilePool pool,
    LevelMagicProjectileSpawner spawner,
    LevelMagicTargetResolver resolver)
{
    /// <summary>Tests whether a projectile at (<paramref name="posX"/>, <paramref name="posY"/>, <paramref name="posZ"/>) hits.</summary>
    public MagicWallHitResult CheckWallHit(int posX, int posY, int posZ)
    {
        var tx = posX >> 7;
        var ty = posY >> 7;
        var colX2 = (ushort)((tx & 0x7F) << 1);
        var packedSq = (ushort)(((ty & 0x7F) << 8) | colX2);

        if (!grid.InBounds(tx, ty))
            return new(true, packedSq);

        var wallWord = grid.GetWall(tx, ty);

        if (wallWord == 0)
            return new(false, packedSq);

        if ((short)wallWord > 0)
        {
            if ((wallWord & 0xFF) == (wallWord >> 8))
                return new(true, packedSq);

            var (bottom, top) = grid.GetRaisedBlockSpan(wallWord);
            var heightAbove = Math.Max(0, posZ);
            return new(heightAbove >= bottom && heightAbove <= top, (ushort)((wallWord >> 11) & 0x0F));
        }

        var wallType = wallWord >> 12;
        return wallType switch
        {
            0x9 => new((wallWord & 0x0100) == 0, packedSq),
            0xD => new(true, packedSq),
            0xA or 0xB => (wallWord & 0x0E00) == 0 ? new(true, packedSq) : new(false, colX2),
            0x8 => new(IsFlatWallSolid(wallWord), packedSq),
            _ => new(true, packedSq),
        };
    }

    /// <summary>Tests whether managed projectile <paramref name="proj"/> struck an actor, a wall, or the player.</summary>
    public MagicProjectileHitResult CheckProjectileHit(
        EntMutIdx proj, ProjectileFlight flight, out EntMutIdx? hitActor)
    {
        hitActor = null;
        var pos = proj.Position;

        if (!flight.IsCreatureShot)
        {
            grid.Meta.DosOccupant = 0xFFFF;
            var actor = resolver.FindLivingActorAtOrNear(pos, pos.X >> 7, pos.Y >> 7, -1);

            if (actor != null)
            {
                var slot = actor.Value.HasActorSlot ? (ushort)actor.Value.ActorSlot : (ushort)15;
                grid.Meta.DosOccupant = slot;

                if (slot >= 15)
                {
                    hitActor = actor;
                    return new(true, 1);
                }
            }
        }

        var wall = CheckWallHit(pos.X, pos.Y, pos.Z);

        if (wall.Hit)
            return new(true, 0);

        if (!flight.IsCreatureShot)
            return new(false, 1);

        grid.Meta.DosOccupant = ActiveEffectSlot.PlayerTargetOffset;
        var playerTile = resolver.GetActivePlayerTile();
        var playerSq = (ushort)(((playerTile.Y & 0x7F) << 8) | ((playerTile.X & 0x7F) << 1));
        return new(wall.SquareOrAux == playerSq, 2);
    }

    /// <summary>Handles a managed projectile impact: spell detonation, arrow hit, or cleanup.</summary>
    public void HandleProjectileHit(EntMutIdx proj, ProjectileFlight flight, ushort hitKind, EntMutIdx? hitActor)
    {
        if (flight.Explodes)
        {
            DetonateProjectile(proj, flight, hitActor, hitKind == 2);
            return;
        }

        if (flight.IsArrow)
        {
            if (hitKind != 0 && hitActor != null)
                combat.ResolvePlayerHitActor(hitActor.Value, true);
            else
                sounds.EnqueueSpatial("CLANK.VOC", proj.Position, 0.80f);
        }

        spawner.RemoveProjectile(proj, flight);
    }

    /// <summary>Finds a living actor at or within 64 units of <paramref name="pos"/> for legacy external projectiles.</summary>
    public EntMutIdx? FindExternalHitActor(Vec3i pos) =>
        resolver.FindLivingActorAtOrNear(pos, pos.X >> 7, pos.Y >> 7, 64);

    private void DetonateProjectile(EntMutIdx proj, ProjectileFlight flight, EntMutIdx? hitActor, bool hitPlayer)
    {
        var centerX = (proj.Position.X & ~0x7F) + 64;
        var centerY = (proj.Position.Y & ~0x7F) + 64;
        var centerPos = new Vec3i(centerX, centerY, proj.Position.Z + LevelMagicConstants.ExplosionZDrop);
        var (prevLightX, prevLightY) = pool.GetLightPosition(flight.LightSlot, proj.Position);

        proj.Position = centerPos;
        proj.Velocity = new(prevLightX, prevLightY, 0);
        var explosionFlat = Math.Max(0, flight.FlightFlat - LevelMagicConstants.FlightFlatOffset);
        proj.FlatIndex = explosionFlat;
        proj.AnimFrame = 0;
        proj.Flags |= LevelEntFlags.Invisible;
        flight.Flags |= ProjectileFlightFlags.IsDetonating;
        flight.LifeTicks = LevelMagicRules.GetExplosionLifeTicks(explosionFlat);
        proj.AnimTimer = flight.LifeTicks;
        sounds.EnqueueSpatial("EXPLODE.VOC", centerPos, 0.92f, LevelSoundQueue.AutoPriority, 8, 0);

        var impactCastSlot = EnsureActiveCastSlot(flight);

        if (impactCastSlot >= 0)
            resolver.ApplySpellImpact(impactCastSlot, centerX, centerY, flight.IsCreatureShot, hitActor, hitPlayer);
    }

    private int EnsureActiveCastSlot(ProjectileFlight flight)
    {
        if ((uint)flight.CastSlot < LevelMagicConstants.CastRecordCount
            && (state.CastRecords[flight.CastSlot].Flags & LevelMagicConstants.CastFlagInUse) != 0)
        {
            return flight.CastSlot;
        }

        var slot = state.AllocateCastRecord();

        if (slot < 0)
            return -1;

        state.CastRecords[slot] = flight.CastSnapshot;
        state.CastRecords[slot].Flags |= LevelMagicConstants.CastFlagInUse;
        return slot;
    }

    private bool IsFlatWallSolid(ushort wallWord)
    {
        if (grid.Meta.Inf == null)
            return false;

        var flatIdx = wallWord & 0xFF;
        return (uint)flatIdx < (uint)grid.Meta.Inf.Flats.Count && (grid.Meta.Inf.Flats[flatIdx].Flags & 0x01) != 0;
    }
}
