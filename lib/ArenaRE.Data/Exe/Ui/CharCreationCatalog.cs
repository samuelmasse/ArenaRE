namespace ArenaRE;

/// <summary>All character creation screen prompts, menus, traits, and assets unpacked from the executable.</summary>
public readonly record struct CharCreationCatalog(
    CharCreationPrompts Prompts,
    CharCreationFlowTexts FlowTexts,
    CharCreationGenderAndConfirm GenderAndConfirm,
    CharCreationAssets Assets,
    CharCreationMenus Menus);
