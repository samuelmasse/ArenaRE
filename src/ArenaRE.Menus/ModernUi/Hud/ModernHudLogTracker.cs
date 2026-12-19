namespace ArenaRE;

/// <summary>Tracks the most recent two Arena gameplay messages for the Modern HUD bottom-left auto-fading marble log.</summary>
public class ModernHudLogTracker
{
    private const double MessageVisibleSeconds = 6.5;

    private LogState state = new()
    {
        PreviousLine = string.Empty,
        CurrentLine = string.Empty,
        LastRawSample = string.Empty,
    };

    /// <summary>Gets the older muted gold log line (empty when only one recent line is active).</summary>
    public string PreviousLine => state.PreviousLine;

    /// <summary>Gets the latest bright gold log line.</summary>
    public string CurrentLine => state.CurrentLine;

    /// <summary>Gets whether the bottom-left HUD log box should currently be visible.</summary>
    public bool IsVisible => state.CurrentLine.Length > 0 && state.VisibleRemaining > 0.0;

    /// <summary>Clears tracked log lines when leaving a level or switching UI modes.</summary>
    public void Reset() => state = new()
    {
        PreviousLine = string.Empty,
        CurrentLine = string.Empty,
        LastRawSample = string.Empty,
    };

    /// <summary>Samples active Arena HUD, floor, effect, notice, and rest messages for the current frame.</summary>
    public void Update(LevelPlayState play, AppRenderSettings renderSettings, double delta)
    {
        var live = ResolveActiveMessage(play, renderSettings);

        if (live.Length > 0)
        {
            state.VisibleRemaining = MessageVisibleSeconds;

            if (!string.Equals(live, state.LastRawSample, StringComparison.Ordinal))
            {
                if (state.CurrentLine.Length > 0 && !string.Equals(state.CurrentLine, live, StringComparison.Ordinal))
                    state.PreviousLine = state.CurrentLine;

                state.CurrentLine = live;
                state.LastRawSample = live;
            }

            return;
        }

        state.LastRawSample = string.Empty;

        if (state.VisibleRemaining > 0.0)
            state.VisibleRemaining = Math.Max(0.0, state.VisibleRemaining - Math.Max(0.0, delta));

        if (state.VisibleRemaining <= 0.0)
        {
            state.PreviousLine = string.Empty;
            state.CurrentLine = string.Empty;
        }
    }

    private static string ResolveActiveMessage(LevelPlayState play, AppRenderSettings renderSettings)
    {
        var notice = renderSettings.ActiveNoticeText;

        if (!string.IsNullOrEmpty(notice))
            return CleanText(notice);

        var restBanner = play.Runtime.Modal.RestState.ActiveRestBannerText;

        if (play.Sim.ClockAndRest.IsResting && !string.IsNullOrEmpty(restBanner))
            return CleanText(restBanner);

        var messages = play.Sim.Motor.Messages;

        if (!string.IsNullOrEmpty(messages.HudMessage))
            return CleanText(messages.HudMessage);

        if (!string.IsNullOrEmpty(messages.LevelText))
            return CleanText(messages.LevelText);

        if (!string.IsNullOrEmpty(messages.EffectMessage))
            return CleanText(messages.EffectMessage);

        return !string.IsNullOrEmpty(play.Sim.Magic.LastEffectMessage)
            ? CleanText(play.Sim.Magic.LastEffectMessage)
            : string.Empty;
    }

    private static string CleanText(string raw)
    {
        var sb = new StringBuilder(raw.Length);

        for (var i = 0; i < raw.Length; i++)
        {
            var ch = raw[i];

            if (ch == '\t')
            {
                if (i + 1 < raw.Length)
                    i++;

                continue;
            }

            if (ch == '\x0C')
                continue;

            sb.Append(ch is '\r' or '\n' ? ' ' : ch);
        }

        return sb.ToString().Trim();
    }

    private struct LogState
    {
        public string PreviousLine;
        public string CurrentLine;
        public string LastRawSample;
        public double VisibleRemaining;
    }
}
