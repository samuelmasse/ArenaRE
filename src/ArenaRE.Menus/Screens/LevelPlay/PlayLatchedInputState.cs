namespace ArenaRE;

/// <summary>Edge-triggered inputs latched between 60 Hz renders until consumed by the next 18.2 Hz gameplay tick.</summary>
public struct PlayLatchedInputState
{
    /// <summary>Latched jump button press.</summary>
    public bool PendingJumpLatched;

    /// <summary>Latched running-jump modifier.</summary>
    public bool PendingRunningJumpLatched;

    /// <summary>Latched viewport interact or Space key press.</summary>
    public bool PendingInteractLatched;

    /// <summary>Whether the latched interact came from a mouse click rather than keyboard Space.</summary>
    public bool PendingInteractWasMouse;

    /// <summary>Classic cursor coordinate captured when the interact click occurred.</summary>
    public Vec2i PendingInteractCursor;

    /// <summary>Latched HUD or keyboard UI action.</summary>
    public LevelUiAction PendingUiActionLatched;

    /// <summary>Whether the latched UI action came from a HUD bar click rather than a hotkey.</summary>
    public bool PendingUiActionFromHudBar;

    /// <summary>Whether a HUD-bar right-mouse release should cancel armed spells and pilfering.</summary>
    public bool PendingRightReleaseCancel;

    /// <summary>Deferred actor, corpse, key, or flat click queued for the next render frame.</summary>
    public Vec2i? PendingActorClickPos;
}
