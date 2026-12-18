namespace ArenaRE;

/// <summary>Shared level-scoped resting counters, ambush countdown, and pending level-up queues.</summary>
[Level]
public class LevelClockRestState
{
    private bool isResting;
    private bool isCountdownRest;
    private int activeRestHours;
    private int activeRestSubStep;
    private byte regenKind;
    private int ambushCountdown = LevelClockRules.AmbushCountdownMin;
    private int pendingLevelUpBonusPoints;
    private int pendingDeferredLevelUpCount;

    /// <summary>Gets or sets whether the player is currently resting.</summary>
    public bool IsResting
    {
        get => isResting;
        set => isResting = value;
    }

    /// <summary>Gets or sets whether active rest is a fixed-hour countdown.</summary>
    public bool IsCountdownRest
    {
        get => isCountdownRest;
        set => isCountdownRest = value;
    }

    /// <summary>Gets or sets the active rest hour counter.</summary>
    public int ActiveRestHours
    {
        get => activeRestHours;
        set => activeRestHours = Math.Max(0, value);
    }

    /// <summary>Gets or sets the 0..2 camp 20-minute slice counter.</summary>
    public int ActiveRestSubStep
    {
        get => activeRestSubStep;
        set => activeRestSubStep = Math.Clamp(value, 0, LevelClockRules.CampSlicesPerHour);
    }

    /// <summary>Gets or sets the active rest regeneration kind index (0=camp, 1=collapse, 0..4=tavern room).</summary>
    public byte RegenKind
    {
        get => regenKind;
        set => regenKind = value;
    }

    /// <summary>Gets or sets remaining game minutes until the next quest ambush roll.</summary>
    public int AmbushCountdown
    {
        get => ambushCountdown;
        set => ambushCountdown = Math.Max(0, value);
    }

    /// <summary>Gets or sets queued level-up attribute bonus points.</summary>
    public int PendingLevelUpBonusPoints
    {
        get => pendingLevelUpBonusPoints;
        set => pendingLevelUpBonusPoints = value;
    }

    /// <summary>Gets or sets queued deferred level-up count whose bonus points roll when the modal closes.</summary>
    public int PendingDeferredLevelUpCount
    {
        get => pendingDeferredLevelUpCount;
        set => pendingDeferredLevelUpCount = value;
    }
}
