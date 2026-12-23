namespace ArenaRE;

/// <summary>Advances world clock minute, hour, day, and week handlers including fatigue, level-ups, quests, and encounters.</summary>
[Level]
public class LevelClockTicker(
    AppArenaContent content,
    WorldSession session,
    WorldPlayerProgression progression,
    WorldPlayerRest rest,
    LevelClockRestState state,
    LevelEncounterRoller encounters,
    LevelActiveEffectStepper effects)
{
    private int pendingPostLevelUpFatigueMinutes;

    /// <summary>Advances the world clock one minute at a time for <paramref name="minutes"/> game minutes.</summary>
    public ClockTickResult AdvanceMinutes(uint minutes, int exhaustionDepth, Action<RolledEncounterInfo>? onEncounterTriggered)
    {
        if (minutes == 0)
            return default;

        RolledEncounterInfo? triggeredEnc = null;
        string? statusMsg = null;
        var suppressRemainingEncounters = false;

        for (uint step = 0; step < minutes; step++)
        {
            if (session.Player.IsDead)
                break;

            var adv = session.Clock.AdvanceOneMinute();
            var tick = StepClockTick(adv, exhaustionDepth, suppressRemainingEncounters, false, true, onEncounterTriggered);

            if (!string.IsNullOrEmpty(tick.StatusMessage))
                statusMsg = tick.StatusMessage;

            if (!tick.TriggeredEncounter.HasValue)
                continue;

            triggeredEnc = tick.TriggeredEncounter;

            if (tick.TriggeredEncounter.Value.JagarWarningTextId > 0)
                suppressRemainingEncounters = true;

            if (onEncounterTriggered != null)
            {
                if (!tick.TriggeredEncounter.Value.IsQuestAmbush)
                    onEncounterTriggered(tick.TriggeredEncounter.Value);
            }
            else
                break;
        }

        return new(triggeredEnc, statusMsg);
    }

    /// <summary>Processes day, hour, minute, sky-time, and weekly handlers for an applied <see cref="ClockAdvanceResult"/>.</summary>
    public ClockTickResult StepClockTick(
        ClockAdvanceResult advance,
        int exhaustionDepth,
        bool suppressEncounters,
        bool deferLevelUpBonusRoll,
        bool tickTimedSpellFlags) =>
        StepClockTick(advance, exhaustionDepth, suppressEncounters, deferLevelUpBonusRoll, tickTimedSpellFlags, null);

    /// <summary>Processes day, hour, minute, sky-time, and weekly handlers with an inline quest ambush callback.</summary>
    public ClockTickResult StepClockTick(
        ClockAdvanceResult advance,
        int exhaustionDepth,
        bool suppressEncounters,
        bool deferLevelUpBonusRoll,
        bool tickTimedSpellFlags,
        Action<RolledEncounterInfo>? onAmbushTriggered)
    {
        if (advance.MinutesElapsed <= 0
            && advance.HoursElapsed <= 0
            && advance.DaysElapsed <= 0
            && !advance.CrossedMidnight
            && !advance.CrossedWeek)
        {
            return default;
        }

        RolledEncounterInfo? triggeredEnc = null;
        string? statusMsg = null;

        ProcessDayChanges(Math.Max(advance.DaysElapsed, advance.CrossedMidnight ? 1 : 0));
        ProcessHourChanges(advance.HoursElapsed, suppressEncounters, ref triggeredEnc);
        ProcessMinuteChanges(
            advance.MinutesElapsed,
            exhaustionDepth,
            suppressEncounters,
            deferLevelUpBonusRoll,
            tickTimedSpellFlags,
            onAmbushTriggered,
            ref triggeredEnc,
            ref statusMsg);

        session.Clock.UpdateSkyTime();

        if (advance.CrossedWeek)
            rest.ResetWeeklyBlessing();

        return new(triggeredEnc, statusMsg);
    }

    /// <summary>Checks pending XP level-up eligibility and applies HP and bonus-point gains.</summary>
    public bool RunLevelUpCheck(out int levelsGained, out int hpGained, out int bonusPoints, bool deferBonusRoll)
    {
        levelsGained = 0;
        hpGained = 0;
        bonusPoints = 0;

        if (!content.IsLoaded || encounters.HasHostileEnemiesNearby() || state.IsResting)
            return false;

        var player = session.Player;
        var hasPendingFlag = (session.State.Flags.PendingFlags & LevelClockRules.PendingFlagLevelCheck) != 0
            || player.Status.PendingLevelCheck;

        if (!hasPendingFlag)
            return false;

        session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags & ~LevelClockRules.PendingFlagLevelCheck);
        var classDef = GetPlayerClassDef();
        var disabled = (session.State.Flags.GameFlags & LevelClockRules.GameFlagPauseClockEvents) != 0;
        var outcome = progression.ApplyLevelUp(session.Rng, classDef, disabled, false, false);

        if (!outcome.LeveledUp)
            return false;

        levelsGained = outcome.LevelsGained;
        hpGained = outcome.TotalHpGained;
        bonusPoints = deferBonusRoll ? 0 : PlayerXpRules.RollLevelUpBonusPoints(session.Rng, levelsGained, false);

        if (player.Attributes.AreAllBaseAttributesMaxed())
            player.Vitals.Hp = player.Vitals.MaxHp;

        effects.PlayLevelUpFanfare();
        return true;
    }

    /// <summary>Rolls deferred level-up attribute bonus points right before opening the character sheet.</summary>
    public int RollDeferredLevelUpBonusPoints(int levelsGained) =>
        PlayerXpRules.RollLevelUpBonusPoints(session.Rng, levelsGained, false);

    /// <summary>Runs any passive minute fatigue drain deferred across a live-3D level-up screen.</summary>
    public void FlushDeferredPostLevelUpFatigue()
    {
        if (pendingPostLevelUpFatigueMinutes <= 0)
            return;

        var count = pendingPostLevelUpFatigueMinutes;
        pendingPostLevelUpFatigueMinutes = 0;

        for (var i = 0; i < count && !session.Player.IsDead; i++)
        {
            var outcome = StepMinuteFatigue();

            if (outcome != ExhaustionOutcome.None)
                HandleExhaustionOutcome(outcome, 0);
        }
    }

    private void ProcessDayChanges(int daySteps)
    {
        for (var d = 0; d < daySteps; d++)
        {
            CheckDailyQuests();
            session.State.Flags.UiFlags = (ushort)(session.State.Flags.UiFlags & ~LevelClockRules.UiFlagHolidayShown);
            session.Geography.RollDailyWeather(session.Rng, session.Clock.Month);
            rest.RepairEquippedEquipmentForKnight();
        }
    }

    private void ProcessHourChanges(int hoursElapsed, bool suppressEncounters, ref RolledEncounterInfo? triggeredEnc)
    {
        for (var h = 0; h < hoursElapsed; h++)
        {
            CheckHourlyQuests();
            PruneExpiredRentedRooms();

            if (!suppressEncounters
                && (session.State.Flags.GameFlags & LevelClockRules.GameFlagPauseClockEvents) == 0
                && (session.Geography.Location.AreaKind == ArenaAreaKind.Wilderness || state.IsResting)
                && !triggeredEnc.HasValue
                && encounters.CheckRandomEncounter(out var hourEnc))
            {
                triggeredEnc = hourEnc;
            }
        }
    }

    private void ProcessMinuteChanges(
        int minutesElapsed,
        int exhaustionDepth,
        bool suppressEncounters,
        bool deferLevelUpBonusRoll,
        bool tickTimedSpellFlags,
        Action<RolledEncounterInfo>? onAmbushTriggered,
        ref RolledEncounterInfo? triggeredEnc,
        ref string? statusMsg)
    {
        var leveledUp = false;

        for (var m = 0; m < minutesElapsed; m++)
        {
            if (session.Player.IsDead)
                break;

            effects.ApplyCreatureAuras();

            if (tickTimedSpellFlags)
            {
                effects.TickTimedSpellFlags();
                effects.StepActiveEffectSlots();
            }

            effects.CheckAttributeDrainDeath();
            rest.StepDrunkenness(1);

            if (RunLevelUpCheck(out var gained, out _, out var bonus, deferLevelUpBonusRoll))
            {
                leveledUp = true;

                if (deferLevelUpBonusRoll)
                    state.PendingDeferredLevelUpCount += gained;
                else
                    state.PendingLevelUpBonusPoints += bonus;
            }

            if ((session.State.Flags.GameFlags & LevelClockRules.GameFlagPauseClockEvents) != 0)
                continue;

            if (leveledUp && deferLevelUpBonusRoll)
            {
                pendingPostLevelUpFatigueMinutes++;
            }
            else
            {
                var outcome = StepMinuteFatigue();

                if (outcome != ExhaustionOutcome.None)
                    statusMsg = HandleExhaustionOutcome(outcome, exhaustionDepth);
            }

            effects.StepUnderwaterBreath();

            if (!suppressEncounters && !session.Player.IsDead && !triggeredEnc.HasValue)
            {
                if (encounters.CheckQuestAmbush(onAmbushTriggered, out var ambushEnc))
                    triggeredEnc = ambushEnc;
                else if (encounters.IsPerMinuteEncounterAllowed() && encounters.CheckRandomEncounter(out var minEnc))
                    triggeredEnc = minEnc;
            }
        }
    }

    private ExhaustionOutcome StepMinuteFatigue()
    {
        var enemiesNear = encounters.HasHostileEnemiesNearby();
        var inUnsafeWater = effects.IsPlayerInUnsafeWater();
        var extraSwimTicks = inUnsafeWater
            ? (session.Player.Identity.RaceIndex == LevelClockRules.RaceArgonian
                ? WorldPlayer.SwimTicksArgonian
                : WorldPlayer.SwimTicksNormal)
            : 0;
        return rest.StepPassiveFatigue(state.IsResting, enemiesNear, inUnsafeWater, extraSwimTicks).Outcome;
    }

    private string HandleExhaustionOutcome(ExhaustionOutcome outcome, int exhaustionDepth)
    {
        var exhaustMsgs = content.Catalog.Tables.Domains.LevelSim.RestAndVision.ExhaustMessages;

        if (outcome == ExhaustionOutcome.DiedInCombat)
        {
            effects.KillPlayer();
            return exhaustMsgs.Fight;
        }

        if (outcome == ExhaustionOutcome.Drowned)
        {
            effects.KillPlayer();
            return exhaustMsgs.Drown;
        }

        if (exhaustionDepth >= LevelClockRules.MaxExhaustionDepth)
            return exhaustMsgs.Collapse;

        state.RegenKind = 1;
        var classDef = content.IsLoaded ? GetPlayerClassDef() : (ClassDef?)null;
        rest.ApplyRestHeal(1, 1, classDef);
        AdvanceMinutes(WorldClock.MinutesPerHour, exhaustionDepth + 1, null);
        return exhaustMsgs.Collapse;
    }

    private void CheckDailyQuests()
    {
        var quests = session.Quests.Slots.SideQuests;

        for (var i = quests.Count - 1; i >= 0; i--)
        {
            if (!quests[i].IsCompleted && quests[i].RemainingHours <= 0)
                quests.RemoveAt(i);
        }
    }

    private void CheckHourlyQuests()
    {
        var quests = session.Quests.Slots.SideQuests;

        for (var i = quests.Count - 1; i >= 0; i--)
        {
            var q = quests[i];

            if (q.IsCompleted)
                continue;

            var remaining = q.RemainingHours - 1;

            if (remaining <= 0)
                quests.RemoveAt(i);
            else
                quests[i] = q with { RemainingHours = remaining };
        }
    }

    private void PruneExpiredRentedRooms()
    {
        var rooms = session.Player.Pack.RentedRooms;
        var now = session.Clock.TotalMinutes;

        for (var i = rooms.Count - 1; i >= 0; i--)
        {
            if ((int)(rooms[i].ExpiresAtMinute - now) <= 0)
                rooms.RemoveAt(i);
        }
    }

    private ClassDef GetPlayerClassDef()
    {
        var classes = content.Catalog.Characters.Classes;
        return classes[Math.Clamp(session.Player.Identity.ClassIndex, 0, classes.Count - 1)];
    }
}
