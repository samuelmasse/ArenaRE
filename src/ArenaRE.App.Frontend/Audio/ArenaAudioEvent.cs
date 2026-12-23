namespace ArenaRE;

/// <summary>Recorded audio playback event emitted by <see cref="AppAudio"/> for runtime inspection and verification.</summary>
/// <param name="Kind">
/// Event category: <c>"sfx"</c>, <c>"voc"</c>, <c>"music"</c>, <c>"music_stop"</c>, <c>"speech"</c>, or <c>"speech_stop"</c>.
/// </param>
/// <param name="Name">Canonical asset or track name.</param>
/// <param name="SoundId">Indexed classic sound ID (<c>0..34</c>), or <c>-1</c> if non-indexed.</param>
/// <param name="TilePos">Packed tile coordinate word, or <c>0</c>.</param>
/// <param name="DosVolume">Effective classic volume byte (<c>0..127</c>).</param>
/// <param name="SfxVolPct">Active SFX master volume percentage (<c>0..100</c>).</param>
/// <param name="MusicVolPct">Active music master volume percentage (<c>0..100</c>).</param>
public readonly record struct ArenaAudioEvent(
    string Kind,
    string Name,
    int SoundId,
    int TilePos,
    byte DosVolume,
    byte SfxVolPct,
    byte MusicVolPct)
{
    /// <summary>Creates an audio event without an indexed sound ID or tile coordinate.</summary>
    public ArenaAudioEvent(string Kind, string Name)
        : this(Kind, Name, -1, 0, 127, 100, 100)
    {
    }

    /// <summary>Creates an audio event with full volume defaults.</summary>
    public ArenaAudioEvent(string Kind, string Name, int SoundId, int TilePos)
        : this(Kind, Name, SoundId, TilePos, 127, 100, 100)
    {
    }
}
