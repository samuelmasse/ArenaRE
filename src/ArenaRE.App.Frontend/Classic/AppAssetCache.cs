namespace ArenaRE;

/// <summary>Application-scoped decoded graphic, palette, font, and cursor cache over <see cref="AppArenaContent"/>.</summary>
[App]
public class AppAssetCache(AppArenaContent content)
{
    private const string CursorAssetName = "ARENARW.IMG";
    private const string DefaultFontAssetName = "ARENAFNT.DAT";

    private readonly Dictionary<string, ImgGraphic> images = [];
    private readonly Dictionary<string, CifGraphic> cifs = [];
    private readonly Dictionary<string, ArenaPalette> palettes = [];
    private readonly Dictionary<string, ArenaFont> fonts = [];
    private readonly Dictionary<string, LightTable> lightTables = [];
    private readonly Dictionary<string, TextureSet> textureSets = [];
    private AppAssetCacheCore core;

    /// <summary>Gets the 16x16 Arena software sword/arrow cursor graphic when loaded.</summary>
    public ImgGraphic? CursorSprite => core.CursorSprite;
    /// <summary>Gets the default Arena world palette (<c>PAL.COL</c>) when loaded.</summary>
    public ArenaPalette? WorldPalette => core.WorldPalette;
    /// <summary>Gets the default Arena bitmap font (<c>ARENAFNT.DAT</c>) when loaded.</summary>
    public ArenaFont? DefaultFont => core.DefaultFont;

    /// <summary>Preloads core UI assets (cursor, world palette, and primary font) from mounted content.</summary>
    public void WarmCoreAssets()
    {
        if (!content.IsLoaded)
            return;

        core.CursorSprite = TryGetImage(CursorAssetName);
        core.WorldPalette = TryGetPalette(content.Catalog.TitleSequence.WorldPaletteName);
        core.DefaultFont = TryGetFont(DefaultFontAssetName);
    }

    /// <summary>Gets or decodes an .IMG graphic from the mounted archive.</summary>
    public ImgGraphic? TryGetImage(string name)
    {
        var key = name.ToUpperInvariant();

        if (images.TryGetValue(key, out var cached))
            return cached;

        if (!content.IsLoaded || !content.Archive.TryReadAllBytes(key, out var raw))
            return null;

        var parsed = ImgGraphic.Parse(raw);
        images[key] = parsed;
        return parsed;
    }

    /// <summary>Gets or decodes a .COL palette from the mounted archive.</summary>
    public ArenaPalette? TryGetPalette(string name)
    {
        var key = name.ToUpperInvariant();

        if (palettes.TryGetValue(key, out var cached))
            return cached;

        if (!content.IsLoaded || !content.Archive.TryReadAllBytes(key, out var raw))
            return null;

        var parsed = ArenaPalette.ParseCol(raw);
        palettes[key] = parsed;
        return parsed;
    }

    /// <summary>Gets or decodes a .DAT bitmap font from the mounted archive.</summary>
    public ArenaFont? TryGetFont(string name)
    {
        var key = name.ToUpperInvariant();

        if (fonts.TryGetValue(key, out var cached))
            return cached;

        if (!content.IsLoaded || !content.Archive.TryReadAllBytes(key, out var raw))
            return null;

        var parsed = ArenaFont.Parse(raw);
        fonts[key] = parsed;
        return parsed;
    }

    /// <summary>Gets or decodes a .CIF multi-frame sprite from the mounted archive.</summary>
    public CifGraphic? TryGetCif(string name)
    {
        var key = name.ToUpperInvariant();

        if (cifs.TryGetValue(key, out var cached))
            return cached;

        if (!content.IsLoaded || !content.Archive.TryReadAllBytes(key, out var raw))
            return null;

        var parsed = CifGraphic.Parse(raw);
        cifs[key] = parsed;
        return parsed;
    }

    /// <summary>Gets or decodes a .LGT light table from the mounted archive.</summary>
    public LightTable? TryGetLightTable(string name)
    {
        var key = name.ToUpperInvariant();

        if (lightTables.TryGetValue(key, out var cached))
            return cached;

        if (!content.IsLoaded || !content.Archive.TryReadAllBytes(key, out var raw))
            return null;

        var parsed = LightTable.Parse(raw);
        lightTables[key] = parsed;
        return parsed;
    }

    /// <summary>Gets or decodes a .SET wall texture atlas from the mounted archive.</summary>
    public TextureSet? TryGetTextureSet(string name)
    {
        var key = name.ToUpperInvariant();

        if (textureSets.TryGetValue(key, out var cached))
            return cached;

        if (!content.IsLoaded || !content.Archive.TryReadAllBytes(key, out var raw))
            return null;

        var parsed = TextureSet.Parse(raw);
        textureSets[key] = parsed;
        return parsed;
    }

    /// <summary>Loads and parses a .FLC movie stream from the mounted archive.</summary>
    public FlcMovie? TryLoadMovie(string name)
    {
        if (!content.IsLoaded || !content.Archive.TryReadAllBytes(name, out var raw))
            return null;

        return FlcMovie.Parse(raw);
    }

    /// <summary>Clears all cached decoded assets.</summary>
    public void Clear()
    {
        images.Clear();
        cifs.Clear();
        palettes.Clear();
        fonts.Clear();
        lightTables.Clear();
        textureSets.Clear();
        core = default;
    }
}
