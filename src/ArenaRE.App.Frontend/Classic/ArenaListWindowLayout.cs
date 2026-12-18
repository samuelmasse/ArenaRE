namespace ArenaRE;

/// <summary>Hit-test layout produced by <see cref="AppUiToolkit"/> popup list and HUD bar-list drawing.</summary>
public readonly record struct ArenaListWindowLayout(
    Box2i UpRect,
    Box2i DownRect,
    Box2i ScrollbarRect,
    Box2i LinesRect,
    int RowHeight,
    int VisibleRows)
{
    /// <summary>Returns the visible row index (0..VisibleRows-1) under <paramref name="cursor"/>, or -1.</summary>
    public int HitTestRow(Vec2i cursor)
    {
        if (cursor.X < LinesRect.Min.X
            || cursor.X > LinesRect.Max.X
            || cursor.Y < LinesRect.Min.Y
            || cursor.Y >= LinesRect.Max.Y)
        {
            return -1;
        }

        var row = (cursor.Y - LinesRect.Min.Y) / Math.Max(1, RowHeight);
        return row >= 0 && row < VisibleRows ? row : -1;
    }
}
