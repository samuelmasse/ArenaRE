namespace ArenaRE;

/// <summary>Scrollable popup window visual style and hit-test geometry specification.</summary>
public readonly record struct ArenaUiListPanelSpec(
    string ImgName,
    int FontKind,
    byte FgColor,
    ArenaUiListTitleSpec Title,
    ArenaUiListRects Rects,
    bool RightAlignFinal);
