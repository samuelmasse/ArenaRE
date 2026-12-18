namespace ArenaRE;

/// <summary>Result of splitting a paginated main-quest prompt buffer.</summary>
/// <param name="PageCount">Total number of pages produced.</param>
/// <param name="LineCount">Total number of lines counted (newline count + 1).</param>
/// <param name="Pages">Individual page strings separated at each line-per-page boundary.</param>
public readonly record struct QuestPagesSplit(ushort PageCount, ushort LineCount, IReadOnlyList<string> Pages);
