namespace ArenaRE;

/// <summary>Recorded audio playback event emitted by <see cref="AppAudio"/> for runtime inspection and verification.</summary>
/// <param name="Kind">Event category: <c>"sfx"</c>, <c>"music"</c>, or <c>"speech"</c>.</param>
/// <param name="Name">Canonical asset or track name.</param>
/// <param name="SoundId">Indexed classic sound ID (<c>0..34</c>), or <c>-1</c> if non-indexed.</param>
/// <param name="TilePos">Packed tile coordinate word, or <c>0</c>.</param>
public readonly record struct ArenaAudioEvent(string Kind, string Name, int SoundId, int TilePos)
{
    /// <summary>Creates an audio event without an indexed sound ID or tile coordinate.</summary>
    public ArenaAudioEvent(string Kind, string Name)
        : this(Kind, Name, -1, 0)
    {
    }
}
