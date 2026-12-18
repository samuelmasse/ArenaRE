namespace ArenaRE;

/// <summary>Music sequence playback state matching classic Miles Sound System AIL status codes.</summary>
public enum AilMusicStatus
{
    /// <summary>No sequence is active or playback has been stopped.</summary>
    Stopped = 0,

    /// <summary>Sequence is actively playing.</summary>
    Playing = 1,

    /// <summary>One-shot sequence has reached its end.</summary>
    Done = 2,
}
