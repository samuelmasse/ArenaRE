namespace ArenaRE;

/// <summary>Character creation choice menus and quiz sound filename unpacked from the executable.</summary>
public readonly record struct CharCreationMenus(
    CharCreationMenuOption QuizMenu,
    CharCreationMenuOption Sex,
    CharCreationMenuOption Reroll,
    CharCreationMenuOption Confirm,
    string QuizAnswerSoundName);
