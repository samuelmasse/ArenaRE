namespace ArenaRE;

/// <summary>Active song playback metadata owned by <see cref="AppAudioState"/>.</summary>
public struct AppAudioSongState
{
    public string? ActiveSong;
    public bool ActiveSongLoop;
    public double ActiveSongElapsedSeconds;
    public double ActiveSongDurationSeconds;
    public AilMusicStatus SequenceStatus;
    public bool IsTownArrivalSongActive;
    public int CombatHoldFramesRemaining;
    public ArenaMusicBackend Backend;
}
