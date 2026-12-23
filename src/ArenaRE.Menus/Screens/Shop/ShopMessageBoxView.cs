namespace ArenaRE;

/// <summary>Immutable text and layout payload for shop marble message boxes and <c>MENUSCRN.IMG</c> strip messages.</summary>
/// <param name="Text">Body text rendered inside the message box or strip.</param>
/// <param name="Color">Palette index used for centered marble message box text.</param>
/// <param name="StripTextX">Left X pixel coordinate used when rendering a strip message inside <c>MENUSCRN.IMG</c>.</param>
/// <param name="UseFontA">Whether a centered marble message box uses <c>FONT_A</c> instead of <c>ARENA.FNT</c>.</param>
public readonly record struct ShopMessageBoxView(string Text, byte Color, int StripTextX, bool UseFontA);
