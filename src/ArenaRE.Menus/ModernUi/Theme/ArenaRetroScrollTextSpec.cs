namespace ArenaRE;

/// <summary>Styling and sizing specification for a clipped scrollable retro text viewport.</summary>
public readonly record struct ArenaRetroScrollTextSpec(
    Func<string> GetText,
    Font Font,
    int FontSize,
    Func<Vec4> TextColor,
    Func<Alignment> TextAlignment,
    bool Parchment,
    bool DropShadow,
    float MaxHeight);
