namespace ArenaRE;

/// <summary>Spawns cursor-aimed player bow arrow projectiles and manages bow reload cooldowns.</summary>
[Level]
public class LevelCombatBowService(
    WorldSession session,
    LevelPlayerMotor motor,
    LevelEntArena arena,
    LevelProjectileBag projectiles,
    LevelSoundQueue sounds,
    LevelCombatState state,
    LevelCombatEffects effects)
{
    /// <summary>Fires a player bow arrow aimed by horizontal 320-pixel screen coordinate <paramref name="cursorX"/>.</summary>
    public void FirePlayerArrow(int cursorX)
    {
        if (state.Cooldowns.BowCooldownTicks > 0)
            return;

        var agility = session.Player.Attributes.Attrs256[(int)PlayerAttribute.Agility];
        state.Cooldowns.BowCooldownTicks = ((0x0100 - agility) >> 4) + 4;

        if (projectiles.Count >= LevelCombatRules.MaxActiveProjectiles)
            return;

        var halfDelta = (short)(cursorX - 159) >> 1;
        var aimedHeading = (motor.Heading + halfDelta) & 0x01FF;
        var headingX2 = (ushort)(aimedHeading << 1);
        var camPos = motor.CameraPosition;
        var startPos = new Vec3i(camPos.X, camPos.Y, motor.Position.Z);

        var proj = arena.Alloc();
        proj.Kind = LevelEntKind.Projectile;
        proj.Position = startPos;
        proj.Velocity = effects.ComputeArrowVelocity(headingX2);
        proj.Heading = aimedHeading;
        proj.FlatIndex = LevelCombatRules.ArrowMissileFlat;
        proj.SpellId = -1;
        proj.AnimTimer = LevelCombatRules.ArrowRangeSteps;
        proj.Flags = LevelEntFlags.ProjectileFromPlayer;
        proj.ProjectileFlight = new(
            -1,
            0,
            LevelCombatRules.ArrowRangeSteps,
            LevelCombatRules.ArrowMissileFlat,
            headingX2,
            -1,
            ProjectileFlightFlags.IsArrow,
            default);
        proj.IsProjectile = true;
        sounds.EnqueueSpatial("ARROWFR.VOC", startPos, 0.90f, LevelSoundQueue.AutoPriority, 2, 0);
    }
}
