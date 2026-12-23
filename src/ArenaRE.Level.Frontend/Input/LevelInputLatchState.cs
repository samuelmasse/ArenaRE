namespace ArenaRE;

/// <summary>Mouse button edge-latch and raw mickey delta state for <see cref="LevelInputController"/>.</summary>
public struct LevelInputLatchState
{
    public Vec2i RawDelta;
    public bool PrevLeftDown;
    public bool PrevRightDown;
    public byte HoldLeftLatchMode;
    public bool LeftReleased;
    public bool RightDragActive;
    public bool RightDraggedAsSwing;
    public bool HasPrevCursor;
}
