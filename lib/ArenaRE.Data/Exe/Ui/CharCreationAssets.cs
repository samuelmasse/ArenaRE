namespace ArenaRE;

/// <summary>Character creation screen image and animation filenames unpacked from the executable.</summary>
public readonly record struct CharCreationAssets(
    string StartGameImageName,
    string ProvinceMapImageName,
    string NoExitImageName,
    string CharStatImageName,
    string BonusImageName,
    string UnrollDfaName,
    string QuizRoller0DfaName,
    string QuizRoller1DfaName);
