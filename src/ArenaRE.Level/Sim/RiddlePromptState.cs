namespace ArenaRE;

/// <summary>Parsed riddle prompt waiting for keyboard answer input.</summary>
public readonly record struct RiddlePromptState(
    Vec2i Tile,
    int RightLockTag,
    int WrongLockTag,
    string QuestionText,
    IReadOnlyList<string> AcceptedAnswers,
    string CorrectText,
    string WrongText,
    int ShownTextHeightPx);
