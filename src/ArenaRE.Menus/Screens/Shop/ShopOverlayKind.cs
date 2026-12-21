namespace ArenaRE;

/// <summary>Active foreground UI overlay rendered by <see cref="LevelShopServiceRenderer"/>.</summary>
public enum ShopOverlayKind
{
    /// <summary>Stacked building service menu over <c>MENUSCRN.IMG</c>.</summary>
    None = 0,

    /// <summary>Scrollable <c>POPUP*.IMG</c> stock, inventory, room, drink, cure, or spell list.</summary>
    List = 1,

    /// <summary>Interactive haggle negotiation modal driven by <see cref="WorldHaggle"/>.</summary>
    Haggle = 2,

    /// <summary>Numeric entry modal for potion quantity, tavern nights, temple donation, or repair offer.</summary>
    NumericInput = 3,

    /// <summary>Yes/No (or Yes/No/Leave) confirmation modal.</summary>
    YesNo = 4,

    /// <summary>Read-only Mages Guild standard spell preview screen (<c>BUYSPELL.IMG</c>).</summary>
    SpellPreview = 5,

    /// <summary>Full interactive <c>SPELLMKR.IMG</c> Spellmaker powered by <see cref="WorldSpellmaker"/>.</summary>
    Spellmaker = 6,

    /// <summary>Centered classic marble message box (for example drink served or free room notice).</summary>
    MessageBox = 7,

    /// <summary>Click-to-dismiss bottom <c>MENUSCRN.IMG</c> strip message (for example temple service confirmation).</summary>
    StripMessage = 8,
}
