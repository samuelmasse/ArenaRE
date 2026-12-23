namespace ArenaRE;

/// <summary>Foreground modal and overlay payloads consumed by <see cref="LevelShopServiceRenderer"/>.</summary>
/// <param name="List">Scrollable list payload for <see cref="ShopOverlayKind.List"/>.</param>
/// <param name="Haggle">Haggle modal payload for <see cref="ShopOverlayKind.Haggle"/>.</param>
/// <param name="NumericInput">Numeric prompt payload for <see cref="ShopOverlayKind.NumericInput"/>.</param>
/// <param name="YesNo">Confirmation payload for <see cref="ShopOverlayKind.YesNo"/>.</param>
/// <param name="SpellPreview">Standard spell preview payload for <see cref="ShopOverlayKind.SpellPreview"/>.</param>
/// <param name="Spellmaker">Interactive Spellmaker payload for <see cref="ShopOverlayKind.Spellmaker"/>.</param>
/// <param name="MessageBox">
/// Body text and layout for <see cref="ShopOverlayKind.MessageBox"/> or <see cref="ShopOverlayKind.StripMessage"/>.
/// </param>
/// <param name="LingeringButtonsImg">Optional lingering <c>YESNO.IMG</c> or <c>NEGOTBUT.IMG</c> strip on <c>MENUSCRN.IMG</c>.</param>
public readonly record struct ShopOverlayPayloadView(
    ShopListView List,
    ShopHaggleView? Haggle,
    ShopNumericInputView? NumericInput,
    ShopYesNoView? YesNo,
    ShopSpellPreviewView? SpellPreview,
    ShopSpellmakerView? Spellmaker,
    ShopMessageBoxView? MessageBox,
    string? LingeringButtonsImg);
