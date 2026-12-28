namespace ArenaRE;

/// <summary>Resolved icon or text visual specification for a single gamepad prompt badge.</summary>
public readonly record struct GamepadBadgeVisual(Texture2D? Icon, string Text, Vec4 Fill, Vec4 TextColor);

/// <summary>Pure mapping of canonical Xbox prompt tokens to Xbox, PlayStation, Nintendo, and Generic labels.</summary>
public static class AppGamepadPromptMapper
{
    private static readonly Vec4 PsDarkFill = new(0.133f, 0.145f, 0.192f, 1f);
    private static readonly Vec4 NinDarkFill = new(0.176f, 0.192f, 0.239f, 1f);
    private static readonly Vec4 GenDarkFill = new(0.118f, 0.129f, 0.169f, 1f);

    /// <summary>Resolves a canonical Xbox prompt token into its live icon or text badge specification.</summary>
    public static GamepadBadgeVisual ResolvePrompt(
        AppGamepadGlyphs glyphs, string canonical, GamepadGlyphStyle style, Vec4 fallbackFill, Vec4 fallbackText) =>
        canonical switch
        {
            "A" => glyphs.ResolveFaceButton(GamepadButtons.A, style),
            "B" => glyphs.ResolveFaceButton(GamepadButtons.B, style),
            "X" => glyphs.ResolveFaceButton(GamepadButtons.X, style),
            "Y" => glyphs.ResolveFaceButton(GamepadButtons.Y, style),
            "B / Start" => ResolveBackStart(style),
            "LB" => TextBadge(ResolveShoulder(style, true, false), fallbackFill, fallbackText),
            "RB" => TextBadge(ResolveShoulder(style, false, false), fallbackFill, fallbackText),
            "LB/RB" => TextBadge(ResolveShoulderPair(style, false), fallbackFill, fallbackText),
            "LT/RT" => TextBadge(ResolveShoulderPair(style, true), fallbackFill, fallbackText),
            "Start" => TextBadge(ResolveMenuButton(style, true), fallbackFill, fallbackText),
            "Back" => TextBadge(ResolveMenuButton(style, false), fallbackFill, fallbackText),
            "R3" => TextBadge(style == GamepadGlyphStyle.Nintendo ? "RS" : "R3", fallbackFill, fallbackText),
            "L3" => TextBadge(style == GamepadGlyphStyle.Nintendo ? "LS" : "L3", fallbackFill, fallbackText),
            _ => TextBadge(canonical, fallbackFill, fallbackText),
        };

    /// <summary>Formats a concise back-button label matching the active navigation device and glyph style.</summary>
    public static string FormatBackButton(bool isGamepad, GamepadGlyphStyle style) =>
        !isGamepad ? "BACK [Esc]" : $"BACK ({FormatBackToken(style)})";

    /// <summary>Formats a concise cancel/back key label for capture and reset prompts.</summary>
    public static string FormatBackToken(GamepadGlyphStyle style) => style switch
    {
        GamepadGlyphStyle.PlayStation => "Circle",
        GamepadGlyphStyle.Nintendo => "A",
        GamepadGlyphStyle.Generic => "East",
        _ => "B",
    };

    /// <summary>Formats a concise confirm key label for reset confirmation buttons.</summary>
    public static string FormatConfirmToken(GamepadGlyphStyle style) => style switch
    {
        GamepadGlyphStyle.PlayStation => "Cross",
        GamepadGlyphStyle.Nintendo => "B",
        GamepadGlyphStyle.Generic => "South",
        _ => "A",
    };

    private static GamepadBadgeVisual ResolveBackStart(GamepadGlyphStyle style) => style switch
    {
        GamepadGlyphStyle.PlayStation => TextBadge("Circle / Options", PsDarkFill, ArenaRetroPalette.FocusText),
        GamepadGlyphStyle.Nintendo => TextBadge("A / Plus", NinDarkFill, Vec4.One),
        GamepadGlyphStyle.Generic => TextBadge("East / Start", GenDarkFill, ArenaRetroPalette.FocusText),
        _ => TextBadge("B / Start", ArenaRetroPalette.PadBRed, Vec4.One),
    };

    private static string ResolveShoulder(GamepadGlyphStyle style, bool left, bool trigger) => (style, left, trigger) switch
    {
        (GamepadGlyphStyle.PlayStation or GamepadGlyphStyle.Generic, true, false) => "L1",
        (GamepadGlyphStyle.PlayStation or GamepadGlyphStyle.Generic, false, false) => "R1",
        (GamepadGlyphStyle.PlayStation or GamepadGlyphStyle.Generic, true, true) => "L2",
        (GamepadGlyphStyle.PlayStation or GamepadGlyphStyle.Generic, false, true) => "R2",
        (GamepadGlyphStyle.Nintendo, true, false) => "L",
        (GamepadGlyphStyle.Nintendo, false, false) => "R",
        (GamepadGlyphStyle.Nintendo, true, true) => "ZL",
        (GamepadGlyphStyle.Nintendo, false, true) => "ZR",
        (_, true, false) => "LB",
        (_, false, false) => "RB",
        (_, true, true) => "LT",
        _ => "RT",
    };

    private static string ResolveShoulderPair(GamepadGlyphStyle style, bool trigger) => (style, trigger) switch
    {
        (GamepadGlyphStyle.PlayStation or GamepadGlyphStyle.Generic, false) => "L1/R1",
        (GamepadGlyphStyle.PlayStation or GamepadGlyphStyle.Generic, true) => "L2/R2",
        (GamepadGlyphStyle.Nintendo, false) => "L/R",
        (GamepadGlyphStyle.Nintendo, true) => "ZL/ZR",
        (_, false) => "LB/RB",
        _ => "LT/RT",
    };

    private static string ResolveMenuButton(GamepadGlyphStyle style, bool isStart) => (style, isStart) switch
    {
        (GamepadGlyphStyle.PlayStation, true) => "Options",
        (GamepadGlyphStyle.PlayStation, false) => "Create",
        (GamepadGlyphStyle.Nintendo, true) => "Plus",
        (GamepadGlyphStyle.Nintendo, false) => "Minus",
        (GamepadGlyphStyle.Generic, false) => "Select",
        (_, true) => "Start",
        _ => "View",
    };

    private static GamepadBadgeVisual TextBadge(string text, Vec4 fill, Vec4 textColor) =>
        new(null, text, fill, textColor);
}
