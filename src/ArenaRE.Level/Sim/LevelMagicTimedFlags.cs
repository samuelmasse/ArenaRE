namespace ArenaRE;

/// <summary>Ticks timed spell flags, evaluates spell absorption/reflection/resistance, and checkpoints timed state.</summary>
[Level]
public class LevelMagicTimedFlags(
    WorldSession session,
    LevelActorBag actors,
    LevelSoundQueue sounds,
    LevelMagicState state,
    LevelMagicTargetAccess targets)
{
    /// <summary>Clears normal Invisibility when its strength word is zero, preserving True Invisibility.</summary>
    public void EndPlayerNormalInvisibility()
    {
        var player = session.Player;
        var timers = player.SpellTimers;

        if ((player.Status.TimedSpellFlags & LevelMagicConstants.TimedFlagInvisibility) == 0 || timers.TimedStrengths[1] != 0)
            return;

        timers.TimedDurations[1] = 0;
        timers.TimedStrengths[1] = 0;
        player.Status.TimedSpellFlags = (ushort)(player.Status.TimedSpellFlags & ~LevelMagicConstants.TimedFlagInvisibility);
    }

    /// <summary>Ticks timed spell flags across the player and all active creature slots.</summary>
    public void TickSpellFlags()
    {
        TickRecordSpellFlags(MagicSpellTarget.Player);
        var list = actors.Ents;

        for (var i = 0; i < list.Length; i++)
        {
            var ent = list[i];

            if (!ent.IsAlive)
                continue;

            if ((ent.HasActorSlot && ent.ActorSlot is >= 15 and <= 22)
                || (ent.Flags & LevelEntFlags.Hostile) != 0
                || ent.HasActorMagic)
            {
                TickRecordSpellFlags(MagicSpellTarget.ForActor(ent));
            }
        }
    }

    /// <summary>Checks Sorcerer absorption, Resist Spells, Spell Absorption, and Spell Reflection on <paramref name="target"/>.</summary>
    public bool CheckSpellStopped(MagicSpellTarget target, ushort spellCost)
    {
        if (TrySorcererInnateAbsorb(target, spellCost))
            return true;

        var timed = targets.GetTimedFlags(target);

        if ((timed & LevelMagicConstants.TimedFlagStopOuterMask) == 0
            || (timed & LevelMagicConstants.TimedFlagStopInnerMask) == 0)
        {
            return false;
        }

        if ((timed & LevelMagicConstants.TimedFlagResistSpells) != 0 && RollSpellFlagResist(target, 12))
        {
            sounds.Enqueue("CLANK.VOC", 0.80f);
            return true;
        }

        if ((targets.GetTimedFlags(target) & LevelMagicConstants.TimedFlagAbsorb) != 0 && RollSpellFlagResist(target, 10))
        {
            if (state.Cast.CurrentCasterLevel <= 0)
                return false;

            targets.AddSpClamped(target, (ushort)(spellCost / state.Cast.CurrentCasterLevel));
            sounds.Enqueue("CLANK.VOC", 0.80f);
            return true;
        }

        if ((targets.GetTimedFlags(target) & LevelMagicConstants.TimedFlagReflect) == 0 || !RollSpellFlagResist(target, 11))
            return false;

        if ((uint)state.Cast.ActiveCastSlot < LevelMagicConstants.CastRecordCount)
        {
            state.Targets.Reflected.Add(state.CastRecords[state.Cast.ActiveCastSlot].Caster);
            sounds.Enqueue("CLANK.VOC", 0.85f);
        }

        return true;
    }

    /// <summary>Captures the 16-entry player timed-spell duration and strength tables.</summary>
    public (ushort[] Durations, ushort[] Strengths) CapturePlayerTimedState() =>
        ([.. session.Player.SpellTimers.TimedDurations], [.. session.Player.SpellTimers.TimedStrengths]);

    /// <summary>Restores the 16-entry player timed-spell duration and strength tables.</summary>
    public void RestorePlayerTimedState(ReadOnlySpan<ushort> durations, ReadOnlySpan<ushort> strengths)
    {
        var dstDurations = session.Player.SpellTimers.TimedDurations;
        var dstStrengths = session.Player.SpellTimers.TimedStrengths;
        dstDurations.AsSpan().Clear();
        dstStrengths.AsSpan().Clear();

        if (!durations.IsEmpty)
            durations[..Math.Min(durations.Length, dstDurations.Length)].CopyTo(dstDurations);

        if (!strengths.IsEmpty)
            strengths[..Math.Min(strengths.Length, dstStrengths.Length)].CopyTo(dstStrengths);
    }

    /// <summary>Captures an active actor's timed spell flag bitmask if a magic record exists.</summary>
    public ushort? CaptureActorTimedFlags(EntMutIdx actor) =>
        actor.IsAlive && actor.HasActorMagic ? actor.ActorMagic.TimedSpellFlags : null;

    /// <summary>Restores an active actor's timed spell flag bitmask.</summary>
    public void RestoreActorTimedFlags(EntMutIdx actor, ushort timedFlags)
    {
        var rec = targets.GetOrCreateCreatureRecord(actor);
        rec.TimedSpellFlags = timedFlags;
        LevelMagicCreatureRecords.SyncCreatureTimedEntFlags(actor, timedFlags);
    }

    private bool TrySorcererInnateAbsorb(MagicSpellTarget target, ushort spellCost)
    {
        if (targets.GetClassByte(target) != LevelMagicConstants.ClassSorcerer)
            return false;

        var intel = targets.GetAttr(target, (int)PlayerAttribute.Intelligence);
        var wil = targets.GetAttr(target, (int)PlayerAttribute.Willpower);
        var avg = (byte)((intel + wil) >> 1);
        var limit = avg < LevelMagicConstants.SorcererAbsorbCap ? avg : LevelMagicConstants.SorcererAbsorbCap;

        if ((byte)session.Rng.Next() >= limit)
            return false;

        var divisor = Math.Max(1, targets.GetLevel(target) + 1);
        targets.AddSpClamped(target, (ushort)(spellCost / divisor));
        sounds.Enqueue("CLANK.VOC", 0.80f);
        return true;
    }

    private bool RollSpellFlagResist(MagicSpellTarget target, int bitIndex)
    {
        var targetLvlPlusOne = targets.GetLevel(target) + 1;
        var levelDiff = (sbyte)(byte)(targetLvlPlusOne - state.Cast.CurrentCasterLevel);
        var levelBonus = (ushort)(levelDiff * 5);
        var strengths = targets.GetTimedStrengths(target);
        var strength = (uint)bitIndex < LevelMagicConstants.TimedFlagBitCount ? strengths[bitIndex] : (ushort)0;
        var threshold = (ushort)((ushort)(strength + levelBonus) + 1);
        return LevelMagicRules.RollPercent(session.Rng) < threshold;
    }

    private void TickRecordSpellFlags(MagicSpellTarget target)
    {
        var flags = targets.GetTimedFlags(target);

        if (flags == 0)
            return;

        var durations = targets.GetTimedDurations(target);

        for (var bit = 0; bit < LevelMagicConstants.TimedFlagBitCount; bit++)
        {
            var mask = (ushort)(1 << bit);

            if ((flags & mask) == 0)
            {
                durations[bit] = 0;
                continue;
            }

            var timer = durations[bit];
            var expired = timer == 0;

            if (!expired)
            {
                timer--;
                durations[bit] = timer;
                expired = timer == 0;
            }

            if (expired)
            {
                targets.ClearTimedFlagBit(target, mask);
                session.Player.Hud.HudPortraitDirty = true;
            }
        }
    }
}
