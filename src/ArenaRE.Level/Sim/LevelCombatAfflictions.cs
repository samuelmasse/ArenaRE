namespace ArenaRE;

/// <summary>Handles creature paralysis and disease on-hit afflictions, Magic Shield absorption, low-HP alerts, and player death.</summary>
[Level]
public class LevelCombatAfflictions(
    AppArenaContent content,
    WorldSession session,
    LevelPlayerMotor motor,
    LevelSoundQueue sounds,
    LevelCombatState state,
    LevelCombatEffects effects)
{
    /// <summary>Rolls and applies a creature's special on-hit paralysis or disease affliction.</summary>
    public void ResolveCreatureSpecialAttack(EntMutIdx attacker)
    {
        var creatureType = attacker.CreatureTypeId;
        var chance = creatureType == LevelCombatRules.CreatureTypeVampire ? 5 : ReadSpecialAttackChance(creatureType);

        if (chance <= 0 || RollPercent() > chance)
            return;

        var effectRoll = (byte)RollPercent();

        if (TryParalyzePlayer(effectRoll, creatureType))
        {
            state.NotifySpecialAttack(creatureType, CreatureSpecialAttackOutcome.Paralyzed, -1);
            return;
        }

        var (outcome, diseaseId) = TryInfectPlayer(effectRoll, creatureType);

        if (outcome != CreatureSpecialAttackOutcome.None)
            state.NotifySpecialAttack(creatureType, outcome, diseaseId);
    }

    /// <summary>Absorbs incoming damage through the player's Magic Shield and returns remaining damage.</summary>
    public ushort AbsorbMagicShieldDamage(ushort damage)
    {
        var player = session.Player;
        var signedDmg = (short)damage;
        var negative = signedDmg < 0;
        var mag = negative ? (ushort)(0u - damage) : damage;
        var through = mag;

        if (player.Vitals.MagicShield > 0)
        {
            var remaining = (short)(ushort)(player.Vitals.MagicShield - mag);

            if (remaining >= 0)
            {
                player.Vitals.MagicShield = remaining;
                through = 0;
            }
            else
            {
                player.Vitals.MagicShield = 0;
                through = (ushort)(0u - (ushort)remaining);
            }
        }

        return negative ? (ushort)(0u - through) : through;
    }

    /// <summary>Updates the low-HP indicator flag and bumps the HUD redraw serial when low.</summary>
    public void UpdatePlayerLowHpFlag()
    {
        var player = session.Player;
        var threshold = (ushort)(Math.Max(1, player.Vitals.MaxHp) / 10);
        var low = (ushort)player.Vitals.Hp <= threshold;
        state.IsPlayerLowHp = low;

        if (low)
            state.Cooldowns.LowHpRedrawSerial++;
    }

    /// <summary>Marks the player dead, clears active effects and projectiles, plays death SFX, and posts the obituary banner.</summary>
    public void KillPlayer(string killerName)
    {
        var player = session.Player;
        player.Status.StatusFlags = (ushort)((player.Status.StatusFlags & 0xFF00) | LevelCombatRules.StatusFlagDead);
        player.Status.ActiveDiseaseId = -1;

        for (var i = 0; i < player.Attributes.ActiveEffects.Length; i++)
            player.Attributes.ActiveEffects[i].Clear();

        effects.ClearSpellProjectiles();
        sounds.Enqueue(player.Identity.IsFemale ? "FDIE.VOC" : "MDIE.VOC", 1.0f);
        motor.ShowMessage($"You have been slain by a {killerName}!", 120);
    }

    private bool TryParalyzePlayer(byte effectRoll, int creatureType)
    {
        var player = session.Player;

        if ((player.Status.TimedSpellFlags & LevelCombatRules.TimedFlagImmuneSpecial) != 0
            || player.Identity.RaceIndex == LevelCombatRules.RaceHighElf
            || player.Identity.ClassByte == LevelCombatRules.ClassKnight
            || (creatureType != LevelCombatRules.CreatureTypeLizardMan
                && creatureType != LevelCombatRules.CreatureTypeSpider)
            || effectRoll >= player.Vitals.Derived.Tiers.TierB)
        {
            return false;
        }

        var turns = session.Rng.RollExclusive(6) + 1;
        ApplyPlayerTimedAffliction(
            LevelCombatRules.StatusFlagParalyzed, 6, 1, turns, 1, ActiveEffectSlot.PhaseBFreeAtOnce, -1);
        return true;
    }

    private (CreatureSpecialAttackOutcome Outcome, int DiseaseId) TryInfectPlayer(byte effectRoll, int creatureType)
    {
        var player = session.Player;

        if ((player.Status.TimedSpellFlags & LevelCombatRules.TimedFlagImmuneSpecial) != 0
            || player.Identity.ClassByte == LevelCombatRules.ClassBarbarian
            || effectRoll >= player.Vitals.Derived.Tiers.TierB)
        {
            return (CreatureSpecialAttackOutcome.None, -1);
        }

        var magic = content.Catalog.Tables.Magic;
        var carrierIdx = FindCarrierIndex(magic.DiseaseCarrierTypes, (byte)creatureType);

        if (carrierIdx < 0 || carrierIdx >= magic.DiseaseLists.Length)
            return (CreatureSpecialAttackOutcome.None, -1);

        var diseaseList = magic.DiseaseLists[carrierIdx];

        if (diseaseList.Length == 0)
            return (CreatureSpecialAttackOutcome.None, -1);

        var rawDiseaseCode = diseaseList[session.Rng.RollExclusive(diseaseList.Length)];
        var diseaseIndex = rawDiseaseCode >= ActiveEffectSlot.FirstDiseaseKind
            ? rawDiseaseCode - ActiveEffectSlot.FirstDiseaseKind
            : rawDiseaseCode;
        var duration = LevelCombatRules.MinutesPerDay;
        var phaseBMode = ActiveEffectSlot.PhaseBEndlessA;

        if (IsTimedDisease(rawDiseaseCode))
        {
            var days = session.Rng.Range(LevelCombatRules.DiseaseMinDays, LevelCombatRules.DiseaseMaxDaysExclusive);
            duration = days * LevelCombatRules.MinutesPerDay;
            phaseBMode = ActiveEffectSlot.PhaseBFreeAtOnce;
        }

        if ((player.Status.StatusFlags & LevelCombatRules.StatusFlagDisease) != 0)
            return (CreatureSpecialAttackOutcome.AlreadyDiseased, diseaseIndex);

        var slot = ApplyPlayerTimedAffliction(
            LevelCombatRules.StatusFlagDisease, rawDiseaseCode, LevelCombatRules.MinutesPerDay, duration, 1, phaseBMode,
            diseaseIndex);
        player.Status.ActiveDiseaseId = diseaseIndex;

        if (slot != null)
            PopulateDiseaseDeltas(slot, diseaseIndex);

        return (CreatureSpecialAttackOutcome.Infected, diseaseIndex);
    }

    private ActiveEffectSlot? ApplyPlayerTimedAffliction(
        ushort statusFlag,
        byte effectKind,
        int periodMinutes,
        int durationMinutes,
        int phaseBPeriod,
        ushort phaseBMode,
        int diseaseId)
    {
        var player = session.Player;

        if ((player.Status.StatusFlags & statusFlag) != 0)
            return null;

        player.Status.StatusFlags |= statusFlag;
        var slots = player.Attributes.ActiveEffects;
        var chosen = slots[^1];

        for (var i = 0; i < slots.Length; i++)
        {
            if (!slots[i].Identity.IsActive)
            {
                chosen = slots[i];
                break;
            }
        }

        chosen.Clear();
        chosen.Identity.IsActive = true;
        chosen.Identity.Flags = statusFlag;
        chosen.Identity.EffectKind = effectKind;
        chosen.Identity.Phase = 0;
        chosen.Timing.TimerMinutes = 1;
        chosen.Timing.PeriodMinutes = periodMinutes;
        chosen.Timing.RemainingTicks = Math.Max(1, durationMinutes);
        chosen.Timing.DurationMinutes = chosen.Timing.RemainingTicks;
        chosen.Timing.PhaseBTimerMinutes = 1;
        chosen.Timing.PhaseBPeriodMinutes = phaseBPeriod;
        chosen.Timing.PhaseBModeOrLeft = phaseBMode;
        chosen.Identity.DiseaseId = diseaseId;
        chosen.Target = new(ActiveEffectSlot.PlayerTargetOffset, ActiveEffectSlot.PlayerTargetSegment);
        player.Attributes.Attrs256.CopyTo(chosen.Snapshot.BaseAttrSnapshots);
        chosen.Snapshot.Hp = (ushort)Math.Clamp(player.Vitals.Hp, 0, ushort.MaxValue);
        chosen.Snapshot.Sp = (ushort)Math.Clamp(player.Vitals.Sp, 0, ushort.MaxValue);
        chosen.Snapshot.Fatigue = (ushort)Math.Clamp(player.Vitals.Fatigue, 0, ushort.MaxValue);

        ShowAfflictionMessage(statusFlag == LevelCombatRules.StatusFlagParalyzed ? 6 : 0);
        return chosen;
    }

    private void PopulateDiseaseDeltas(ActiveEffectSlot slot, int diseaseIndex)
    {
        var magic = content.Catalog.Tables.Magic;

        if ((uint)diseaseIndex >= (uint)magic.DiseaseFieldLists.Length)
            return;

        var fieldList = magic.DiseaseFieldLists[diseaseIndex];
        var rangeOffset = diseaseIndex * 2;

        if (rangeOffset + 1 >= magic.DiseaseRanges.Length)
            return;

        var lo = magic.DiseaseRanges[rangeOffset];
        var hi = magic.DiseaseRanges[rangeOffset + 1];

        for (var i = 0; i < fieldList.Length; i++)
        {
            var fieldId = fieldList[i];
            var rolled = hi > lo ? session.Rng.Range(lo, hi) : lo;
            var negDelta = (short)(0 - rolled);

            if (fieldId < WorldPlayer.AttributeCount)
                slot.PhaseA.AttrDeltas[fieldId] = (sbyte)negDelta;
            else if (fieldId == 8)
                slot.PhaseA.HpDelta = negDelta;
            else if (fieldId == 10)
                slot.PhaseA.SpDelta = negDelta;
            else if (fieldId == 12)
                slot.PhaseA.FatigueDelta = negDelta;
        }
    }

    private bool IsTimedDisease(byte rawDiseaseCode)
    {
        var timed = content.Catalog.Tables.Magic.TimedDiseaseIds;

        for (var i = 0; i < timed.Length; i++)
        {
            if (timed[i] == rawDiseaseCode)
                return true;
        }

        return false;
    }

    private int ReadSpecialAttackChance(int creatureTypeId)
    {
        if (creatureTypeId > 0)
        {
            var table = content.Catalog.Tables.Domains.LevelSim.CombatAndAi.SpecialAttackChances;
            var offset = creatureTypeId - 1;

            if ((uint)offset < (uint)table.Length)
                return table[offset];
        }

        var idx = LevelCombatMath.ResolveMonsterTableIndex(creatureTypeId);
        return (sbyte)content.Catalog.Tables.Combat.CreatureAuraOrSpecialTable[idx];
    }

    private void ShowAfflictionMessage(int messageKind)
    {
        var magic = content.Catalog.Tables.Magic;

        if ((uint)messageKind < (uint)magic.EffectMessageNames.Length
            && magic.EffectYouAreFormat.Contains("%s", StringComparison.Ordinal))
        {
            var msg = magic.EffectYouAreFormat.Replace("%s", magic.EffectMessageNames[messageKind], StringComparison.Ordinal);
            motor.Messages.ShowEffectMessage(msg, 15);
            return;
        }

        motor.Messages.ShowEffectMessage(messageKind == 6 ? "You are Paralyzed." : "You are Diseased.", 15);
    }

    private ushort RollPercent() => (ushort)(session.Rng.Next() % 100u);

    private static int FindCarrierIndex(byte[] carriers, byte creatureType)
    {
        for (var i = 0; i < carriers.Length; i++)
        {
            if (carriers[i] == creatureType)
                return i;
        }

        return -1;
    }
}
