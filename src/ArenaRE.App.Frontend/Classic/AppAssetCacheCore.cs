namespace ArenaRE;

/// <summary>Core preloaded UI graphic, palette, and font references held by <see cref="AppAssetCache"/>.</summary>
public struct AppAssetCacheCore
{
    /// <summary>16x16 software sword/arrow cursor graphic.</summary>
    public ImgGraphic? CursorSprite;

    /// <summary>Default Arena world palette (<c>PAL.COL</c>).</summary>
    public ArenaPalette? WorldPalette;

    /// <summary>Default Arena bitmap font (<c>ARENAFNT.DAT</c>).</summary>
    public ArenaFont? DefaultFont;
}
