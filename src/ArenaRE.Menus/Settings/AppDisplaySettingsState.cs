namespace ArenaRE;

/// <summary>Mutable connected-monitor cache for <see cref="AppDisplaySettingsActions"/>.</summary>
public struct AppDisplaySettingsState
{
    /// <summary>Cached list of connected displays populated from <see cref="WindowScreen.GetMonitors"/>.</summary>
    public List<MonitorInfo> Monitors;

    /// <summary>Stopwatch timestamp of the most recent connected-monitor refresh.</summary>
    public long LastMonitorPoll;
}
