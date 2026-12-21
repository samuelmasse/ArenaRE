namespace ArenaRE;

/// <summary>Sub-menu and picker list view data active on top of the Spellmaker canvas.</summary>
/// <param name="SubMenuTitle">Stacked menu heading when <see cref="SpellmakerSubOverlayKind.EffectsActionMenu"/> is active.</param>
/// <param name="SubMenuOptions">Stacked menu options when <see cref="SpellmakerSubOverlayKind.EffectsActionMenu"/> is active.</param>
/// <param name="SubListTitle">Picker heading when <see cref="SpellmakerSubOverlayKind.PickerList"/> is active.</param>
/// <param name="SubListItems">Picker items when <see cref="SpellmakerSubOverlayKind.PickerList"/> is active.</param>
/// <param name="SubListScroll">Scroll offset for the picker list.</param>
/// <param name="SubListSelected">Selected index for the picker list.</param>
public readonly record struct ShopSpellmakerPickerView(
    string? SubMenuTitle,
    IReadOnlyList<string>? SubMenuOptions,
    string? SubListTitle,
    IReadOnlyList<string>? SubListItems,
    int SubListScroll,
    int SubListSelected);
