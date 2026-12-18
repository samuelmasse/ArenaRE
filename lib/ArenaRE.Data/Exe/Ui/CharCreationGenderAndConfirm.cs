namespace ArenaRE;

/// <summary>Character creation class traits, gender substitutions, and quiz palette data unpacked from the executable.</summary>
public readonly record struct CharCreationGenderAndConfirm(
    string ConfirmTitle,
    string MatchMalePhrase,
    string ReplaceFemalePrefix,
    string[] ClassTraits,
    string[] QuizFigureMovies,
    byte[] QuizPaletteShades,
    byte[] QuizPaletteBaseIndices);
