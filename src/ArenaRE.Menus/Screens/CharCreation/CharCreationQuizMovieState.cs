namespace ArenaRE;

/// <summary>Active quiz answer figure movie playback and post-answer glow hold state.</summary>
public struct CharCreationQuizMovieState
{
    /// <summary>Loaded archetype figure FLIC movie, or null when inactive.</summary>
    public FlcMovie? ActiveMovie;
    /// <summary>Active FLIC frame decoder, or null when inactive.</summary>
    public FlcDecoder? ActiveDecoder;
    /// <summary>Pending archetype index (0 = Warrior, 1 = Thief, 2 = Mage).</summary>
    public int PendingArchetype;
    /// <summary>Whether the pending answer's archetype count has been applied.</summary>
    public bool AnswerCountApplied;
    /// <summary>Whether the figure animation has reached its final frame.</summary>
    public bool MovieFinished;
    /// <summary>Accumulated frame delay timer for figure movie decoding.</summary>
    public double MovieTimer;
    /// <summary>Accumulated post-movie pedestal glow hold timer.</summary>
    public double HoldTimer;
    /// <summary>Whether the figure movie was cancelled early by player input.</summary>
    public bool CancelledByInput;
}
