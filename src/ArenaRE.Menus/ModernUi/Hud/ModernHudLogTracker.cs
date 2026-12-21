namespace ArenaRE;

/// <summary>
/// Projects Arena's four distinct live HUD message channels with exact Classic frame timing:
/// top-center crimson <c>HudMessage</c>, top-center gold notice/rest banner, lower-center warm amber
/// <c>LevelText</c>, and lower-center ivory <c>EffectMessage</c>.
/// </summary>
public class ModernHudLogTracker
{
    private ChannelState state = ChannelState.Empty;

    /// <summary>Gets the live top-center crimson alert text (<c>HudMessage</c>: enemy sightings, combat, locks).</summary>
    public string TopAlertMessage => state.TopAlert;

    /// <summary>Gets the live top-center warm gold notice or active rest banner.</summary>
    public string TopNoticeMessage => state.TopNotice;

    /// <summary>Gets the live lower-center warm amber narration (<c>LevelText</c>).</summary>
    public string BottomNarrativeMessage => state.BottomNarrative;

    /// <summary>Gets the live lower-center ivory spell/status effect text (<c>EffectMessage</c>).</summary>
    public string BottomEffectMessage => state.BottomEffect;

    /// <summary>Gets whether any top-center HUD message channel is active this frame.</summary>
    public bool HasTopMessage => state.TopAlert.Length > 0 || state.TopNotice.Length > 0;

    /// <summary>Gets whether any lower-center HUD message channel is active this frame.</summary>
    public bool HasBottomMessage => state.BottomNarrative.Length > 0 || state.BottomEffect.Length > 0;

    /// <summary>Clears all HUD message channels when leaving a level or switching UI modes.</summary>
    public void Reset() => state = ChannelState.Empty;

    /// <summary>Samples Arena's live HUD channels directly for exact Classic timing parity.</summary>
    public void Update(LevelPlayState play, AppRenderSettings renderSettings)
    {
        var messages = play.Sim.Motor.Messages;
        state.TopAlert = CleanText(messages.HudMessage);
        state.TopNotice = ResolveTopNotice(play, renderSettings);
        state.BottomNarrative = CleanText(messages.LevelText);
        state.BottomEffect = ResolveBottomEffect(play);
    }

    private static string ResolveTopNotice(LevelPlayState play, AppRenderSettings renderSettings)
    {
        if (!string.IsNullOrEmpty(renderSettings.ActiveNoticeText))
            return CleanText(renderSettings.ActiveNoticeText);

        var restBanner = play.Runtime.Modal.RestState.ActiveRestBannerText;
        var showRest = play.Sim.ClockAndRest.IsResting || play.Runtime.Core.Selection.Modal == ActivePlayModal.MessageBox;

        if (showRest && !string.IsNullOrEmpty(restBanner))
            return CleanText(restBanner);

        return string.Empty;
    }

    private static string ResolveBottomEffect(LevelPlayState play)
    {
        var messages = play.Sim.Motor.Messages;
        var cam = play.Sim.Motor.CameraPosition;
        var tile = new Vec2i(cam.X >> 7, cam.Y >> 7);

        if (messages.WillLevelTextSuppressEffectMessage(tile))
            return string.Empty;

        var raw = !string.IsNullOrEmpty(messages.EffectMessage)
            ? messages.EffectMessage
            : play.Sim.Magic.LastEffectMessage;
        return CleanText(raw);
    }

    private static string CleanText(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        var sb = new StringBuilder(raw.Length);
        var prevSpace = false;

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

            var mapped = ch is '\r' or '\n' ? ' ' : ch;

            if (mapped == ' ' && prevSpace)
                continue;

            sb.Append(mapped);
            prevSpace = mapped == ' ';
        }

        return sb.ToString().Trim();
    }

    private struct ChannelState
    {
        public string TopAlert;
        public string TopNotice;
        public string BottomNarrative;
        public string BottomEffect;

        public static ChannelState Empty => new()
        {
            TopAlert = string.Empty,
            TopNotice = string.Empty,
            BottomNarrative = string.Empty,
            BottomEffect = string.Empty,
        };
    }
}
