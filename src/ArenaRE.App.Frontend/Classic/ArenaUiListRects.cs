namespace ArenaRE;

/// <summary>Scrollbar arrow, track, and row content rectangles for a popup list panel.</summary>
public readonly record struct ArenaUiListRects(
    Box2i UpRect,
    Box2i DownRect,
    Box2i ScrollRect,
    Box2i LinesRect);
