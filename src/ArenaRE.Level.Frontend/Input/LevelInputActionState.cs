namespace ArenaRE;

/// <summary>Modifier, swing sector, widescreen pointer, cursor override, and recent HUD action state.</summary>
public struct LevelInputActionState
{
    public bool ShiftHeld;
    public bool LastInteractWasMouseClick;
    public bool LastUiActionWasHudBarClick;
    public bool LastUiActionWasRightRelease;
    public int LastSwingSector;
    public uint HotkeyLatchedMask;
    public LevelInputWidescreenState Widescreen;
    public LevelInputOverrideState Overrides;
}
