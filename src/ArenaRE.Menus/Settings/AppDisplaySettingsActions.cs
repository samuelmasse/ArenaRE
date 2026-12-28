namespace ArenaRE;

/// <summary>Reads and mutates display, audio, and classic detail settings for the Modern Display &amp; Audio Settings modal.</summary>
[App]
public class AppDisplaySettingsActions(
    RootScreen screen,
    RootText text,
    AppRenderSettings renderSettings,
    AppAudio audio,
    AppScopeMount mount)
{
    private const int VolumeStepPercent = 5;

    private static readonly long MonitorRefreshTicks = Stopwatch.Frequency;

    private AppDisplaySettingsState state = new()
    {
        Monitors = [],
    };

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

    /// <summary>Gets whether native General MIDI output is currently selected.</summary>
    public bool IsGeneralMidi => audio.MusicBackend == ArenaMusicBackend.GeneralMidi;

    /// <summary>Gets whether the Modern native-resolution Vulkan 3D renderer is currently active.</summary>
    public bool IsModernRenderer => renderSettings.IsModern;

    /// <summary>Gets whether Modern UI is currently selected.</summary>
    public bool IsModernUi => renderSettings.IsModernUiActive;

    /// <summary>Switches between Modern Vulkan 3D and Classic 320x200 software rendering.</summary>
    public void SetRenderMode(ArenaRenderMode mode) => renderSettings.SetRenderMode(mode, showNotice: true);

    /// <summary>Switches between Modern retro-textured UI and Classic 320x200 UI.</summary>
    public void SetUiMode(ArenaUiMode mode) => renderSettings.SetUiMode(mode, showNotice: true);

    /// <summary>Steps the Modern internal 3D render scale percentage by 25% increments.</summary>
    public void StepRenderScale(int direction) => renderSettings.StepRenderScale(direction);

    /// <summary>Formats the active Modern internal render scale percentage label.</summary>
    public ReadOnlySpan<char> FormatRenderScaleLabel() => text.Format("{0}%", renderSettings.RenderScale);

    /// <summary>Switches to normal resizable windowed mode.</summary>
    public void SetWindowed() => screen.Restore();

    /// <summary>Switches to maximized window mode.</summary>
    public void SetMaximized() => screen.Maximize();

    /// <summary>Switches to borderless fullscreen mode.</summary>
    public void SetBorderless() => screen.IsFullscreen = true;

    /// <summary>Applies the requested two-way <see cref="VSyncMode"/>.</summary>
    public void SetVSync(VSyncMode mode) => screen.VSyncMode = mode;

    /// <summary>Restores AlvorKit's universal display defaults (VSync Off, uncapped foreground, 30 FPS background).</summary>
    public void ApplyDisplayDefaults() => screen.ApplyOptimalDefaults();

    /// <summary>Sets the foreground FPS cap directly.</summary>
    public void SetForegroundFps(int fps) => screen.MaxFps = fps;

    /// <summary>Moves the window to the next connected display when multiple monitors are present.</summary>
    public void CycleMonitor()
    {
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
}
