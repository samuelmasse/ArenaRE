namespace ArenaRE;

/// <summary>Classic Arena volume, detail slider, and SFX voice cursor state owned by <see cref="AppAudioState"/>.</summary>
public struct AppAudioVolumeState
{
    public bool Initialized;
    public int SfxLevel;
    public int MusicLevel;
    public int DetailLevel;
    public int NextSfxSlot;
    public double AudioClockSeconds;
}
