namespace ArenaRE;

/// <summary>Mutable progress, roller scroll, and archetype tallies for the 10-question class quiz.</summary>
public struct CharCreationQuizState
{
    /// <summary>Zero-based current quiz question index (0..9).</summary>
    public int QuestionIndex;
    /// <summary>Cumulative archetype tallies (X = Warrior, Y = Thief, Z = Mage).</summary>
    public Vec3i ArchetypeCounts;
    /// <summary>Vertical pixel scroll offset inside the quiz parchment text window.</summary>
    public int ScrollPixelY;
    /// <summary>Active 0..15 roller animation frame.</summary>
    public int RollerFrame;
    /// <summary>Fractional pixel accumulator for continuous scroll roller movement.</summary>
    public double RollerTimer;
    /// <summary>Active post-answer figure movie and hold timer state.</summary>
    public CharCreationQuizMovieState Movie;
}
