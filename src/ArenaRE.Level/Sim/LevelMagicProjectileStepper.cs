namespace ArenaRE;

/// <summary>Advances managed 12-slot projectiles, dynamic lights, and floor-change projectile cleanup.</summary>
[Level]
public class LevelMagicProjectileStepper(
    AppArenaContent content,
    LevelProjectileSlotIndex projectileSlots,
    LevelMagicState state,
    LevelMagicProjectilePool pool,
    LevelMagicProjectileSpawner spawner,
    LevelMagicProjectileHits hits,
    LevelMagicLegacyProjectiles legacy,
    LevelMagicWorldSpells worldSpells)
{
    /// <summary>Advances all managed spell bolts, detonation animations, and legacy external projectiles.</summary>
    public void UpdateProjectiles()
    {
        var unassigned = legacy.CollectUnassignedManaged();

        if (unassigned != null)
        {
            for (var i = 0; i < unassigned.Count; i++)
                spawner.AdoptManagedProjectile(unassigned[i]);
        }

        for (var slotIdx = 0; slotIdx < LevelProjectileSlotIndex.SlotCount; slotIdx++)
        {
            var proj = projectileSlots[slotIdx];

            if (!proj.IsAlive || !proj.HasProjectileFlight)
                continue;

            StepManagedProjectile(proj, proj.ProjectileFlight);
        }

        legacy.StepAll();
    }

    /// <summary>Clears active projectiles, dynamic lights, cast records, and waiting world spells on floor change.</summary>
    public void ResetForInPlaceFloorChange()
    {
        legacy.DisposeAllProjectiles();
        pool.Reset();
        state.ClearInFlightCasts();
        worldSpells.ClearWaitingWorldSpells();
    }

    /// <summary>Snapshots active managed projectiles into <paramref name="dest"/> for classic building-exit carryover.</summary>
    public void CaptureCarriedProjectiles(List<CarriedProjectile> dest) => spawner.CaptureCarriedProjectiles(dest);

    /// <summary>Restores carried-over projectiles into the freshly mounted level and clears <paramref name="carried"/>.</summary>
    public void RestoreCarriedProjectiles(List<CarriedProjectile> carried) => spawner.RestoreCarriedProjectiles(carried);

    private void StepManagedProjectile(EntMutIdx proj, ProjectileFlight flight)
    {
        if ((flight.Flags & ProjectileFlightFlags.JustLaunched) != 0)
            flight.Flags &= ~ProjectileFlightFlags.JustLaunched;
        else if (proj.HasLaunchOrigin)
            proj.UnsetLaunchOrigin();

        if (flight.DelayTicks > 0)
        {
            flight.DelayTicks--;
            proj.Flags |= LevelEntFlags.Invisible;
            return;
        }

        proj.Flags &= ~LevelEntFlags.Invisible;

        if (flight.LifeTicks == 0)
        {
            spawner.RemoveProjectile(proj, flight);
            return;
        }

        flight.LifeTicks--;
        proj.AnimTimer = flight.LifeTicks;

        if ((flight.Flags & ProjectileFlightFlags.IsDetonating) != 0)
        {
            StepDetonatingProjectile(proj, flight);
            return;
        }

        if (flight.LifeTicks == 0)
        {
            spawner.RemoveProjectile(proj, flight);
            return;
        }

        StepFlightHalfSteps(proj, flight);
    }

    private void StepDetonatingProjectile(EntMutIdx proj, ProjectileFlight flight)
    {
        if (flight.LifeTicks == 0)
        {
            spawner.RemoveProjectile(proj, flight);
            return;
        }

        proj.Flags &= ~LevelEntFlags.Invisible;
        proj.Velocity = default;

        if (flight.LightSlot >= 0 && !flight.IsArrow)
            pool.SetLightPosition(flight.LightSlot, proj.Position.X, proj.Position.Y);
    }

    private void StepFlightHalfSteps(EntMutIdx proj, ProjectileFlight flight)
    {
        var trig = content.Catalog.TrigTables;

        for (var half = 0; half < 2; half++)
        {
            var dx = LevelMagicRules.TrigStepSin(trig.Sine, flight.HeadingX2, LevelMagicConstants.ProjectileHalfStep);
            var dy = LevelMagicRules.TrigStepCos(trig.Cosine, flight.HeadingX2, LevelMagicConstants.ProjectileHalfStep);
            proj.Position = new(proj.Position.X + dx, proj.Position.Y + dy, proj.Position.Z);
            var hit = hits.CheckProjectileHit(proj, flight, out var hitActor);

            if (hit.Hit)
            {
                hits.HandleProjectileHit(proj, flight, hit.HitKind, hitActor);
                return;
            }
        }

        if (flight.LightSlot >= 0 && !flight.IsArrow)
            pool.SetLightPosition(flight.LightSlot, proj.Position.X, proj.Position.Y);
    }
}
