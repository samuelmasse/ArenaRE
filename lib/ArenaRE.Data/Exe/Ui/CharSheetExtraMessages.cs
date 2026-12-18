namespace ArenaRE;

/// <summary>Secondary character sheet quest, staff, and stack-count messages unpacked from the executable.</summary>
public readonly record struct CharSheetExtraMessages(
    string CantDropQuest,
    string DropWhat,
    string CantCastSpells,
    string QuestItemDesc,
    string StaffDescFormat,
    string StackCountFormat);
