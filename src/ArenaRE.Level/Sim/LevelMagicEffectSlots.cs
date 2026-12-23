namespace ArenaRE;

/// <summary>Allocates, terminates, queries, and populates dual-phase active status effect and disease slots.</summary>
[Level]
public class LevelMagicEffectSlots(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelMagicState state,
    LevelMagicTargetAccess targets)
{
    /// <summary>Allocates and snapshots a dual-phase active effect slot on <see cref="PlayerAttributeSet.ActiveEffects"/>.</summary>
    public MagicApplyEffectResult ApplyEffect(
        MagicSpellTarget target,
        ushort flag,
        ushort period,
        ushort duration,
        ushort phaseBPeriod,
        ushort phaseBLeft)
    {
        if (!target.IsPlayer && !target.Actor.IsAlive)
            return new(MagicApplyEffectStatus.Refused, -1);

        if (flag != 0)
        {
            var stackable = flag is LevelMagicConstants.StatusFlagDead
                or LevelMagicConstants.StatusFlagStack20
                or LevelMagicConstants.StatusFlagDrainAttr;
            var currentFlags = targets.GetStatusFlags(target);

            if (!stackable && (currentFlags & flag) != 0)
                return new(MagicApplyEffectStatus.AlreadyActive, -1);

            targets.SetStatusFlags(target, (ushort)(currentFlags | flag));
        }

        if (flag == LevelMagicConstants.StatusFlagDead)
        {
            if (target.IsPlayer)
                session.Player.Hud.HudPortraitDirty = true;

            return new(MagicApplyEffectStatus.FlagOnly, -1);
        }

        var slotIdx = AllocEffectSlot(target, (byte)(flag & 0xFF));
        PopulateEffectSlot(slotIdx, target, flag, period, duration, phaseBPeriod, phaseBLeft);
        FormatEffectMessage(slotIdx, 0);
        session.Player.Hud.HudPortraitDirty = true;
        return new(MagicApplyEffectStatus.Applied, slotIdx);
    }

    /// <summary>Clears the status flag bit and decrements the per-kind refcount for <paramref name="slotIndex"/>.</summary>
    public void EndEffectSlot(int slotIndex)
    {
        if ((uint)slotIndex >= ActiveEffectSlot.SlotCount)
            return;

        var slot = session.Player.Attributes.ActiveEffects[slotIndex];

        if (slot.Target.Offset == 0 && slot.Target.Segment == 0)
            return;

        int kind = slot.Identity.EffectKind;

        if (kind == ActiveEffectSlot.NoFlagKind || kind == ActiveEffectSlot.FreeSentinel)
            return;

        if (kind >= ActiveEffectSlot.FirstDiseaseKind)
            kind = 0;

        if (!targets.TryResolveSlotTarget(slot, out var target))
            return;

        var bits = content.Catalog.Tables.Magic.EffectBits;
        var bitByte = (uint)kind < (uint)bits.Length ? bits[kind] : (byte)0;
        targets.SetStatusFlags(target, (ushort)(targets.GetStatusFlags(target) & (ushort)~(ushort)bitByte));
        var counts = targets.GetEffectCounts(target);

        if ((uint)kind < (uint)counts.Length)
            counts[kind] = (byte)(counts[kind] - 1);
    }

    /// <summary>Ends and clears all active effect slots on <paramref name="target"/> matching <paramref name="flag"/>.</summary>
    public void EndEffectFlag(MagicSpellTarget target, ushort flag)
    {
        var wantKind = EffectKindFromFlag((byte)(flag & 0xFF));
        var (wantOff, wantSeg) = targets.ResolveTargetAddress(target);
        var slots = session.Player.Attributes.ActiveEffects;

        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];

            if (!slot.Identity.IsActive || slot.Target.Offset != wantOff || slot.Target.Segment != wantSeg)
                continue;

            var matches = slot.Identity.Flags == flag || slot.Identity.EffectKind == wantKind
                || (flag == LevelMagicConstants.StatusFlagDisease && slot.Identity.EffectKind >= ActiveEffectSlot.FirstDiseaseKind);

            if (!matches)
                continue;

            EndEffectSlot(i);
            targets.ClearEffectSlot(i);
        }

        targets.SetStatusFlags(target, (ushort)(targets.GetStatusFlags(target) & ~flag));

        if (target.IsPlayer && flag == LevelMagicConstants.StatusFlagDisease)
            session.Player.Status.ActiveDiseaseId = -1;
    }

    /// <summary>Applies disease kind <paramref name="dosDiseaseId"/> (10+) to <paramref name="target"/>.</summary>
    public MagicApplyEffectResult ApplyDisease(MagicSpellTarget target, int dosDiseaseId)
    {
        var timing = LevelMagicRules.RollDiseaseTiming(
            session.Rng, content.Catalog.Tables.Magic.TimedDiseaseIds, (byte)dosDiseaseId);
        var result = ApplyEffect(
            target, LevelMagicConstants.StatusFlagDisease, timing.Period, timing.Duration, timing.PhaseBPeriod, timing.PhaseBLeft);

        if (result.Status != MagicApplyEffectStatus.Applied || result.SlotIndex < 0)
            return result;

        var slot = session.Player.Attributes.ActiveEffects[result.SlotIndex];
        slot.Identity.EffectKind = (byte)dosDiseaseId;
        var diseaseIdx = Math.Max(0, dosDiseaseId - ActiveEffectSlot.FirstDiseaseKind);
        slot.Identity.DiseaseId = diseaseIdx;
        ApplyDiseaseDeltas(result.SlotIndex, diseaseIdx);

        if (target.IsPlayer)
            session.Player.Status.ActiveDiseaseId = diseaseIdx;

        return result;
    }

    /// <summary>Infects the player with disease index 0..13 or raw disease kind &gt;= 10.</summary>
    public MagicApplyEffectResult ContractDisease(int diseaseId)
    {
        var dosKind = diseaseId >= ActiveEffectSlot.FirstDiseaseKind
            ? diseaseId
            : ActiveEffectSlot.FirstDiseaseKind + Math.Clamp(diseaseId, 0, ArenaCatalogs.DiseaseNames.Count - 1);
        return ApplyDisease(MagicSpellTarget.Player, dosKind);
    }

    /// <summary>Cures any active disease on the player.</summary>
    public void CureDisease() => EndEffectFlag(MagicSpellTarget.Player, LevelMagicConstants.StatusFlagDisease);

    /// <summary>Lowers attribute snapshots across active drain slots after unequipping an attribute item.</summary>
    public void RebaseDrainSnapshots(int delta256, int attrIndex)
    {
        var player = session.Player;

        if ((player.Status.StatusFlags & LevelMagicConstants.StatusFlagDrainAttr) == 0
            || (uint)attrIndex >= WorldPlayer.AttributeCount)
        {
            return;
        }

        var baseVal = player.Attributes.BaseAttrs256[attrIndex];
        var slots = player.Attributes.ActiveEffects;

        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];

            if (!slot.Identity.IsActive
                || slot.Identity.EffectKind != ActiveEffectSlot.DrainKind
                || slot.PhaseA.AttrDeltas[attrIndex] == 0)
            {
                continue;
            }

            var diff = slot.Snapshot.BaseAttrSnapshots[attrIndex] - delta256;
            var updated = diff < 0 ? (byte)0 : (byte)Math.Min(diff, 255);
            slot.Snapshot.BaseAttrSnapshots[attrIndex] = updated < baseVal ? baseVal : updated;
        }
    }

    /// <summary>Returns whether player attribute <paramref name="attrIndex"/> is affected by an active drain slot.</summary>
    public bool IsAttributeDrained(int attrIndex)
    {
        var player = session.Player;

        if ((player.Status.StatusFlags & LevelMagicConstants.StatusFlagDrainAttr) == 0
            || (uint)attrIndex >= WorldPlayer.AttributeCount)
        {
            return false;
        }

        var slots = player.Attributes.ActiveEffects;

        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];

            if (slot.Identity.IsActive
                && slot.Identity.EffectKind == ActiveEffectSlot.DrainKind
                && slot.PhaseA.AttrDeltas[attrIndex] != 0)
            {
                return true;
            }
        }

        return false;
    }

    private void PopulateEffectSlot(
        int slotIdx, MagicSpellTarget target, ushort flag, ushort period, ushort duration, ushort phaseBPeriod, ushort phaseBLeft)
    {
        var slot = session.Player.Attributes.ActiveEffects[slotIdx];
        var (targetOff, targetSeg) = targets.ResolveTargetAddress(target);
        slot.Identity.Flags = flag;
        slot.Timing.TimerMinutes = 1;
        slot.Timing.RemainingTicks = duration == 0 ? 1 : duration;
        slot.Timing.DurationMinutes = slot.Timing.RemainingTicks;
        slot.Timing.PeriodMinutes = period;
        slot.Timing.PhaseBTimerMinutes = 1;
        slot.Timing.PhaseBModeOrLeft = phaseBLeft;
        slot.Timing.PhaseBPeriodMinutes = phaseBPeriod;
        slot.Target = new(targetOff, targetSeg);
        slot.Identity.Phase = 0;
        slot.Identity.CasterLevel = state.Cast.CurrentCasterLevel;

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
            slot.Snapshot.BaseAttrSnapshots[i] = targets.GetAttr(target, i);

        slot.Snapshot.Hp = (ushort)targets.GetHp(target);
        slot.Snapshot.Sp = (ushort)targets.GetSp(target);
        slot.Snapshot.Fatigue = (ushort)targets.GetFatigue(target);
    }

    private int EffectKindFromFlag(byte flagByte)
    {
        var table = content.Catalog.Tables.Magic.EffectBits;

        for (var i = 0; i < table.Length; i++)
        {
            if (table[i] == flagByte)
                return i;
        }

        return Math.Max(0, table.Length - 1);
    }

    private int AllocEffectSlot(MagicSpellTarget target, byte flagByte)
    {
        var kind = EffectKindFromFlag(flagByte);

        if (kind >= ActiveEffectSlot.NoFlagKind)
            kind = ActiveEffectSlot.NoFlagKind;
        else
        {
            var counts = targets.GetEffectCounts(target);
            counts[kind] = (byte)(counts[kind] + 1);
        }

        var slots = session.Player.Attributes.ActiveEffects;
        var chosen = slots.Length - 1;
        var wasFree = false;

        for (var i = 0; i < slots.Length; i++)
        {
            if (!slots[i].Identity.IsActive || slots[i].Identity.Phase == ActiveEffectSlot.FreeSentinel)
            {
                chosen = i;
                wasFree = true;
                break;
            }
        }

        if (wasFree)
            slots[chosen].Clear();

        slots[chosen].Identity.IsActive = true;
        slots[chosen].Identity.EffectKind = (byte)kind;
        slots[chosen].Identity.Phase = 0;
        return chosen;
    }

    private void FormatEffectMessage(int slotIndex, ushort flagWord)
    {
        if (flagWord == LevelMagicConstants.StatusFlagDead || (uint)slotIndex >= ActiveEffectSlot.SlotCount)
            return;

        var slot = session.Player.Attributes.ActiveEffects[slotIndex];
        int msgKind = slot.Identity.EffectKind;

        if (msgKind == ActiveEffectSlot.NoFlagKind || msgKind == ActiveEffectSlot.FreeSentinel)
            return;

        if (msgKind >= ActiveEffectSlot.FirstDiseaseKind)
            msgKind = 0;

        var magicTables = content.Catalog.Tables.Magic;
        var effectName = (uint)msgKind < (uint)magicTables.EffectMessageNames.Length
            ? magicTables.EffectMessageNames[msgKind]
            : "affected";
        var formatted = targets.IsPlayerSlot(slot)
            ? magicTables.EffectYouAreFormat.Replace("%s", effectName, StringComparison.Ordinal)
            : LevelMagicRules.ReplaceFirstTwoPercentS(
                magicTables.EffectIsFormat, targets.ResolveSlotTargetName(slot), effectName);

        state.LastEffectMessage = formatted;
        state.World.EffectMessageTimerTicks = 15;
        motor.Messages.ShowEffectMessage(formatted, 15);
    }

    private void ApplyDiseaseDeltas(int slotIndex, int diseaseIndex)
    {
        var magic = content.Catalog.Tables.Magic;

        if ((uint)slotIndex >= ActiveEffectSlot.SlotCount || (uint)diseaseIndex >= (uint)magic.DiseaseFieldLists.Length)
            return;

        var slot = session.Player.Attributes.ActiveEffects[slotIndex];
        var fields = magic.DiseaseFieldLists[diseaseIndex];

        for (var i = 0; i < fields.Length; i++)
        {
            var fieldId = fields[i];

            if (fieldId == 0xFF)
                break;

            var delta = RollDiseaseDelta(diseaseIndex);

            if (delta == null)
                return;

            if (fieldId < WorldPlayer.AttributeCount)
                slot.PhaseA.AttrDeltas[fieldId] = (sbyte)(byte)(delta.Value & 0xFF);
            else if (fieldId == 8)
                slot.PhaseA.HpDelta = delta.Value;
            else if (fieldId == 10)
                slot.PhaseA.SpDelta = delta.Value;
            else if (fieldId == 12)
                slot.PhaseA.FatigueDelta = delta.Value;
        }
    }

    private short? RollDiseaseDelta(int diseaseIndex)
    {
        var ranges = content.Catalog.Tables.Magic.DiseaseRanges;
        var lo = diseaseIndex * 2 + 1 < ranges.Length ? ranges[diseaseIndex * 2] : 1;
        var hi = diseaseIndex * 2 + 1 < ranges.Length ? ranges[diseaseIndex * 2 + 1] : 4;
        return lo == hi ? null : (short)(0 - session.Rng.Range(lo, hi));
    }
}
