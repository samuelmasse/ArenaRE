namespace ArenaRE;

/// <summary>Camp modal prompts, confirmation options, condition labels, and disease names unpacked from the executable.</summary>
public readonly record struct PlayModalStrings(
    string CampTitle,
    string CampForAWhile,
    string CampUntilHealed,
    string CampHoursPrompt,
    string ConfirmYes,
    string ConfirmNo,
    string[] ConditionNames,
    string[] DiseaseNames);
