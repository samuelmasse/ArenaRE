namespace ArenaRE;

/// <summary>Behavioral flags for scaled billboard sprite blitting.</summary>
/// <param name="Mirror">Horizontally mirrors source columns.</param>
/// <param name="Fullbright">Skips light-table shading.</param>
/// <param name="Translucent">Shades existing framebuffer pixels through the light table.</param>
/// <param name="IsReflectPuddle">Applies two-pass horizon puddle reflection after blitting.</param>
/// <param name="IsPackedDfa">Marks sprites from packed animated assets for scaler state tracking.</param>
public readonly record struct SpriteBlitFlags(
    bool Mirror,
    bool Fullbright,
    bool Translucent,
    bool IsReflectPuddle,
    bool IsPackedDfa);
