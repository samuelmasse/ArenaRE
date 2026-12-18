namespace ArenaRE;

/// <summary>Per-frame quiz presentation inputs passed into <see cref="AppCharCreationQuizRenderer"/>.</summary>
public struct CharCreationQuizView
{
    /// <summary>Parsed 10-question quiz list.</summary>
    public IReadOnlyList<QuizQuestion> Questions;
    /// <summary>Current 0-based quiz question index (0..9).</summary>
    public int QuestionIndex;
    /// <summary>Current question's pre-wrapped parchment scroll lines.</summary>
    public IReadOnlyList<QuizScrollLine>? ScrollLines;
    /// <summary>Current vertical pixel scroll offset inside the quiz parchment text buffer.</summary>
    public int ScrollPixelY;
    /// <summary>Active 0..15 roller animation frame across <c>SCROLL01.DFA</c> and <c>SCROLL02.DFA</c>.</summary>
    public int RollerFrame;
    /// <summary>Cumulative archetype counts (X = Warrior, Y = Thief, Z = Mage) driving pedestal glow.</summary>
    public Vec3i ArchetypeCounts;
    /// <summary>Active archetype movie header during <see cref="CharCreationOverlayKind.QuizAnswerMovie"/>.</summary>
    public FlcMovie? ActiveMovie;
    /// <summary>Active archetype movie decoder during <see cref="CharCreationOverlayKind.QuizAnswerMovie"/>.</summary>
    public FlcDecoder? ActiveMovieDecoder;
}
