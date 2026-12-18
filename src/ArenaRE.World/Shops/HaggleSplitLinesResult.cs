namespace ArenaRE;

/// <summary>Paginated dialogue metrics for a wrapped merchant speech string.</summary>
/// <param name="LineCount">Total wrapped lines.</param>
/// <param name="PageCount">Total dialogue pages.</param>
/// <param name="Lines">Individual wrapped lines.</param>
/// <param name="Pages">Grouped dialogue pages.</param>
public readonly record struct HaggleSplitLinesResult(
    int LineCount,
    int PageCount,
    IReadOnlyList<string> Lines,
    IReadOnlyList<string> Pages);
