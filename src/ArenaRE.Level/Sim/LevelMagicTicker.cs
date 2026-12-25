namespace ArenaRE;

/// <summary>Advances per-tick magic cooldowns, guard alerts, projectiles, timed flags, active effects, and drain deaths.</summary>
[Level]
public class LevelMagicTicker(
    WorldSession session,
    LevelMagicState state,
    LevelMagicTargetAccess targets,
    LevelMagicTimedFlags timedFlags,
    LevelMagicResistAndVitals vitals,
    LevelMagicEffectStepper effectStepper,
    LevelMagicProjectileStepper projectiles)
{
    /// <summary>Advances timers, optional projectiles, and per-minute timed flags, active effects, and drain checks.</summary>
    public void StepTick(int elapsedMinutes, bool stepProjectiles)
    {
        if (state.World.CastCooldownTicks > 0)
            state.World.CastCooldownTicks--;

        if (state.World.EffectMessageTimerTicks > 0)
            state.World.EffectMessageTimerTicks--;

        if (state.World.GuardTimerTicks > 0)
        {
            state.World.GuardTimerTicks--;

            if (state.World.GuardTimerTicks == 0)
                state.GuardAlertPending = true;
        }

        if (stepProjectiles)
            projectiles.UpdateProjectiles();

        if (elapsedMinutes > 0)
        {
            for (var m = 0; m < elapsedMinutes; m++)
            {
                timedFlags.TickSpellFlags();
                effectStepper.TickEffects();
                vitals.DrainDeathCheck();
            }

            if ((session.Player.Status.StatusFlags & LevelMagicConstants.StatusFlagDisease) == 0)
                session.Player.Status.ActiveDiseaseId = -1;
        }

        targets.SyncPlayerShieldStatusBit();
    }

    /// <summary>Advances all active projectiles and detonation animations.</summary>
    public void UpdateProjectiles() => projectiles.UpdateProjectiles();

    /// <summary>Clears active projectiles, cast records, and waiting world spells on in-place floor change.</summary>
    public void ResetForInPlaceFloorChange() => projectiles.ResetForInPlaceFloorChange();

    /// <summary>Snapshots active managed projectiles into <paramref name="dest"/> for classic building-exit carryover.</summary>
    public void CaptureCarriedProjectiles(List<CarriedProjectile> dest) => projectiles.CaptureCarriedProjectiles(dest);

    /// <summary>Restores carried-over projectiles into the freshly mounted level and clears <paramref name="carried"/>.</summary>
    public void RestoreCarriedProjectiles(List<CarriedProjectile> carried) => projectiles.RestoreCarriedProjectiles(carried);
}
