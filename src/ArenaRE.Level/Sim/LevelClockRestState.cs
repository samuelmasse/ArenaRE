namespace ArenaRE;

/// <summary>Shared level-scoped resting counters, ambush countdown, and pending level-up queues.</summary>
[Level]
public class LevelClockRestState
{
    private const byte RestFlagResting = 0b0000_0001;
    private const byte RestFlagCountdown = 0b0000_0010;

    private byte restFlags;
    private int activeRestHours;
    private int activeRestSubStep;
    private byte regenKind;
    private int ambushCountdown = LevelClockRules.AmbushCountdownMin;
    private int pendingLevelUpBonusPoints;
    private int pendingDeferredLevelUpCount;
    private string? pendingAmbushMessage;
    private ExhaustionOutcome pendingExhaustionOutcome;
    private string? pendingExhaustionMessage;

    /// <summary>Gets or sets whether the player is currently resting.</summary>
    public bool IsResting
    {
        get => (restFlags & RestFlagResting) != 0;
        set => restFlags = value ? (byte)(restFlags | RestFlagResting) : (byte)(restFlags & ~RestFlagResting);
    }

    /// <summary>Gets or sets whether active rest is a fixed-hour countdown.</summary>
    public bool IsCountdownRest
    {
        get => (restFlags & RestFlagCountdown) != 0;
        set => restFlags = value ? (byte)(restFlags | RestFlagCountdown) : (byte)(restFlags & ~RestFlagCountdown);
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

    /// <summary>Gets or sets a queued wrapped quest ambush announcement waiting to open over 3D play.</summary>
    public string? PendingAmbushMessage
    {
        get => pendingAmbushMessage;
        set => pendingAmbushMessage = value;
    }

    /// <summary>Gets or sets a deferred live-3D exhaustion outcome awaiting modal dismissal.</summary>
    public ExhaustionOutcome PendingExhaustionOutcome
    {
        get => pendingExhaustionOutcome;
        set => pendingExhaustionOutcome = value;
    }

    /// <summary>Gets or sets the blocking exhaustion message text awaiting modal dismissal.</summary>
    public string? PendingExhaustionMessage
    {
        get => pendingExhaustionMessage;
        set => pendingExhaustionMessage = value;
    }
}
