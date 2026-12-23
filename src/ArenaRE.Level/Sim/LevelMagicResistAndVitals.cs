namespace ArenaRE;

/// <summary>Resolves Magic Shield absorption, elemental resistance, HP changes, and magic-induced death checks.</summary>
[Level]
public class LevelMagicResistAndVitals(
    AppArenaContent content,
    WorldSession session,
    LevelActorBag actors,
    LevelCombatSystem combat,
    LevelSoundQueue sounds,
    LevelMagicTargetAccess targets,
    LevelMagicTimedFlags timedFlags)
{
    /// <summary>Deducts <paramref name="damage"/> from a non-creature target's Magic Shield, preserving original sign.</summary>
    public ushort AbsorbShieldDamage(MagicSpellTarget target, ushort damage)
    {
        if ((targets.GetStatusFlags(target) & LevelMagicConstants.StatusFlagCreature) != 0)
            return damage;

        var shield = targets.GetMagicShield(target);

        if (shield == 0)
            return damage;

        var negative = (short)damage < 0;
        var absDmg = negative ? (ushort)(0u - damage) : damage;
        ushort remaining;

        if (shield >= absDmg)
        {
            targets.SetMagicShield(target, (ushort)(shield - absDmg));
            remaining = 0;
        }
        else
        {
            targets.SetMagicShield(target, 0);
            remaining = (ushort)(absDmg - shield);
        }

        return negative ? (ushort)(0u - remaining) : remaining;
    }

    /// <summary>Applies Magic Shield absorption and returns both the remaining damage and original sign mask.</summary>
    public (short Remaining, ushort SignMask) AbsorbMagicShieldWithSign(MagicSpellTarget target, short amount)
    {
        var signMask = amount < 0 ? (ushort)0xFFFF : (ushort)0;
        var remaining = (short)AbsorbShieldDamage(target, (ushort)amount);
        return (remaining, signMask);
    }

    /// <summary>Applies Willpower mitigation, saving throw, racial/timed resistances, and golem modifiers.</summary>
    public short ApplyElementalResistance(MagicSpellTarget target, short amount, byte element)
    {
        var willReduction = (ushort)(targets.GetAttr(target, (int)PlayerAttribute.Willpower) / LevelMagicConstants.WillpowerDivisor);
        var value = ApplyWillpowerReduction(amount, willReduction);

        if (value == 0 || element >= 5)
            return value;

        var roll = (byte)LevelMagicRules.RollPercent(session.Rng);
        var penetrated = roll < targets.GetElementSaveThreshold(target, element);

        if (!penetrated)
            value = (short)(value >> 1);

        var isCreature = (targets.GetStatusFlags(target) & LevelMagicConstants.StatusFlagCreature) != 0;
        var raceOrType = targets.GetRaceOrType(target);

        if (!isCreature
            && ((raceOrType == LevelMagicConstants.RaceNord && element == 1)
                || (raceOrType == LevelMagicConstants.RaceBreton && element == 4)))
        {
            return penetrated ? (short)(value >> 1) : (short)0;
        }

        var flagMask = content.Catalog.Tables.Domains.LevelSim.RestAndVision.ElementFlagMasks[element];
        var timedLo = (byte)(targets.GetTimedFlags(target) & 0xFF);

        if ((timedLo & flagMask) != 0)
            value = penetrated ? (short)(value >> 1) : (short)0;

        return isCreature ? ApplyGolemModifier(raceOrType, element, value) : value;
    }

    /// <summary>Applies an instant HP delta with shield absorption, elemental resistance, max-HP drain, and kill check.</summary>
    public void ApplyHpChange(MagicSpellTarget target, short amount, byte element)
    {
        var (remaining, _) = AbsorbMagicShieldWithSign(target, amount);
        var resisted = ApplyElementalResistance(target, remaining, element);
        var flags = targets.GetStatusFlags(target);

        if ((flags & LevelMagicConstants.StatusFlagDrainsMax) != 0
            && (flags & LevelMagicConstants.StatusFlagPlayerLike) == 0)
        {
            targets.SetMaxHp(target, (short)(targets.GetMaxHp(target) + resisted));
        }

        var nextHp = (short)(targets.GetHp(target) + resisted);
        var maxHp = targets.GetMaxHp(target);

        if (nextHp > maxHp)
            nextHp = (short)maxHp;

        targets.SetHp(target, nextHp);

        if ((flags & LevelMagicConstants.StatusFlagPlayerLike) != 0)
        {
            session.Player.Hud.HudPortraitDirty = true;

            if (nextHp <= 0)
                HandlePlayerDied();

            return;
        }

        CheckRecordVitals(target);
    }

    /// <summary>Checks target HP/max-HP after magic damage and processes player or creature death.</summary>
    public bool CheckRecordVitals(MagicSpellTarget target)
    {
        timedFlags.EndPlayerNormalInvisibility();

        if (target.IsPlayer)
        {
            if (session.Player.Vitals.Hp <= 0)
                HandlePlayerDied();

            return false;
        }

        var actor = target.Actor;

        if (!actor.IsAlive || (actor.Flags & LevelEntFlags.Dead) != 0)
            return false;

        var flags = targets.GetStatusFlags(target);
        var hp = targets.GetHp(target);
        var maxHp = targets.GetMaxHp(target);

        if ((flags & LevelMagicConstants.StatusFlagDrainsMax) != 0)
        {
            if (maxHp > 0 && hp > 0)
            {
                combat.TryQuestTargetYield(actor);
                return false;
            }

            targets.ClearAllEffectsOnTarget(target);
        }
        else if (hp > 0)
        {
            combat.TryQuestTargetYield(actor);
            return false;
        }

        if (combat.TryQuestTargetYield(actor))
            return false;

        KillCreatureByMagic(actor);
        return true;
    }

    /// <summary>Kills the player character, clears active player effects, and queues death SFX.</summary>
    public void HandlePlayerDied()
    {
        var player = session.Player;
        player.Vitals.Hp = Math.Min(player.Vitals.Hp, 0);
        targets.ClearAllEffectsOnTarget(MagicSpellTarget.Player);
        player.Status.StatusFlags = (ushort)((player.Status.StatusFlags & 0xFF00) | LevelMagicConstants.StatusFlagDead);
        player.Status.ActiveDiseaseId = -1;
        sounds.Enqueue(player.Identity.IsFemale ? "FDIE.VOC" : "MDIE.VOC", 1.0f);
    }

    /// <summary>Checks the player and live creatures for death caused by any attribute draining to zero.</summary>
    public void DrainDeathCheck()
    {
        CheckAttributeDrainDeath(MagicSpellTarget.Player);

        if ((session.Player.Status.StatusFlags & LevelMagicConstants.StatusFlagDead) == 0)
            return;

        var ents = actors.Ents;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (ent.IsAlive && (ent.Flags & LevelEntFlags.Dead) == 0 && ent.HasActorMagic)
                CheckAttributeDrainDeath(MagicSpellTarget.ForActor(ent));
        }
    }

    private void CheckAttributeDrainDeath(MagicSpellTarget target)
    {
        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
        {
            if (targets.GetAttr(target, i) != 0)
                continue;

            if (target.IsPlayer)
                HandlePlayerDied();
            else
            {
                targets.SetHp(target, 0);
                CheckRecordVitals(target);
            }

            return;
        }
    }

    private void KillCreatureByMagic(EntMutIdx target)
    {
        var isResurrectableFirstDeath = (target.Flags & LevelEntFlags.Humanoid) == 0
            && target.CreatureTypeId is 0x0E or 0x16
            && target.MaxHp > 0;

        if (!isResurrectableFirstDeath)
            targets.ClearAllEffectsOnTarget(MagicSpellTarget.ForActor(target));

        combat.KillActorFromMagic(target);
    }

    private static short ApplyWillpowerReduction(short amount, ushort willReduction)
    {
        if (amount >= 0)
        {
            var reduced = (short)((ushort)amount - willReduction);
            return reduced <= 0 ? (short)0 : reduced;
        }

        var raised = (short)((ushort)amount + willReduction);
        return raised >= 0 ? (short)0 : raised;
    }

    private static short ApplyGolemModifier(byte raceOrType, byte element, short value)
    {
        if (raceOrType == LevelMagicConstants.CreatureIceGolem)
            return element == 0 ? (short)((ushort)value + (ushort)value) : value;

        if (raceOrType == LevelMagicConstants.CreatureStoneGolem)
            return element is 0 or 1 ? (short)(value >> 1) : element == 3 ? (short)((ushort)value + (ushort)value) : value;

        if (raceOrType == LevelMagicConstants.CreatureIronGolem)
            return element is 0 or 1 ? (short)(value >> 1) : element == 3 ? (short)(0 - value) : value;

        return value;
    }
}
