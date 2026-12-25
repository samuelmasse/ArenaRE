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
    private int pendingPostLevelUpEncounterChecks;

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
            else break;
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

        return true;
    }

    /// <summary>Rolls deferred level-up attribute bonus points right before opening the character sheet.</summary>
    public int RollDeferredLevelUpBonusPoints(int levelsGained) =>
        PlayerXpRules.RollLevelUpBonusPoints(session.Rng, levelsGained, false);

    /// <summary>Runs any passive minute fatigue, breath, and encounter checks deferred across a live-3D level-up screen.</summary>
    public RolledEncounterInfo? FlushDeferredPostLevelUpFatigue() => FlushDeferredPostLevelUpFatigue(null);

    /// <summary>Runs any passive minute fatigue, breath, and encounter checks deferred across a live-3D level-up screen.</summary>
    public RolledEncounterInfo? FlushDeferredPostLevelUpFatigue(Action<RolledEncounterInfo>? onAmbushTriggered)
    {
        if (pendingPostLevelUpFatigueMinutes <= 0)
            return null;

        var count = pendingPostLevelUpFatigueMinutes;
        var encChecks = pendingPostLevelUpEncounterChecks;
        pendingPostLevelUpFatigueMinutes = 0;
        pendingPostLevelUpEncounterChecks = 0;
        RolledEncounterInfo? triggeredEnc = null;

        for (var i = 0; i < count && !session.Player.IsDead; i++)
        {
            var outcome = StepMinuteFatigue();

            if (outcome != ExhaustionOutcome.None)
                HandleExhaustionOutcome(outcome, 0);

            effects.StepUnderwaterBreath();

            if (i >= encChecks || session.Player.IsDead || triggeredEnc.HasValue)
                continue;

            if (encounters.CheckQuestAmbush(onAmbushTriggered, out var ambushEnc))
                triggeredEnc = ambushEnc;
            else if (encounters.IsPerMinuteEncounterAllowed() && encounters.CheckRandomEncounter(out var minEnc))
                triggeredEnc = minEnc;
        }

        return triggeredEnc;
    }

    private void ProcessDayChanges(int daySteps)
    {
        for (var d = 0; d < daySteps; d++)
        {
            if (content.IsLoaded)
                new WorldQuestDeadlines(content, session.Rng, session.Quests).CheckDailyTavernErrands(session.Clock.TotalMinutes, state.IsResting, false);
            else LevelClockRules.PruneExpiredDailyQuests(session.Quests.Slots.SideQuests);

            session.State.Flags.UiFlags = (ushort)(session.State.Flags.UiFlags & ~LevelClockRules.UiFlagHolidayShown);
            session.Geography.RollDailyWeather(session.Rng, session.Clock.Month);
            rest.RepairEquippedEquipmentForKnight();
        }
    }

    private void ProcessHourChanges(int hoursElapsed, bool suppressEncounters, ref RolledEncounterInfo? triggeredEnc)
    {
        for (var h = 0; h < hoursElapsed; h++)
        {
            if (content.IsLoaded)
            {
                var hourlyEvents = new WorldQuestDeadlines(content, session.Rng, session.Quests)
                    .CheckHourlyPalaceQuests(session.Clock.TotalMinutes, session.ActiveCityData, out var updatedCityData);

                if (updatedCityData != null && !ReferenceEquals(updatedCityData, session.ActiveCityData))
                    session.SetActiveCityData(updatedCityData);

                if (hourlyEvents.Count == 0)
                    LevelClockRules.StepHourlyQuests(session.Quests.Slots.SideQuests);
            }
            else LevelClockRules.StepHourlyQuests(session.Quests.Slots.SideQuests);

            LevelClockRules.PruneExpiredRentedRooms(session.Player.Pack.RentedRooms, session.Clock.TotalMinutes);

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

            StepSingleMinute(
                exhaustionDepth, suppressEncounters, deferLevelUpBonusRoll, tickTimedSpellFlags,
                onAmbushTriggered, ref leveledUp, ref triggeredEnc, ref statusMsg);
        }
    }

    private void StepSingleMinute(
        int exhaustionDepth, bool suppressEncounters, bool deferLevelUpBonusRoll, bool tickTimedSpellFlags,
        Action<RolledEncounterInfo>? onAmbushTriggered,
        ref bool leveledUp, ref RolledEncounterInfo? triggeredEnc, ref string? statusMsg)
    {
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
            else state.PendingLevelUpBonusPoints += bonus;
        }

        if ((session.State.Flags.GameFlags & LevelClockRules.GameFlagPauseClockEvents) != 0)
            return;

        if (leveledUp && deferLevelUpBonusRoll)
        {
            pendingPostLevelUpFatigueMinutes++;

            if (!suppressEncounters)
                pendingPostLevelUpEncounterChecks++;

            return;
        }

        if (StepMinuteFatigue() is var outcome && outcome != ExhaustionOutcome.None)
            statusMsg = HandleExhaustionOutcome(outcome, exhaustionDepth);

        effects.StepUnderwaterBreath();

        if (suppressEncounters || session.Player.IsDead || triggeredEnc.HasValue)
            return;

        if (encounters.CheckQuestAmbush(onAmbushTriggered, out var ambushEnc))
            triggeredEnc = ambushEnc;
        else if (encounters.IsPerMinuteEncounterAllowed() && encounters.CheckRandomEncounter(out var minEnc))
            triggeredEnc = minEnc;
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

    /// <summary>Executes deferred exhaustion recovery or death after its blocking modal closes.</summary>
    public void CompleteDeferredExhaustion(ExhaustionOutcome outcome)
    {
        if (outcome != ExhaustionOutcome.Collapsed)
            effects.KillPlayer();
        else ApplyCollapseRecovery(1);
    }

    private string HandleExhaustionOutcome(ExhaustionOutcome outcome, int exhaustionDepth)
    {
        var exhaustMsgs = content.Catalog.Tables.Domains.LevelSim.RestAndVision.ExhaustMessages;
        var msg = outcome == ExhaustionOutcome.DiedInCombat
            ? exhaustMsgs.Fight
            : outcome == ExhaustionOutcome.Drowned ? exhaustMsgs.Drown : exhaustMsgs.Collapse;

        if (!state.IsResting && exhaustionDepth == 0)
        {
            state.PendingExhaustionOutcome = outcome;
            state.PendingExhaustionMessage = msg;
            return msg;
        }

        if (outcome != ExhaustionOutcome.Collapsed)
        {
            effects.KillPlayer();
            return msg;
        }

        if (exhaustionDepth < LevelClockRules.MaxExhaustionDepth)
            ApplyCollapseRecovery(exhaustionDepth + 1);

        return msg;
    }

    private void ApplyCollapseRecovery(int nextDepth)
    {
        session.State.Carryover.RestRegenKind = 1;
        var classDef = content.IsLoaded ? GetPlayerClassDef() : (ClassDef?)null;
        rest.ApplyRestHeal(1, 1, classDef);
        AdvanceMinutes(WorldClock.MinutesPerHour, nextDepth, null);
    }

    private ClassDef GetPlayerClassDef()
    {
        var classes = content.Catalog.Characters.Classes;
        return classes[Math.Clamp(session.Player.Identity.ClassIndex, 0, classes.Count - 1)];
    }
}
