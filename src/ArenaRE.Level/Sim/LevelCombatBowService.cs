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

        var aimedHeading = (motor.Heading + ((cursorX - 160) >> 1)) & 0x1FF;
        var (fx, fy) = effects.LookupHeadingVector(aimedHeading);
        sounds.Enqueue("ARROWFR.VOC", 0.90f);

        if (projectiles.Count >= LevelCombatRules.MaxActiveProjectiles)
            return;

        var proj = arena.Alloc();
        proj.Kind = LevelEntKind.Projectile;
        proj.Position = new(motor.Position.X + (int)(fx * 48.0), motor.Position.Y + (int)(fy * 48.0), 44);
        proj.Velocity = new((int)(fx * LevelCombatRules.ArrowStepSpeed), (int)(fy * LevelCombatRules.ArrowStepSpeed), 0);
        proj.Heading = aimedHeading;
        proj.FlatIndex = LevelCombatRules.ArrowMissileFlat;
        proj.SpellId = -1;
        proj.AnimTimer = LevelCombatRules.ArrowRangeSteps;
        proj.Flags = LevelEntFlags.ProjectileFromPlayer;
        proj.IsProjectile = true;
    }
}
