namespace ArenaRE;

/// <summary>Music fade-out and headless speech timing state owned by <see cref="AppAudioState"/>.</summary>
public struct AppAudioFadeState
{
    public bool IsFadingOut;
    public bool IsFadingIn;
    public double FadeElapsedSeconds;
    public double FadeDurationSeconds;
    public float MusicFadeGain;
    public string? PendingSong;
    public bool PendingSongLoop;
    public double HeadlessSpeechRemainingSeconds;
}
