namespace ArenaRE;

/// <summary>Loads classic serif, display-header, and monospace retro UI fonts with graceful cross-platform fallback.</summary>
[App]
public class ArenaRetroFonts(RootFonts fonts, RootInter inter, RootRoboto roboto)
{
    private FontCache cache;

    /// <summary>Gets the primary fantasy serif face used for body text, dialogue, and item lists.</summary>
    public Font Body => EnsureLoaded().Body;

    /// <summary>Gets the bold serif/engraved header face used for titles, buttons, and tabs.</summary>
    public Font Heading => EnsureLoaded().Heading;

    /// <summary>Gets the blackletter or ornamental serif face used on shop signboards and scroll titles.</summary>
    public Font Signboard => EnsureLoaded().Signboard;

    /// <summary>Gets the crisp monospace face used for green OP.IMG numerals and keycap badges.</summary>
    public Font Mono => roboto.Font;

    /// <summary>Gets the clean sans-serif face used inside small gamepad and keycap glyphs.</summary>
    public Font Glyph => inter.SemiBold;

    private ref FontCache EnsureLoaded()
    {
        if (cache.Loaded)
            return ref cache;

        cache.Body = TryLoadFirst(
            ["palab.ttf", "georgiab.ttf", "pala.ttf", "georgia.ttf", "timesbd.ttf"],
            inter.SemiBold);
        cache.Heading = TryLoadFirst(
            ["COPRGTB.TTF", "palab.ttf", "georgiab.ttf", "timesbd.ttf"],
            cache.Body);
        cache.Signboard = TryLoadFirst(
            ["OLDENGL.TTF", "COPRGTB.TTF", "palab.ttf", "georgiab.ttf"],
            cache.Heading);
        cache.Loaded = true;
        return ref cache;
    }

    private Font TryLoadFirst(ReadOnlySpan<string> fileNames, Font fallback)
    {
        var fontDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);

        if (string.IsNullOrEmpty(fontDir) || !Directory.Exists(fontDir))
            return fallback;

        for (var i = 0; i < fileNames.Length; i++)
        {
            var path = Path.Combine(fontDir, fileNames[i]);

            if (!File.Exists(path))
                continue;

            var data = File.ReadAllBytes(path);
            return fonts.Open(new() { Data = data });
        }

        return fallback;
    }

    private struct FontCache
    {
        public Font Body;
        public Font Heading;
        public Font Signboard;
        public bool Loaded;
    }
}
