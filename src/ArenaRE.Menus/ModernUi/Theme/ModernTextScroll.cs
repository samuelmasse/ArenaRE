namespace ArenaRE;

/// <summary>
/// Per-viewport vertical pixel scroll state for clipped, wrapped Modern UI prose blocks
/// supporting wheel scrolling, right-stick scrolling, scrollbar dragging, and auto-reset on text change.
/// </summary>
public class ModernTextScroll
{
    private const float LineStepPx = 26f;
    private const float WheelStepPx = 44f;
    private const float StickDeadzone = 0.35f;
    private const float StickSpeedPxPerSec = 260f;
    private const float OverflowTolerancePx = 2f;

    private ScrollSnap snap;

    /// <summary>Gets the current vertical scroll offset in logical UI pixels.</summary>
    public float OffsetPx => snap.OffsetPx;

    /// <summary>Gets the measured wrapped text content height in logical UI pixels.</summary>
    public float ContentHeight => snap.ContentHeight;

    /// <summary>Gets the visible viewport height in logical UI pixels.</summary>
    public float ViewportHeight => snap.ViewportHeight;

    /// <summary>Gets the maximum valid scroll offset in logical UI pixels.</summary>
    public float MaxOffsetPx => Math.Max(0f, snap.ContentHeight - snap.ViewportHeight);

    /// <summary>Gets whether the content overflows the viewport and requires scrolling.</summary>
    public bool CanScroll => snap.ContentHeight > snap.ViewportHeight + OverflowTolerancePx;

    /// <summary>Gets whether the viewport can scroll upward.</summary>
    public bool CanScrollUp => snap.OffsetPx > 0.5f;

    /// <summary>Gets whether the viewport can scroll downward.</summary>
    public bool CanScrollDown => snap.OffsetPx < MaxOffsetPx - 0.5f;

    /// <summary>Gets the proportional thumb height fraction (0.16..1.0).</summary>
    public float ThumbSizeFrac => snap.ContentHeight > 1f
        ? Math.Clamp(snap.ViewportHeight / snap.ContentHeight, 0.16f, 1f)
        : 1f;

    /// <summary>Gets the normalized scroll fraction (0.0..1.0).</summary>
    public float ThumbOffsetFrac => MaxOffsetPx > 0.5f
        ? Math.Clamp(snap.OffsetPx / MaxOffsetPx, 0f, 1f)
        : 0f;

    /// <summary>Resets scroll position and cached text fingerprint back to the top.</summary>
    public void Reset()
    {
        snap.OffsetPx = 0f;
        snap.LastTextHash = 0;
        snap.LastTextLen = -1;
    }

    /// <summary>Refreshes measured viewport and content bounds and resets scroll to top when text changes.</summary>
    public void Sync(Ent viewport, Ent content, string currentText)
    {
        var text = currentText ?? string.Empty;
        var hash = StringComparer.Ordinal.GetHashCode(text);

        if (hash != snap.LastTextHash || text.Length != snap.LastTextLen)
        {
            snap.LastTextHash = hash;
            snap.LastTextLen = text.Length;
            snap.OffsetPx = 0f;
        }

        var padY = viewport.PaddingR.Y + viewport.PaddingR.W;
        snap.ViewportHeight = Math.Max(0f, viewport.SizeR.Y - padY);
        snap.ContentHeight = Math.Max(0f, content.SizeR.Y);
        snap.OffsetPx = Math.Clamp(snap.OffsetPx, 0f, MaxOffsetPx);
    }

    /// <summary>Scrolls vertically by <paramref name="deltaPx"/> logical UI pixels.</summary>
    public void ScrollByPx(float deltaPx)
    {
        if (!CanScroll || MathF.Abs(deltaPx) < 0.01f)
            return;

        snap.OffsetPx = Math.Clamp(snap.OffsetPx + deltaPx, 0f, MaxOffsetPx);
    }

    /// <summary>Scrolls vertically by <paramref name="lines"/> logical text lines.</summary>
    public void ScrollByLines(int lines) => ScrollByPx(lines * LineStepPx);

    /// <summary>Applies a raw mouse wheel vertical delta (<paramref name="wheelY"/> &gt; 0 scrolls up).</summary>
    public void ScrollByWheel(float wheelY) => ScrollByPx(-wheelY * WheelStepPx);

    /// <summary>Applies controller right-stick vertical scrolling (<paramref name="stickY"/> &gt; 0 scrolls down).</summary>
    public void ScrollByStick(float stickY, float deltaSeconds)
    {
        if (!CanScroll || MathF.Abs(stickY) < StickDeadzone)
            return;

        ScrollByPx(stickY * deltaSeconds * StickSpeedPxPerSec);
    }

    /// <summary>Sets scroll position from a normalized scrollbar track fraction (0..1).</summary>
    public void SetFraction(float fraction)
    {
        if (!CanScroll)
            return;

        snap.OffsetPx = Math.Clamp(fraction, 0f, 1f) * MaxOffsetPx;
    }

    private struct ScrollSnap
    {
        public float OffsetPx;
        public float ContentHeight;
        public float ViewportHeight;
        public int LastTextHash;
        public int LastTextLen;
    }
}
