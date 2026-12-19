namespace ArenaRE;

/// <summary>Reads and mutates display, audio, and classic detail settings for the Display Settings modal.</summary>
[App]
public class AppDisplaySettingsActions(
    RootScreen screen,
    RootKeyboard keyboard,
    RootText text,
    AppControls controls,
    AppRenderSettings renderSettings,
    AppAudio audio,
    AppScopeMount mount)
{
    private const int EditTargetNone = 0;
    private const int EditTargetForeground = 1;
    private const int EditTargetBackground = 2;
    private const int MaxFpsCap = 1000;
    private const int MaxFpsDigits = 4;
    private const int VolumeStepPercent = 5;

    private static readonly long MonitorRefreshTicks = Stopwatch.Frequency;

    private AppDisplaySettingsState state = new()
    {
        Monitors = [],
        EditBuffer = string.Empty,
    };

    /// <summary>Gets whether an inline exact-FPS field is currently capturing typed digits.</summary>
    public bool IsEditing => state.EditTarget != EditTargetNone;

    /// <summary>Gets whether the foreground FPS cap input field is actively being edited.</summary>
    public bool IsEditingForeground => state.EditTarget == EditTargetForeground;

    /// <summary>Gets whether the background FPS cap input field is actively being edited.</summary>
    public bool IsEditingBackground => state.EditTarget == EditTargetBackground;

    /// <summary>Gets whether the window is currently in normal resizable windowed mode.</summary>
    public bool IsWindowed => !screen.IsFullscreen && screen.WindowState != WindowState.Maximized;

    /// <summary>Gets whether the window is currently maximized.</summary>
    public bool IsMaximized => !screen.IsFullscreen && screen.WindowState == WindowState.Maximized;

    /// <summary>Gets whether the window is currently in borderless fullscreen mode.</summary>
    public bool IsBorderless => screen.IsFullscreen;

    /// <summary>Gets the active two-way presentation sync mode.</summary>
    public VSyncMode VSyncMode => screen.VSyncMode;

    /// <summary>Gets the current foreground FPS cap (<c>0</c> = uncapped).</summary>
    public int MaxFps => screen.MaxFps;

    /// <summary>Gets the current unfocused background FPS cap (<c>0</c> = match foreground).</summary>
    public int BackgroundMaxFps => screen.BackgroundMaxFps;

    /// <summary>Gets whether native General MIDI output is currently selected.</summary>
    public bool IsGeneralMidi => audio.MusicBackend == ArenaMusicBackend.GeneralMidi;

    /// <summary>Gets whether native General MIDI output is available on this platform.</summary>
    public bool HasGeneralMidi => audio.HasGeneralMidi;

    /// <summary>Gets whether the Modern native-resolution Vulkan 3D renderer is currently active.</summary>
    public bool IsModernRenderer => renderSettings.IsModern;

    /// <summary>Gets whether Modern UI is currently selected.</summary>
    public bool IsModernUi => renderSettings.IsModernUiActive;

    /// <summary>Switches between Modern Vulkan 3D and Classic 320x200 software rendering.</summary>
    public void SetRenderMode(ArenaRenderMode mode)
    {
        CancelEdit();
        renderSettings.SetRenderMode(mode, showNotice: true);
    }

    /// <summary>Switches between Modern retro-textured UI and Classic 320x200 UI.</summary>
    public void SetUiMode(ArenaUiMode mode)
    {
        CancelEdit();
        renderSettings.SetUiMode(mode, showNotice: true);
    }

    /// <summary>Steps the Modern internal 3D render scale percentage by 25% increments.</summary>
    public void StepRenderScale(int direction)
    {
        CancelEdit();
        renderSettings.StepRenderScale(direction);
    }

    /// <summary>Formats the active Modern internal render scale percentage label.</summary>
    public ReadOnlySpan<char> FormatRenderScaleLabel() => text.Format("{0}%", renderSettings.RenderScale);

    /// <summary>Switches to normal resizable windowed mode.</summary>
    public void SetWindowed()
    {
        CancelEdit();
        screen.Restore();
    }

    /// <summary>Switches to maximized window mode.</summary>
    public void SetMaximized()
    {
        CancelEdit();
        screen.Maximize();
    }

    /// <summary>Switches to borderless fullscreen mode.</summary>
    public void SetBorderless()
    {
        CancelEdit();
        screen.IsFullscreen = true;
    }

    /// <summary>Applies the requested two-way <see cref="VSyncMode"/>.</summary>
    public void SetVSync(VSyncMode mode)
    {
        CancelEdit();
        screen.VSyncMode = mode;
    }

    /// <summary>Restores AlvorKit's universal display defaults (VSync Off, uncapped foreground, 30 FPS background).</summary>
    public void ApplyDisplayDefaults()
    {
        CancelEdit();
        screen.ApplyOptimalDefaults();
    }

    /// <summary>Sets the foreground FPS cap directly.</summary>
    public void SetForegroundFps(int fps)
    {
        CancelEdit();
        screen.MaxFps = fps;
    }

    /// <summary>Sets the unfocused background FPS cap directly.</summary>
    public void SetBackgroundFps(int fps)
    {
        CancelEdit();
        screen.BackgroundMaxFps = fps;
    }

    /// <summary>Steps either the foreground or background FPS cap by 1 (or 10 while Shift is held).</summary>
    public void StepFpsCap(bool foreground, int direction)
    {
        CancelEdit();
        var shift = controls.FineStep.IsDown;
        var delta = direction * (shift ? 10 : 1);

        if (foreground)
            screen.MaxFps = WindowScreen.StepFpsCap(screen.MaxFps, delta, WindowScreen.MinMaxFps, MaxFpsCap);
        else screen.BackgroundMaxFps = WindowScreen.StepFpsCap(screen.BackgroundMaxFps, delta, WindowScreen.MinBackgroundMaxFps, MaxFpsCap);
    }

    /// <summary>Begins inline numeric editing of the foreground or background FPS cap.</summary>
    public void BeginEdit(bool foreground)
    {
        var current = foreground ? screen.MaxFps : screen.BackgroundMaxFps;
        state.EditTarget = foreground ? EditTargetForeground : EditTargetBackground;
        state.EditBuffer = current > 0 ? current.ToString(CultureInfo.InvariantCulture) : string.Empty;
    }

    /// <summary>Cancels any active inline FPS cap edit.</summary>
    public void CancelEdit()
    {
        state.EditTarget = EditTargetNone;
        state.EditBuffer = string.Empty;
    }

    /// <summary>Advances inline numeric editing and returns true if Escape was consumed by cancelling an edit.</summary>
    public bool UpdateEdit()
    {
        if (state.EditTarget == EditTargetNone)
            return false;

        if (keyboard.IsKeyPressed(Keys.Escape))
        {
            CancelEdit();
            return true;
        }

        if (keyboard.IsKeyPressed(Keys.Enter) || keyboard.IsKeyPressed(Keys.KeypadEnter))
        {
            CommitEdit();
            return false;
        }

        if (keyboard.IsKeyPressedRepeated(Keys.Backspace) && state.EditBuffer.Length > 0)
            state.EditBuffer = state.EditBuffer[..^1];

        for (var i = 0; i < keyboard.Text.Count; i++)
        {
            var rune = keyboard.Text[i];

            if (rune.Value is >= '0' and <= '9' && state.EditBuffer.Length < MaxFpsDigits)
                state.EditBuffer += (char)rune.Value;
        }

        return false;
    }

    /// <summary>Moves the window to the next connected display when multiple monitors are present.</summary>
    public void CycleMonitor()
    {
        CancelEdit();
        RefreshMonitors(true);

        if (state.Monitors.Count > 1)
            screen.MonitorIndex = (Math.Clamp(screen.MonitorIndex, 0, state.Monitors.Count - 1) + 1) % state.Monitors.Count;
    }

    /// <summary>Refreshes the connected-monitor cache immediately when <paramref name="force"/> is true.</summary>
    public void RefreshMonitors(bool force)
    {
        var now = Stopwatch.GetTimestamp();

        if (!force && state.LastMonitorPoll != 0 && now - state.LastMonitorPoll < MonitorRefreshTicks)
            return;

        state.LastMonitorPoll = now;
        screen.GetMonitors(state.Monitors);
    }

    /// <summary>Computes the adaptive high-refresh VRR preset (<c>Refresh - 3</c> on 90 Hz+ displays, otherwise 360).</summary>
    public int ResolveAdaptiveFpsPreset()
    {
        RefreshMonitors(false);

        if (state.Monitors.Count == 0)
            return 360;

        var hz = state.Monitors[Math.Clamp(screen.MonitorIndex, 0, state.Monitors.Count - 1)].RefreshRate;
        return hz >= 90 ? Math.Max(60, hz - 3) : 360;
    }

    /// <summary>Formats the adaptive high-refresh preset label.</summary>
    public ReadOnlySpan<char> FormatAdaptiveFpsLabel()
    {
        var preset = ResolveAdaptiveFpsPreset();
        return preset != 360 ? text.Format("{0}*", preset) : "360";
    }

    /// <summary>Formats the active monitor button label with index, resolution, and refresh rate.</summary>
    public ReadOnlySpan<char> FormatMonitorLabel()
    {
        RefreshMonitors(false);

        if (state.Monitors.Count == 0)
            return "Display 1";

        var idx = Math.Clamp(screen.MonitorIndex, 0, state.Monitors.Count - 1);
        var monitor = state.Monitors[idx];

        if (state.Monitors.Count == 1)
        {
            return monitor.RefreshRate > 0
                ? text.Format("Display 1  {0}x{1} {2}Hz", monitor.Size.X, monitor.Size.Y, monitor.RefreshRate)
                : text.Format("Display 1  {0}x{1}", monitor.Size.X, monitor.Size.Y);
        }

        return monitor.RefreshRate > 0
            ? text.Format(
                "Display {0}/{1}  {2}x{3} {4}Hz",
                idx + 1,
                state.Monitors.Count,
                monitor.Size.X,
                monitor.Size.Y,
                monitor.RefreshRate)
            : text.Format("Display {0}/{1}  {2}x{3}", idx + 1, state.Monitors.Count, monitor.Size.X, monitor.Size.Y);
    }

    /// <summary>Formats the foreground or background FPS numeric field.</summary>
    public ReadOnlySpan<char> FormatFpsValue(bool foreground)
    {
        var active = foreground ? IsEditingForeground : IsEditingBackground;

        if (active)
            return text.Format("{0}_", state.EditBuffer);

        var current = foreground ? screen.MaxFps : screen.BackgroundMaxFps;
        var zeroLabel = foreground ? "Uncapped" : "Match";
        return current <= 0 ? zeroLabel : text.Format("{0} FPS", current);
    }

    /// <summary>Toggles between General MIDI and YM3812 OPL2 FM synthesis.</summary>
    public void ToggleMusicBackend() => audio.ToggleMusicBackend();

    /// <summary>Steps SFX volume by <paramref name="direction"/> increments of 5%.</summary>
    public void StepSfxVolume(int direction) => audio.AdjustSfxVolume(direction * VolumeStepPercent);

    /// <summary>Steps Music volume by <paramref name="direction"/> increments of 5%.</summary>
    public void StepMusicVolume(int direction) => audio.AdjustMusicVolume(direction * VolumeStepPercent);

    /// <summary>Steps the classic 3D view distance detail rings and keeps <see cref="AppAudio.DetailLevel"/> synchronized.</summary>
    public void StepDetailRings(int direction)
    {
        var current = GetCurrentDetailRings();
        var next = Math.Clamp(current + direction, LevelClassic3DRenderer.MinDetailRings, LevelClassic3DRenderer.MaxDetailRings);
        var level = mount.ActiveLevel;

        if (level != null)
            level.Get<LevelClassic3DRenderer>().DetailRings = next;

        var span = LevelClassic3DRenderer.MaxDetailRings - LevelClassic3DRenderer.MinDetailRings;
        var pct = 10 + (int)Math.Round(((next - LevelClassic3DRenderer.MinDetailRings) / (double)Math.Max(1, span)) * 90.0);
        audio.SetDetailLevel(pct);
    }

    /// <summary>Formats the active classic 3D detail rings value.</summary>
    public ReadOnlySpan<char> FormatDetailLabel() => text.Format("{0} Rings ({1}%)", GetCurrentDetailRings(), audio.DetailLevel);

    /// <summary>Formats the active SFX volume percentage.</summary>
    public ReadOnlySpan<char> FormatSfxVolumeLabel() => text.Format("{0}%", audio.SfxVolumeLevel);

    /// <summary>Formats the active Music volume percentage.</summary>
    public ReadOnlySpan<char> FormatMusicVolumeLabel() => text.Format("{0}%", audio.MusicVolumeLevel);

    private int GetCurrentDetailRings()
    {
        var level = mount.ActiveLevel;

        if (level != null)
            return level.Get<LevelClassic3DRenderer>().DetailRings;

        var span = LevelClassic3DRenderer.MaxDetailRings - LevelClassic3DRenderer.MinDetailRings;
        var norm = Math.Clamp((audio.DetailLevel - 10) / 90.0, 0.0, 1.0);
        return LevelClassic3DRenderer.MinDetailRings + (int)Math.Round(norm * span);
    }

    private void CommitEdit()
    {
        var min = state.EditTarget == EditTargetForeground ? WindowScreen.MinMaxFps : WindowScreen.MinBackgroundMaxFps;
        var value = int.TryParse(state.EditBuffer, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? WindowScreen.NormalizeFpsCap(Math.Clamp(parsed, 0, MaxFpsCap), min)
            : 0;

        if (state.EditTarget == EditTargetForeground)
            screen.MaxFps = value;
        else if (state.EditTarget == EditTargetBackground)
            screen.BackgroundMaxFps = value;

        CancelEdit();
    }
}
