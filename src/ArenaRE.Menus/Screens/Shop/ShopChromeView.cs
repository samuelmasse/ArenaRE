namespace ArenaRE;

/// <summary>Backdrop banner, stacked menu, dialogue, gold readout, and cursor presentation settings.</summary>
/// <param name="Kind">Active building service kind.</param>
/// <param name="Title">Building banner title.</param>
/// <param name="MenuTitle">Stacked menu heading when <see cref="ShopOverlayKind.None"/> is active.</param>
/// <param name="MenuOptions">Stacked menu entries.</param>
/// <param name="Dialogue">Dialogue or status copy rendered inside <c>MENUSCRN.IMG</c>.</param>
/// <param name="ShowGoldLeft">Whether to draw <c>Gold left :  N</c> inside <c>MENUSCRN.IMG</c>.</param>
/// <param name="HideCursor">Whether to suppress mouse cursor rendering.</param>
/// <param name="MessageBoxColor">Palette index for <see cref="ShopOverlayKind.MessageBox"/> text.</param>
public readonly record struct ShopChromeView(
    ArenaShopKind Kind,
    string Title,
    string MenuTitle,
    IReadOnlyList<string> MenuOptions,
    string Dialogue,
    bool ShowGoldLeft,
    bool HideCursor,
    byte MessageBoxColor);
