namespace ArenaRE;

/// <summary>Two-choice character creation menu labels and hotkeys unpacked from the executable.</summary>
public readonly record struct CharCreationMenuOption(
    string[] Options,
    char[] Keys);
