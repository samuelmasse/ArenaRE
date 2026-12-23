namespace ArenaRE;

/// <summary>Facade coordinating world clock progression, encounters, active effects, level-ups, and resting.</summary>
[Level]
public class LevelClockAndRestSystem(
    LevelClockRestState state,
    LevelEncounterRoller encounters,
    LevelClockTicker ticker,
    LevelRestRooms rooms,
    LevelRestService restService)
{
    /// <summary>Pending level-up check flag bit.</summary>
    public const ushort PendingFlagLevelCheck = LevelClockRules.PendingFlagLevelCheck;

    /// <summary>Gets whether the player is currently resting.</summary>
    public bool IsResting => state.IsResting;
    /// <summary>Gets whether active rest is a fixed-hour countdown.</summary>
    public bool IsCountdownRest => state.IsCountdownRest;
    /// <summary>Gets the active rest hour counter.</summary>
    public int ActiveRestHours => state.ActiveRestHours;

    /// <summary>Returns whether <paramref name="input"/> is non-empty and consists solely of ASCII decimal digits.</summary>
    public static bool ValidateRestHoursDigits(string? input) => LevelClockRules.ValidateRestHoursDigits(input);

    /// <summary>Processes world clock events for an already-applied <see cref="ClockAdvanceResult"/>.</summary>
    public ClockTickResult StepClockTick(ClockAdvanceResult advance) => StepClockTick(advance, false);

    /// <summary>Processes world clock events with optional deferred level-up bonus rolling.</summary>
    public ClockTickResult StepClockTick(ClockAdvanceResult advance, bool deferLevelUpBonusRoll) =>
        ticker.StepClockTick(advance, 0, false, deferLevelUpBonusRoll, false, null);

    /// <summary>Processes world clock events with deferred level-up bonus rolling and an inline quest ambush callback.</summary>
    public ClockTickResult StepClockTick(
        ClockAdvanceResult advance,
        bool deferLevelUpBonusRoll,
        Action<RolledEncounterInfo>? onAmbushTriggered) =>
        ticker.StepClockTick(advance, 0, false, deferLevelUpBonusRoll, false, onAmbushTriggered);

    /// <summary>Checks pending XP level-up eligibility and applies HP and bonus-point gains.</summary>
    public bool RunLevelUpCheck(out int levelsGained, out int hpGained, out int bonusPoints, bool deferBonusRoll) =>
        ticker.RunLevelUpCheck(out levelsGained, out hpGained, out bonusPoints, deferBonusRoll);

    /// <summary>Rolls deferred level-up attribute bonus points right before opening the character sheet.</summary>
    public int RollDeferredLevelUpBonusPoints(int levelsGained) =>
        ticker.RollDeferredLevelUpBonusPoints(levelsGained);

    /// <summary>Runs any passive minute fatigue drain deferred across a live-3D level-up screen.</summary>
    public void FlushDeferredPostLevelUpFatigue() => ticker.FlushDeferredPostLevelUpFatigue();

    /// <summary>Gets whether a deferred or rolled level-up notice is waiting to open at the end of this tick.</summary>
    public bool HasPendingLevelUp => state.PendingDeferredLevelUpCount > 0 || state.PendingLevelUpBonusPoints > 0;

    /// <summary>Gets whether a quest ambush announcement is queued to open over 3D play.</summary>
    public bool HasPendingAmbushMessage => !string.IsNullOrEmpty(state.PendingAmbushMessage);

    /// <summary>Queues a wrapped quest ambush announcement to open over 3D play.</summary>
    public void SetPendingAmbushMessage(string? message) => state.PendingAmbushMessage = message;

    /// <summary>Consumes and clears any queued quest ambush announcement.</summary>
    public string? ConsumePendingAmbushMessage()
    {
        var msg = state.PendingAmbushMessage;
        state.PendingAmbushMessage = null;
        return msg;
    }

    /// <summary>Consumes any pending level-up bonus points rolled during clock ticking.</summary>
    public int ConsumePendingLevelUpBonusPoints()
    {
        var pts = state.PendingLevelUpBonusPoints;
        state.PendingLevelUpBonusPoints = 0;
        return pts;
    }

    /// <summary>Consumes any pending deferred level-up count whose bonus points roll when the modal closes.</summary>
    public int ConsumePendingDeferredLevelUpCount()
    {
        var cnt = state.PendingDeferredLevelUpCount;
        state.PendingDeferredLevelUpCount = 0;
        return cnt;
    }

    /// <summary>Completes a deferred Main Quest encounter roll after Jagar Tharn's warning video finishes.</summary>
    public RolledEncounterInfo? CompleteDeferredJagarEncounter(int tableRow) =>
        encounters.CompleteDeferredJagarEncounter(tableRow);

    /// <summary>Returns whether any live hostile creature or hostile NPC actor is currently active in the level.</summary>
    public bool HasHostileEnemiesNearby() => encounters.HasHostileEnemiesNearby();

    /// <summary>Evaluates complete rest legality including tavern rooms, city loitering, hazards, and ailments.</summary>
    public RestLegalityResult EvaluateRestLegality() => rooms.EvaluateRestLegality();

    /// <summary>Locates the active rented tavern room for the current inn if more than 60 minutes remain.</summary>
    public bool TryLoadActiveRentedRoom(out RentedRoomRecord room, out int remainingHours) =>
        rooms.TryLoadActiveRentedRoom(out room, out remainingHours);

    /// <summary>Simulates hourly rest recovery to compute hours required for full recovery.</summary>
    public int ComputeHoursToFullRecovery(bool isTavernRoom, int roomTier) =>
        rooms.ComputeHoursToFullRecovery(isTavernRoom, roomTier);

    /// <summary>Places the player at a randomly chosen dream or tavern bedroom spawn tile.</summary>
    public bool PlaceDreamSpawn() => rooms.PlaceDreamSpawn();

    /// <summary>Initializes real-time field camping, applying the immediate 1-hour heal in countdown mode.</summary>
    public RestHealResult StartFieldRest(int requestedHours, bool isCountdown) =>
        restService.StartFieldRest(requestedHours, isCountdown);

    /// <summary>Formats the field-rest top banner string.</summary>
    public string FormatActiveRestBanner(bool isCountdown, int hours) =>
        restService.FormatActiveRestBanner(isCountdown, hours);

    /// <summary>Returns whether the player's HP, SP, and fatigue are at full recovery.</summary>
    public bool IsRestFullyRecovered() => restService.IsRestFullyRecovered();

    /// <summary>Evaluates main-quest dream eligibility and arms any pending dream spawn.</summary>
    public RestDreamInfo EvaluateAndArmRiaDream() => restService.EvaluateAndArmRiaDream();

    /// <summary>Advances resting by one full game hour (60 minutes).</summary>
    public RestHoursResult StepRestHour(bool isTavernRoom, int roomTier, bool isIllegalCityRest) =>
        restService.StepRestHour(isTavernRoom, roomTier, isIllegalCityRest);

    /// <summary>Advances resting by one full game hour (60 minutes), optionally skipping repeated rented-room expiry checks.</summary>
    public RestHoursResult StepRestHour(
        bool isTavernRoom,
        int roomTier,
        bool isIllegalCityRest,
        bool skipInitialRoomCheck) =>
        restService.StepRestHour(isTavernRoom, roomTier, isIllegalCityRest, skipInitialRoomCheck);

    /// <summary>Advances one 20-minute field-camping slice.</summary>
    public RestHoursResult StepCamp20MinSlice(bool isCountdownMode) =>
        restService.StepCamp20MinSlice(isCountdownMode, null);

    /// <summary>Advances one 20-minute field-camping slice with an immediate encounter callback.</summary>
    public RestHoursResult StepCamp20MinSlice(bool isCountdownMode, Action<RolledEncounterInfo>? onEncounterTriggered) =>
        restService.StepCamp20MinSlice(isCountdownMode, onEncounterTriggered);

    /// <summary>Ends active resting and clears resting counters.</summary>
    public void EndRest() => restService.EndRest();

    /// <summary>Clears only the active resting flag without resetting the 20-minute sub-step counter.</summary>
    public void CancelRestKeepSubStep() => restService.CancelRestKeepSubStep();
}
