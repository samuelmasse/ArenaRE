namespace ArenaRE;

/// <summary>Cursor position, drag accumulation, and viewport region state for <see cref="LevelInputController"/>.</summary>
public struct LevelInputPointerState
{
    public Vec2i CursorPos;
    public Vec2i LastDragCursor;
    public Vec2i PrevCursorForDelta;
    public Vec2i RightPressStart;
    public Vec2i LastInspectCursor;
    public int DragAccumX;
    public int DragAccumY;
    public int ActiveCursorRegion;
}
