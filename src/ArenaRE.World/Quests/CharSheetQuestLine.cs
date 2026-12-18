namespace ArenaRE;

/// <summary>Single non-inventory quest or Staff of Chaos row appended to the character sheet equipment list.</summary>
public readonly record struct CharSheetQuestLine(string Label, bool IsStaffLine);
