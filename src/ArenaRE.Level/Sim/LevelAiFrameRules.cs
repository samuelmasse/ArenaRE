namespace ArenaRE;

/// <summary>Pure creature sprite frame stepping, dying/resurrection progression, and HP regeneration rules.</summary>
public static class LevelAiFrameRules
{
    /// <summary>Advances a monster's walk, idle, or attack sprite frame for the current tick.</summary>
    public static void StepMonsterFrame(EntMutIdx ent, ArenaRng rng, int aiTick, bool isPeaceful)
    {
        if ((ent.ActorFlags & ActorBehaviorFlags.IsBusy) != 0)
            return;

        var frame = ent.AnimFrame;
        var beh = ent.ActorBehavior;

        if (frame < 6)
        {
            if ((rng.Next() & 0x1F) == 0 && ent.CreatureTypeId != 0x10)
            {
                beh.IdlePhase |= 1;
                ent.ActorBehavior = beh;
            }

            if ((aiTick & 1) != 0 && (ent.ActorFlags & ActorBehaviorFlags.IsAttacking) == 0)
                ent.AnimFrame = isPeaceful ? 0 : frame + 1 >= 6 ? 0 : frame + 1;

            return;
        }

        if (frame >= 8)
        {
            var next = frame + 1;
            ent.AnimFrame = next >= 12 ? 0 : next;
            return;
        }

        if (beh.IdlePhase == 0)
        {
            ent.AnimFrame = 0;
            return;
        }

        ent.AnimFrame = beh.IdlePhase == 1 ? 6 : beh.IdlePhase == 2 ? 0 : 7;
        beh.IdlePhase = (beh.IdlePhase + 1) & 3;
        ent.ActorBehavior = beh;
    }

    /// <summary>Advances a dying or resurrecting monster's death animation and reports vanish or body-fall sound.</summary>
    public static void StepDyingMonsterFrame(
        EntMutIdx ent, in ExeGameTables tables, out bool shouldVanish, out bool shouldPlayDeathSound)
    {
        shouldVanish = false;
        shouldPlayDeathSound = false;

        if (ent.Hp > 0)
        {
            ent.AnimFrame--;

            if (ent.AnimFrame >= 0)
                return;

            ent.Flags &= ~LevelEntFlags.Dead;
            ent.Flags |= LevelEntFlags.Solid | LevelEntFlags.Hostile | LevelEntFlags.Alerted;
            ent.AnimFrame = 0;
            var beh = ent.ActorBehavior;
            beh.SpriteState = 0;
            ent.ActorBehavior = beh;
            ent.ActorFlags &= ~ActorBehaviorFlags.DeathSoundPlayed;
            return;
        }

        ent.AnimFrame++;

        if (ent.AnimFrame < 3)
            return;

        var vanishes = ArenaCreatureCatalog.IsMonsterCreatureType(ent.CreatureTypeId)
            && ArenaCreatureRules.DoesCreatureVanishOnDeath(tables, ent.CreatureTypeId);

        if (vanishes && (ent.Flags & LevelEntFlags.Resurrectable) == 0)
        {
            ent.AnimFrame = 0;
            shouldVanish = true;
            return;
        }

        ent.AnimFrame = 2;

        if ((ent.ActorFlags & ActorBehaviorFlags.DeathSoundPlayed) == 0 && ent.Kind != LevelEntKind.Townsfolk)
        {
            ent.ActorFlags |= ActorBehaviorFlags.DeathSoundPlayed;
            shouldPlayDeathSound = true;
        }
    }

    /// <summary>Steps resurrection timer and minute regeneration for a resurrectable dead monster.</summary>
    public static void StepDeadResurrection(EntMutIdx ent, int elapsedMinutes)
    {
        var profile = ArenaCreatureRules.GetMonsterRegenProfile(ent.CreatureTypeId);
        var regenGain = Math.Max(1, profile.RegenPerTick);
        var period = Math.Max(1, profile.PeriodMinutes);

        if (ent.TimerTicks > 0)
        {
            ent.TimerTicks--;

            if (ent.TimerTicks == 0 && ent.Hp <= 0)
                ent.Hp = regenGain;
        }

        if (elapsedMinutes > 0)
            AccumulateRegen(ent, elapsedMinutes, period, regenGain);
    }

    /// <summary>Steps per-minute HP regeneration for a living monster such as a Troll, Vampire, or Lich.</summary>
    public static void StepLivingMonsterRegen(EntMutIdx ent, int elapsedMinutes)
    {
        var profile = ArenaCreatureRules.GetMonsterRegenProfile(ent.CreatureTypeId);

        if (profile.RegenPerTick > 0)
            AccumulateRegen(ent, elapsedMinutes, profile.PeriodMinutes, profile.RegenPerTick);
    }

    /// <summary>Resolves and caches an actor's Speed attribute from monster tables when zero.</summary>
    public static byte ResolveSpeedAttribute(EntMutIdx ent, in ExeGameTables tables)
    {
        var attrs = ent.ActorAttributes;

        if (attrs.Speed != 0)
            return attrs.Speed;

        if (ArenaCreatureCatalog.IsMonsterCreatureType(ent.CreatureTypeId))
        {
            var monsterAttrs = ArenaCreatureRules.GetMonsterAttributes(tables, ent.CreatureTypeId);
            attrs.Speed = monsterAttrs.Length >= 5
                ? monsterAttrs[4]
                : ArenaCreatureCatalog.GetCreature(ent.CreatureTypeId).Attrs.Spd;
        }
        else attrs.Speed = 128;

        ent.ActorAttributes = attrs;
        return attrs.Speed;
    }

    private static void AccumulateRegen(EntMutIdx ent, int elapsedMinutes, int period, int regenGain)
    {
        var beh = ent.ActorBehavior;
        beh.RegenMinuteAccum += elapsedMinutes;

        while (beh.RegenMinuteAccum >= period)
        {
            beh.RegenMinuteAccum -= period;
            ent.Hp = Math.Min(ent.MaxHp, ent.Hp + regenGain);
        }

        ent.ActorBehavior = beh;
    }
}
