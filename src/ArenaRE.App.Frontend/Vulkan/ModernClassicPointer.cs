namespace ArenaRE;

/// <summary>Mapped window pointer coordinates for Modern Renderer + Classic UI widescreen gameplay.</summary>
public readonly record struct ModernClassicPointer(
    Vec2i ClassicPos,
    Vec2i ViewportPos,
    Vec2 WindowUv,
    float ViewportClassicWidth,
    bool IsWidescreen);
