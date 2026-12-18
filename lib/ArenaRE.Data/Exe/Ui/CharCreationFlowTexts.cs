namespace ArenaRE;

/// <summary>Character creation biography, attribute, portrait, and title strings unpacked from the executable.</summary>
public readonly record struct CharCreationFlowTexts(
    string FactPrepend,
    string ProvinceAcceptFormat,
    string ProvinceContinueText,
    string AttrNoteText,
    string FaceIntroText,
    string RerollPrompt,
    string SpendPointsNotice,
    string ClassListTitle);
