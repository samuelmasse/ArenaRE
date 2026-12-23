namespace ArenaRE;

/// <summary>Application-scoped renderer mode, internal 3D render scale, and transient F5 toggle notice state.</summary>
[App]
public class AppRenderSettings
{
    /// <summary>Minimum internal 3D render scale percentage (25%).</summary>
    public const int MinRenderScale = 25;

    /// <summary>Maximum internal 3D render scale percentage (200%).</summary>
    public const int MaxRenderScale = 200;

    /// <summary>Default internal 3D render scale percentage (100%).</summary>
    public const int DefaultRenderScale = 100;

    /// <summary>Render scale step increment in percentage points (25%).</summary>
    public const int RenderScaleStep = 25;

    /// <summary>Minimum classic per-frame speed delay (0 = fastest, no extra PIT ticks).</summary>
    public const int MinFrameDelay = 0;

    /// <summary>Maximum classic per-frame speed delay (9 extra PIT ticks per frame).</summary>
    public const int MaxFrameDelay = 9;

    private const double NoticeDurationSeconds = 2.0;

    private SettingsState state = new()
    {
        RenderMode = ArenaRenderMode.Modern,
        UiMode = ArenaUiMode.Classic,
        RenderScale = DefaultRenderScale,
        NoticeText = string.Empty,
    };

    /// <summary>Gets or sets the active 3D renderer mode (Classic or Modern).</summary>
    public ArenaRenderMode RenderMode
    {
        get => state.RenderMode;
        set => state.RenderMode = value;
    }

    /// <summary>Gets or sets the preferred UI presentation mode (Classic or Modern).</summary>
    public ArenaUiMode UiMode
    {
        get => state.UiMode;
        set => state.UiMode = value;
    }

    /// <summary>Gets whether the native-resolution Modern Vulkan 3D renderer is currently selected.</summary>
    public bool IsModern => state.RenderMode == ArenaRenderMode.Modern;

    /// <summary>Gets whether Modern UI is actively enabled (requires Modern 3D renderer).</summary>
    public bool IsModernUiActive =>
        state.RenderMode == ArenaRenderMode.Modern && state.UiMode == ArenaUiMode.Modern;

    /// <summary>Gets or sets the internal Modern 3D render scale percentage (25..200).</summary>
    public int RenderScale
    {
        get => state.RenderScale;
        set => state.RenderScale = Math.Clamp(value, MinRenderScale, MaxRenderScale);
    }

    /// <summary>Gets or sets the classic per-frame speed delay in extra 18.2 Hz ticks (0..9).</summary>
    public int FrameDelay
    {
        get => state.FrameDelay;
        set => state.FrameDelay = Math.Clamp(value, MinFrameDelay, MaxFrameDelay);
    }

    /// <summary>Gets the active F5 mode-switch banner text, or empty if no notice is currently visible.</summary>
    public string ActiveNoticeText
    {
        get
        {
            if (state.NoticeText.Length == 0 || Stopwatch.GetTimestamp() >= state.NoticeExpiresAt)
                return string.Empty;

            return state.NoticeText;
        }
    }

    /// <summary>Toggles between Modern and Classic renderers and posts a brief HUD notice.</summary>
    public ArenaRenderMode ToggleRenderMode()
    {
        var next = state.RenderMode == ArenaRenderMode.Modern ? ArenaRenderMode.Classic : ArenaRenderMode.Modern;
        SetRenderMode(next, showNotice: true);
        return next;
    }

    /// <summary>Sets <paramref name="mode"/> and optionally displays the mode-switch HUD banner.</summary>
    public void SetRenderMode(ArenaRenderMode mode, bool showNotice)
    {
        state.RenderMode = mode;

        if (!showNotice)
            return;

        state.NoticeText = mode == ArenaRenderMode.Modern ? "Modern Renderer" : "Classic Renderer";
        state.NoticeExpiresAt = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * NoticeDurationSeconds);
    }

    /// <summary>Toggles between Classic and Modern UI when the Modern 3D renderer is active.</summary>
    public ArenaUiMode ToggleUiMode()
    {
        if (state.RenderMode != ArenaRenderMode.Modern)
        {
            PostNotice("Modern UI requires Modern Renderer (F5)");
            return ArenaUiMode.Classic;
        }

        var next = state.UiMode == ArenaUiMode.Modern ? ArenaUiMode.Classic : ArenaUiMode.Modern;
        SetUiMode(next, showNotice: true);
        return next;
    }

    /// <summary>Sets <paramref name="mode"/> and optionally displays a brief mode-switch notice.</summary>
    public void SetUiMode(ArenaUiMode mode, bool showNotice)
    {
        state.UiMode = mode;

        if (!showNotice)
            return;

        PostNotice(mode == ArenaUiMode.Modern ? "Modern UI" : "Classic UI");
    }

    /// <summary>Displays a brief transient status banner on the active HUD.</summary>
    public void PostNotice(string text)
    {
        state.NoticeText = text;
        state.NoticeExpiresAt = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * NoticeDurationSeconds);
    }

    /// <summary>Steps <see cref="RenderScale"/> by <paramref name="direction"/> increments of 25%.</summary>
    public int StepRenderScale(int direction)
    {
        var snapped = ((state.RenderScale + (RenderScaleStep / 2)) / RenderScaleStep) * RenderScaleStep;
        var next = Math.Clamp(snapped + direction * RenderScaleStep, MinRenderScale, MaxRenderScale);
        state.RenderScale = next;
        return next;
    }

    /// <summary>Clears any active renderer mode-switch HUD notice.</summary>
    public void ClearNotice()
    {
        state.NoticeText = string.Empty;
        state.NoticeExpiresAt = 0;
    }

    private struct SettingsState
    {
        public ArenaRenderMode RenderMode;
        public ArenaUiMode UiMode;
        public int RenderScale;
        public int FrameDelay;
        public string NoticeText;
        public long NoticeExpiresAt;
    }
}
