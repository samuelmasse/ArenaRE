namespace ArenaRE;

/// <summary>Mouse button edge-latch and raw mickey delta state for <see cref="LevelInputController"/>.</summary>
public struct LevelInputLatchState
{
    public int RawDeltaX;
    public int RawDeltaY;
    public bool PrevLeftDown;
    public bool PrevRightDown;
    public bool LeftReleased;
    public bool RightDragActive;
    public bool RightDraggedAsSwing;
    public bool HasPrevCursor;
}
