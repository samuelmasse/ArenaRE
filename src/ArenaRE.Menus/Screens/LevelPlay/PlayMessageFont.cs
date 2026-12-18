namespace ArenaRE;

/// <summary>Selects which classic bitmap font renders a blocking gameplay marble message box.</summary>
public enum PlayMessageFont
{
    /// <summary>Standard <c>ARENA.FNT</c> body font.</summary>
    Arena = 0,

    /// <summary>Large <c>FONT_A.DAT</c> heading/notice font.</summary>
    FontA = 1,

    /// <summary>Compact <c>TEENY.FNT</c> dialogue font.</summary>
    Teeny = 2,
}
