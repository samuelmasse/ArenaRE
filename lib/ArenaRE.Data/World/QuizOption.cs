namespace ArenaRE;

/// <summary>Single multiple-choice answer option inside QUESTION.TXT.</summary>
public readonly record struct QuizOption(string Text, QuizArchetype Archetype);
