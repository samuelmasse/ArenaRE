namespace ArenaRE;

/// <summary>Macro expansion strings and word tables unpacked from the Arena executable.</summary>
public readonly record struct TextMacroCatalog(
    MacroWordTables Words,
    MacroPronounTables Pronouns,
    MacroQuestTables Quests,
    string ImperialRulerName,
    ushort[] ProvinceOathTemplateIds);
