namespace ArenaRE;

/// <summary>Result of evaluating a player's answer to a riddle prompt.</summary>
public readonly record struct RiddleSubmitResult(
    bool IsCorrect,
    string ResponseText,
    int UnlockedDoorCount);
