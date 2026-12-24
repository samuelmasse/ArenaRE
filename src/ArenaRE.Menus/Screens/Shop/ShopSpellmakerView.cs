namespace ArenaRE;

/// <summary>Immutable view data for the full interactive <c>SPELLMKR.IMG</c> Spellmaker UI.</summary>
/// <param name="Engine">Live <see cref="WorldSpellmaker"/> holding the active spell draft.</param>
/// <param name="SpellNameInput">Current custom spell name buffer.</param>
/// <param name="NameDrawnAtEditY">When true, renders SpellName at <c>y=48</c> instead of <c>y=47</c>.</param>
/// <param name="ShowNameCaret">When true, draws the classic XOR block caret at the end of the spell name.</param>
/// <param name="ClearConfirmTextColor">Classic DOS text color carried into the Clear confirmation stacked menu.</param>
/// <param name="SubOverlay">Active Spellmaker sub-overlay kind.</param>
/// <param name="Picker">Sub-menu and picker list view data.</param>
/// <param name="ActiveForm">Active parameter form when <see cref="SpellmakerSubOverlayKind.EffectForm"/> is active.</param>
/// <param name="MessageBoxText">Body text when <see cref="SpellmakerSubOverlayKind.MessageBox"/> is active.</param>
/// <param name="StatusLine">Feedback message tracked for the Spellmaker session.</param>
public readonly record struct ShopSpellmakerView(
    WorldSpellmaker Engine,
    string SpellNameInput,
    bool NameDrawnAtEditY,
    bool ShowNameCaret,
    byte ClearConfirmTextColor,
    SpellmakerSubOverlayKind SubOverlay,
    ShopSpellmakerPickerView Picker,
    ShopSpellmakerFormView? ActiveForm,
    string? MessageBoxText,
    string StatusLine);
