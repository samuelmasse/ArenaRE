namespace ArenaRE;

/// <summary>Mutable state for centered shop marble message boxes and standard spell previews.</summary>
public struct ShopMessageBoxState
{
    /// <summary>Body text of the active shop message box.</summary>
    public string Text;

    /// <summary>Palette index used to render the message box text.</summary>
    public byte Color;

    /// <summary>Left X pixel coordinate used when rendering a strip message inside <c>MENUSCRN.IMG</c>.</summary>
    public int StripTextX;

    /// <summary>Index into the Mages Guild standard spell list currently being previewed.</summary>
    public int PreviewSpellOptionIndex;

    /// <summary>Prepared view-model for the active standard spell preview screen.</summary>
    public ShopSpellPreviewView PreviewSpellView;

    /// <summary>Optional callback invoked after the active shop message box finishes dissolving out.</summary>
    public Action? OnDismiss;

    /// <summary>Whether the centered marble message box renders with <c>FONT_A</c> instead of <c>ARENA.FNT</c>.</summary>
    public bool UseFontA;
}
