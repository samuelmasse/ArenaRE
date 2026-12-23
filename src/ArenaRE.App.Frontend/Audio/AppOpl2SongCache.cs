namespace ArenaRE;

/// <summary>
/// Application-scoped thread-safe cache of lazily synthesized YM3812 OPL2 songs so repeated playback and looping
/// reuse identical PCM chunks without re-synthesizing FM operators.
/// </summary>
[App]
public class AppOpl2SongCache
{
    private readonly Lock sync = new();
    private readonly Dictionary<string, ArenaOpl2CachedSong> songs = [];

    /// <summary>Opens a seekable RIFF/WAVE stream for <paramref name="songKey"/> backed by the shared lazy OPL2 cache.</summary>
    public IPcmStream OpenStream(string songKey, OplTimbreBank bank, XmiSequence sequence)
    {
        var normalized = AppAudioSelector.NormalizeTrackKey(songKey);
        ArenaOpl2CachedSong? cached;

        lock (sync)
        {
            if (!songs.TryGetValue(normalized, out cached))
            {
                cached = new(new(bank, sequence));
                songs[normalized] = cached;
            }
        }

        return new ArenaOpl2CachedStream(cached);
    }

    /// <summary>Clears all retained OPL2 song PCM buffers.</summary>
    public void Clear()
    {
        lock (sync)
            songs.Clear();
    }
}
