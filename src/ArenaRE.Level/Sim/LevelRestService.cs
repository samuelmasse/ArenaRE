namespace ArenaRE;

/// <summary>Executes hourly tavern rest, 20-minute field-camping slices, illegal rest guard response, and banners.</summary>
[Level]
public class LevelRestService(
    AppArenaContent content,
    WorldSession session,
    WorldPlayerRest rest,
    LevelClockRestState state,
    LevelEncounterRoller encounters,
    LevelClockTicker ticker,
    LevelRestRooms rooms)
{
    /// <summary>Initializes real-time field camping, applying the immediate 1-hour heal in countdown mode.</summary>
    public RestHealResult StartFieldRest(int requestedHours, bool isCountdown)
    {
        var classDef = GetPlayerClassDef();
        state.IsResting = true;
        state.IsCountdownRest = isCountdown;
        state.ActiveRestHours = isCountdown ? Math.Max(1, requestedHours) : 1;
        session.State.Carryover.RestRegenKind = 0;
        return isCountdown ? rest.ApplyRestHeal(1, 0, classDef) : default;
    }

    /// <summary>Ends active resting and clears resting counters.</summary>
    public void EndRest()
    {
        state.IsResting = false;
        state.ActiveRestHours = 0;
        state.ActiveRestSubStep = 0;
        state.IsCountdownRest = false;
    }

    /// <summary>Clears only the active resting flag without resetting the 20-minute sub-step counter.</summary>
    public void CancelRestKeepSubStep() => state.IsResting = false;

    /// <summary>Formats the field-rest top banner string from catalog templates.</summary>
    public string FormatActiveRestBanner(bool isCountdown, int hours) =>
        LevelClockRules.FormatActiveRestBanner(
            isCountdown,
            hours,
            content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestBanners);

    /// <summary>Returns whether the player's HP, SP, and fatigue are already at full recovery.</summary>
    public bool IsRestFullyRecovered() => rest.IsRestFullyRecovered();

    /// <summary>Evaluates main-quest dream eligibility and arms any pending dream spawn.</summary>
    public RestDreamInfo EvaluateAndArmRiaDream() => rooms.EvaluateAndArmRiaDream();

    /// <summary>Advances resting by one full game hour (60 minutes) for tavern room or instant rest.</summary>
    public RestHoursResult StepRestHour(bool isTavernRoom, int roomTier, bool isIllegalCityRest) =>
        StepRestHour(isTavernRoom, roomTier, isIllegalCityRest, false);

    /// <summary>Advances resting by one full game hour (60 minutes), optionally skipping repeated rented-room expiry checks.</summary>
    public RestHoursResult StepRestHour(
        bool isTavernRoom,
        int roomTier,
        bool isIllegalCityRest,
        bool skipInitialRoomCheck) =>
        StepRestHour(isTavernRoom, roomTier, isIllegalCityRest, skipInitialRoomCheck, null);

    /// <summary>Advances resting by one full game hour (60 minutes) with an inline encounter spawn callback.</summary>
    public RestHoursResult StepRestHour(
        bool isTavernRoom,
        int roomTier,
        bool isIllegalCityRest,
        bool skipInitialRoomCheck,
        Action<RolledEncounterInfo>? onEncounterTriggered)
    {
        var restMsgs = content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;

        if (TryBuildPreRestInterruption(isTavernRoom, roomTier, isIllegalCityRest, skipInitialRoomCheck, out var interrupted))
            return interrupted;

        var clockRes = ticker.AdvanceMinutes(WorldClock.MinutesPerHour, 0, onEncounterTriggered);

        if (session.Player.IsDead)
        {
            state.IsResting = false;
            return new(0, 0, RestOutcomeFlags.InterruptedByDeath, null, default, clockRes.StatusMessage);
        }

        if (clockRes.TriggeredEncounter.HasValue)
        {
            var encHeal = rest.ApplyRestHeal(1, session.State.Carryover.RestRegenKind, GetPlayerClassDef());
            state.ActiveRestHours++;

            if (isTavernRoom)
                rooms.UpdateRentedRoomAfterHour();

            state.IsResting = false;
            return new(
                1, encHeal.HpGained, RestOutcomeFlags.InterruptedByEncounter, clockRes.TriggeredEncounter, default, restMsgs.EnemiesInterrupted);
        }

        var healRes = rest.ApplyRestHeal(1, session.State.Carryover.RestRegenKind, GetPlayerClassDef());
        state.ActiveRestHours++;
        var roomExpired = isTavernRoom && rooms.UpdateRentedRoomAfterHour();
        var isFull = rest.IsRestFullyRecovered();
        var dream = !isTavernRoom && (isFull || roomExpired) ? rooms.EvaluateAndArmRiaDream() : default;

        if (!isTavernRoom && (isFull || roomExpired))
            state.IsResting = false;

        var flags = (isFull ? RestOutcomeFlags.FullyRecovered : RestOutcomeFlags.None)
            | (roomExpired ? RestOutcomeFlags.RoomExpired : RestOutcomeFlags.None);
        var msg = roomExpired ? restMsgs.RoomExpired : (isFull ? restMsgs.Rested : null);
        return new(1, healRes.HpGained, flags, null, dream, msg);
    }

    private bool TryBuildPreRestInterruption(
        bool isTavernRoom,
        int roomTier,
        bool isIllegalCityRest,
        bool skipInitialRoomCheck,
        out RestHoursResult result)
    {
        var restMsgs = content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;

        if (isIllegalCityRest)
        {
            state.IsResting = false;
            result = new(0, 0, RestOutcomeFlags.InterruptedByGuard, encounters.BuildCityGuardEncounter(), default, restMsgs.NotHere);
            return true;
        }

        state.IsResting = true;

        if (!isTavernRoom)
            session.State.Carryover.RestRegenKind = 0;

        if (isTavernRoom && !skipInitialRoomCheck && (!rooms.TryLoadActiveRentedRoom(out _, out var remHours) || remHours <= 0))
        {
            state.IsResting = false;
            result = new(0, 0, RestOutcomeFlags.RoomExpired, null, default, restMsgs.RoomExpired);
            return true;
        }

        result = default;
        return false;
    }

    /// <summary>Advances one 20-minute field-camping slice, healing and evaluating recovery/dreams on the 3rd slice.</summary>
    public RestHoursResult StepCamp20MinSlice(bool isCountdownMode, Action<RolledEncounterInfo>? onEncounterTriggered)
    {
        state.IsResting = true;
        state.IsCountdownRest = isCountdownMode;
        session.State.Carryover.RestRegenKind = 0;
        state.ActiveRestSubStep++;

        var clockRes = ticker.AdvanceMinutes(LevelClockRules.MinutesPerCampSlice, 0, onEncounterTriggered);

        if (session.Player.IsDead)
        {
            EndRest();
            return new(0, 0, RestOutcomeFlags.InterruptedByDeath, null, default, clockRes.StatusMessage);
        }

        var restMsgs = content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;

        if (onEncounterTriggered == null && clockRes.TriggeredEncounter.HasValue)
        {
            EndRest();
            return new(
                0,
                0,
                RestOutcomeFlags.InterruptedByEncounter,
                clockRes.TriggeredEncounter,
                default,
                restMsgs.EnemiesInterrupted);
        }

        if (clockRes.TriggeredEncounter is { JagarWarningTextId: > 0 })
            return default;

        if (state.ActiveRestSubStep < LevelClockRules.CampSlicesPerHour)
            return default;

        return FinishCampHourSlice(isCountdownMode);
    }

    /// <summary>Completes a field-rest 20-minute slice deferred across a Jagar Tharn warning vision.</summary>
    public RestHoursResult CompleteDeferredJagarRestSlice(out bool restCompleted, out bool isCountdownMode)
    {
        isCountdownMode = state.IsCountdownRest;
        restCompleted = false;

        if (state.ActiveRestSubStep < LevelClockRules.CampSlicesPerHour)
            return default;

        var res = FinishCampHourSlice(isCountdownMode);
        restCompleted = !state.IsResting;
        return res;
    }

    private RestHoursResult FinishCampHourSlice(bool isCountdownMode)
    {
        var restMsgs = content.Catalog.Tables.Domains.LevelSim.RestAndVision.RestMessages;
        state.ActiveRestSubStep = 0;
        var healRes = rest.ApplyRestHeal(1, 0, GetPlayerClassDef());
        state.ActiveRestHours = isCountdownMode ? Math.Max(0, state.ActiveRestHours - 1) : state.ActiveRestHours + 1;

        var isFull = rest.IsRestFullyRecovered();
        var done = isCountdownMode ? state.ActiveRestHours == 0 : isFull;
        var dream = default(RestDreamInfo);

        if (done)
        {
            EndRest();
            dream = rooms.EvaluateAndArmRiaDream();
        }

        var flags = isFull ? RestOutcomeFlags.FullyRecovered : RestOutcomeFlags.None;
        var msg = done ? (isCountdownMode ? restMsgs.Done : restMsgs.Rested) : null;
        return new(1, healRes.HpGained, flags, null, dream, msg);
    }

    private ClassDef? GetPlayerClassDef()
    {
        if (!content.IsLoaded)
            return null;

        var classes = content.Catalog.Characters.Classes;
        return classes[Math.Clamp(session.Player.Identity.ClassIndex, 0, classes.Count - 1)];
    }
}
