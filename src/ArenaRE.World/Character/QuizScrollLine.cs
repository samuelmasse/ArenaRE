namespace ArenaRE;

/// <summary>Single pre-wrapped parchment line inside the animated class quiz scroll viewport.</summary>
/// <param name="Text">Visible text for this scroll row with archetype tags blanked out.</param>
/// <param name="OptionIndex">0..2 for lines belonging to answer a/b/c, or -1 for prompt/blank lines.</param>
public readonly record struct QuizScrollLine(string Text, int OptionIndex);
