namespace ArenaRE;

/// <summary>Character creation prompt and confirmation strings unpacked from the executable.</summary>
public readonly record struct CharCreationPrompts(
    string ClassMethodPrompt,
    string QuizIntroText,
    string NamePromptFormat,
    string SexPrompt,
    string ProvinceMapPromptFormat,
    string QuizConfirmFormat,
    string ProvinceConfirmFormat,
    string ProvinceBioFormat);
