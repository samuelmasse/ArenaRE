namespace ArenaRE;

/// <summary>Mutable monitor cache and inline exact-FPS editing state for <see cref="AppDisplaySettingsActions"/>.</summary>
public struct AppDisplaySettingsState
{
    /// <summary>Cached list of connected displays populated from <see cref="WindowScreen.GetMonitors"/>.</summary>
    public List<MonitorInfo> Monitors;

    /// <summary>Active exact-FPS edit target (<c>0</c>=none, <c>1</c>=foreground, <c>2</c>=background).</summary>
    public int EditTarget;

    /// <summary>Live ASCII digit buffer while editing an exact FPS cap.</summary>
    public string EditBuffer;

    /// <summary>Stopwatch timestamp of the most recent connected-monitor refresh.</summary>
    public long LastMonitorPoll;
}
