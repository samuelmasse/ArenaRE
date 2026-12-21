namespace ArenaRE;

/// <summary>Shared level-scoped door animation, transition, riddle, modal, Open-spell, and trigger guard state.</summary>
[Level]
public class LevelDoorState
{
    private readonly List<ActiveDoorEntry> activeDoors = [];
    private LevelTransitionRequest? pendingTransition;
    private RiddlePromptState? pendingRiddle;
    private string? pendingModalMessage;
    private (Vec2i Tile, ushort Wall)? pendingKeyDoorOpen;
    private int openSpellPower;
    private int lastTriggerTextId = -1;
    private int lastTriggerSoundId = -1;
    private bool wallTriggerDispatched;

    /// <summary>Gets the active opening or closing voxel doors.</summary>
    public List<ActiveDoorEntry> ActiveDoors => activeDoors;

    /// <summary>Gets or sets any pending floor, interior, gate, or shop transition.</summary>
    public LevelTransitionRequest? PendingTransition
    {
        get => pendingTransition;
        set => pendingTransition = value;
    }

    /// <summary>Gets or sets any pending riddle prompt waiting for keyboard input.</summary>
    public RiddlePromptState? PendingRiddle
    {
        get => pendingRiddle;
        set => pendingRiddle = value;
    }

    /// <summary>Gets or sets any pending key pickup or unlock modal message.</summary>
    public string? PendingModalMessage
    {
        get => pendingModalMessage;
        set => pendingModalMessage = value;
    }

    /// <summary>Gets or sets any key-unlocked door waiting to open after its modal dismisses.</summary>
    public (Vec2i Tile, ushort Wall)? PendingKeyDoorOpen
    {
        get => pendingKeyDoorOpen;
        set => pendingKeyDoorOpen = value;
    }

    /// <summary>Gets or sets active Open spell power awaiting a door or building lock.</summary>
    public int OpenSpellPower
    {
        get => openSpellPower;
        set => openSpellPower = Math.Max(0, value);
    }

    /// <summary>Gets or sets the last fired step-on floor trigger text ID (-1 when off a trigger square).</summary>
    public int LastTriggerTextId
    {
        get => lastTriggerTextId;
        set => lastTriggerTextId = value;
    }

    /// <summary>Gets or sets the last fired step-on floor trigger sound ID (-1 when off a trigger square).</summary>
    public int LastTriggerSoundId
    {
        get => lastTriggerSoundId;
        set => lastTriggerSoundId = value;
    }

    /// <summary>Gets or sets whether a building or wall trigger dispatched during the current tick.</summary>
    public bool WallTriggerDispatched
    {
        get => wallTriggerDispatched;
        set => wallTriggerDispatched = value;
    }
}
