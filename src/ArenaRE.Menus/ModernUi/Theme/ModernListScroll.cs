namespace ArenaRE;

/// <summary>
/// Reusable clamped scroll and selection state for windowed Modern UI lists supporting
/// keyboard stepping, mouse wheel accumulation, right-stick scrolling, and scrollbar scrubbing.
/// </summary>
public struct ModernListScroll
{
    private const float StickDeadzone = 0.35f;
    private const float StickRowsPerSecond = 8.5f;

    /// <summary>Total number of items in the backing list.</summary>
    public int TotalCount;
    /// <summary>Maximum number of rows displayed simultaneously.</summary>
    public int WindowSize;
    /// <summary>Number of rows currently visible in the active window.</summary>
    public int VisibleCount;
    /// <summary>0-based index of the first visible item.</summary>
    public int ScrollOffset;
    /// <summary>0-based index of the highlighted row within the visible window.</summary>
    public int SelectedSlot;
    /// <summary>Fractional mouse wheel accumulator for smooth trackpad and notched scroll wheels.</summary>
    public float WheelRemainder;
    /// <summary>Fractional right-stick row accumulator for smooth controller scrolling.</summary>
    public float StickAccum;

    /// <summary>Gets the maximum valid <see cref="ScrollOffset"/>.</summary>
    public readonly int MaxScrollOffset => Math.Max(0, TotalCount - Math.Max(1, WindowSize));

    /// <summary>Gets whether the backing list exceeds the visible window and needs scroll controls.</summary>
    public readonly bool CanScroll => TotalCount > Math.Max(1, WindowSize);

    /// <summary>Gets whether the list can scroll upward.</summary>
    public readonly bool CanScrollUp => ScrollOffset > 0;

    /// <summary>Gets whether the list can scroll downward.</summary>
    public readonly bool CanScrollDown => ScrollOffset < MaxScrollOffset;

    /// <summary>Gets the 0-based absolute index of the selected item, or -1 when empty.</summary>
    public readonly int SelectedAbs => VisibleCount > 0 ? ScrollOffset + SelectedSlot : -1;

    /// <summary>Gets the proportional thumb height fraction (0.16..1.0) for the retro vertical scrollbar.</summary>
    public readonly float ThumbSizeFrac => TotalCount > 0
        ? Math.Clamp((float)Math.Max(1, WindowSize) / TotalCount, 0.16f, 1f)
        : 1f;

    /// <summary>Gets the normalized scroll position (0.0..1.0) for the retro vertical scrollbar.</summary>
    public readonly float ThumbOffsetFrac => MaxScrollOffset > 0
        ? Math.Clamp((float)ScrollOffset / MaxScrollOffset, 0f, 1f)
        : 0f;

    /// <summary>Resets scroll and selection to the top of a window holding <paramref name="windowSize"/> rows.</summary>
    public void Reset(int windowSize)
    {
        TotalCount = 0;
        WindowSize = Math.Max(1, windowSize);
        VisibleCount = 0;
        ScrollOffset = 0;
        SelectedSlot = 0;
        WheelRemainder = 0f;
        StickAccum = 0f;
    }

    /// <summary>Synchronizes total item count and clamps scroll offset, visible count, and selection.</summary>
    public void SyncTotal(int totalCount, int windowSize)
    {
        WindowSize = Math.Max(1, windowSize);
        TotalCount = Math.Max(0, totalCount);
        ScrollOffset = Math.Clamp(ScrollOffset, 0, MaxScrollOffset);
        VisibleCount = Math.Min(WindowSize, Math.Max(0, TotalCount - ScrollOffset));
        SelectedSlot = VisibleCount > 0 ? Math.Clamp(SelectedSlot, 0, VisibleCount - 1) : 0;
    }

    /// <summary>Steps selection by <paramref name="deltaY"/> rows, scrolling the window only when needed.</summary>
    public bool StepSelection(int deltaY)
    {
        if (TotalCount <= 0 || deltaY == 0)
            return false;

        var prevAbs = Math.Clamp(ScrollOffset + SelectedSlot, 0, TotalCount - 1);
        var nextAbs = Math.Clamp(prevAbs + deltaY, 0, TotalCount - 1);
        return SelectAbsolute(nextAbs);
    }

    /// <summary>Selects absolute item index <paramref name="absIndex"/> and scrolls minimally to reveal it.</summary>
    public bool SelectAbsolute(int absIndex)
    {
        if (TotalCount <= 0)
            return false;

        var prevScroll = ScrollOffset;
        var prevSlot = SelectedSlot;
        var target = Math.Clamp(absIndex, 0, TotalCount - 1);

        if (target < ScrollOffset)
            ScrollOffset = target;
        else if (target >= ScrollOffset + WindowSize)
            ScrollOffset = target - WindowSize + 1;

        ScrollOffset = Math.Clamp(ScrollOffset, 0, MaxScrollOffset);
        VisibleCount = Math.Min(WindowSize, Math.Max(0, TotalCount - ScrollOffset));
        SelectedSlot = VisibleCount > 0 ? Math.Clamp(target - ScrollOffset, 0, VisibleCount - 1) : 0;
        return ScrollOffset != prevScroll || SelectedSlot != prevSlot;
    }

    /// <summary>Scrolls the viewport by <paramref name="deltaRows"/> without snapping selection back.</summary>
    public bool ScrollBy(int deltaRows)
    {
        if (deltaRows == 0 || MaxScrollOffset <= 0)
            return false;

        var next = Math.Clamp(ScrollOffset + deltaRows, 0, MaxScrollOffset);

        if (next == ScrollOffset)
            return false;

        ScrollOffset = next;
        VisibleCount = Math.Min(WindowSize, Math.Max(0, TotalCount - ScrollOffset));
        SelectedSlot = VisibleCount > 0 ? Math.Clamp(SelectedSlot, 0, VisibleCount - 1) : 0;
        return true;
    }

    /// <summary>Applies a raw mouse wheel delta (<paramref name="wheelY"/> &gt; 0 scrolls up, &lt; 0 scrolls down).</summary>
    public bool ScrollByWheel(float wheelY)
    {
        if (MathF.Abs(wheelY) < 0.001f || MaxScrollOffset <= 0)
            return false;

        WheelRemainder -= wheelY;
        var steps = (int)MathF.Truncate(WheelRemainder);

        if (steps == 0)
            return false;

        WheelRemainder -= steps;
        return ScrollBy(steps);
    }

    /// <summary>Applies a controller right-stick vertical value (<paramref name="stickY"/> &gt; 0 scrolls down).</summary>
    public bool ScrollByStick(float stickY, float deltaSeconds)
    {
        if (MathF.Abs(stickY) < StickDeadzone || MaxScrollOffset <= 0)
        {
            StickAccum = 0f;
            return false;
        }

        StickAccum += stickY * deltaSeconds * StickRowsPerSecond;
        var steps = (int)MathF.Truncate(StickAccum);

        if (steps == 0)
            return false;

        StickAccum -= steps;
        return ScrollBy(steps);
    }

    /// <summary>Sets scroll offset directly from a normalized scrollbar track fraction (0..1).</summary>
    public bool SetFraction(float fraction)
    {
        if (MaxScrollOffset <= 0)
            return false;

        var target = (int)MathF.Round(Math.Clamp(fraction, 0f, 1f) * MaxScrollOffset);

        if (target == ScrollOffset)
            return false;

        ScrollOffset = target;
        VisibleCount = Math.Min(WindowSize, Math.Max(0, TotalCount - ScrollOffset));
        SelectedSlot = VisibleCount > 0 ? Math.Clamp(SelectedSlot, 0, VisibleCount - 1) : 0;
        return true;
    }

    /// <summary>Formats a compact visible range badge such as <c>1-7 / 10</c>, or empty when not scrollable.</summary>
    public readonly string FormatRange()
    {
        if (!CanScroll || VisibleCount <= 0)
            return string.Empty;

        var first = ScrollOffset + 1;
        var last = ScrollOffset + VisibleCount;
        return $"{first}-{last} / {TotalCount}";
    }
}
