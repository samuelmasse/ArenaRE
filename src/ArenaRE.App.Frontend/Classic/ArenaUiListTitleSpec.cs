namespace ArenaRE;

/// <summary>Title banner font, vertical coordinate, and color metadata for a popup list panel.</summary>
public readonly record struct ArenaUiListTitleSpec(
    bool HasTitle,
    int TitleY,
    byte TitleColor,
    int TitleFontKind);
