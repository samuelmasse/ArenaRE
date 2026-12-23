namespace ArenaRE;

/// <summary>Application-scoped audio state shared across <see cref="AppAudioDevice"/> and <see cref="AppAudioMusicController"/>.</summary>
[App]
public class AppAudioState
{
    private AppAudioSongState song;
    private AppAudioFadeState fade;
    private AppAudioVolumeState volumes;
    private string? savedVisionSong;

    /// <summary>Gets a mutable reference to active song playback state.</summary>
    public ref AppAudioSongState Song => ref song;

    /// <summary>Gets a mutable reference to fade-out and speech timing state.</summary>
    public ref AppAudioFadeState Fade => ref fade;

    /// <summary>Gets a mutable reference to volume and SFX cursor state.</summary>
    public ref AppAudioVolumeState Volumes => ref volumes;

    /// <summary>Gets or sets the active music track saved before entering a return-to-level vision.</summary>
    public string? SavedVisionSong
    {
        get => savedVisionSong;
        set => savedVisionSong = value;
    }

    /// <summary>Raised whenever a sound effect, speech clip, or music track is triggered.</summary>
    public event Action<ArenaAudioEvent>? OnAudioEvent;

    /// <summary>Publishes <paramref name="ev"/> to registered listeners.</summary>
    public void Emit(ArenaAudioEvent ev) => OnAudioEvent?.Invoke(ev);

    /// <summary>Initializes default volume levels and fade gain on first use.</summary>
    public void EnsureLevelsInitialized()
    {
        if (volumes.Initialized)
            return;

        volumes.Initialized = true;
        volumes.SfxLevel = AppAudio.MaxVolumePercent;
        volumes.MusicLevel = AppAudio.MaxVolumePercent;
        volumes.DetailLevel = 100;
        fade.MusicFadeGain = 1f;
        song.ActiveSongLoop = true;
        fade.PendingSongLoop = true;
    }

    /// <summary>Clears any active music fade-out ramp and queued track.</summary>
    public void ClearFadeState()
    {
        fade.IsFadingOut = false;
        fade.IsFadingIn = false;
        fade.FadeElapsedSeconds = 0.0;
        fade.FadeDurationSeconds = 0.0;
        fade.MusicFadeGain = 1f;
        fade.PendingSong = null;
        fade.PendingSongLoop = true;
    }

    /// <summary>Resets all song, fade, and volume state back to defaults.</summary>
    public void Reset()
    {
        song = default;
        fade = default;
        volumes = default;
        savedVisionSong = null;
    }
}
