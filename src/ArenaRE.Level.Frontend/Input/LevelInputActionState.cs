namespace ArenaRE;

/// <summary>Modifier, swing sector, and recent HUD action state for <see cref="LevelInputController"/>.</summary>
public struct LevelInputActionState
{
    public bool ShiftHeld;
    public bool LastInteractWasMouseClick;
    public int LastSwingSector;
    public HudButtonId LastRightClickedHudButton;
}
