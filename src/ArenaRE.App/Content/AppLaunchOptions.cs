namespace ArenaRE;

/// <summary>Parsed command-line launch options for ArenaRE.</summary>
[App]
public class AppLaunchOptions
{
    private readonly string? gameDirectory;
    private readonly bool skipIntro;
    private readonly bool quickStart;
    private readonly int initialFrameDelay;

    /// <summary>Gets the explicitly requested Arena installation directory passed via <c>--game-dir</c>, if any.</summary>
    public string? GameDirectory => gameDirectory;
    /// <summary>Gets whether startup should skip the intro sequence and open the Title Menu directly.</summary>
    public bool SkipIntro => skipIntro;
    /// <summary>Gets whether startup should fast-start a default Hero directly into the Imperial Dungeon.</summary>
    public bool QuickStart => quickStart;
    /// <summary>Gets the initial per-frame detail delay (0..9) passed via <c>-e</c> or classic <c>-DELAY:N</c>.</summary>
    public int InitialFrameDelay => initialFrameDelay;

    /// <summary>Parses options from the current process command-line arguments.</summary>
    public AppLaunchOptions() : this(Parse(Environment.GetCommandLineArgs().AsSpan(1))) { }

    private AppLaunchOptions(AppLaunchOptions other)
        : this(other.GameDirectory, other.SkipIntro, other.QuickStart, other.InitialFrameDelay) { }

    private AppLaunchOptions(string? gameDirectory, bool skipIntro, bool quickStart, int initialFrameDelay)
    {
        this.gameDirectory = gameDirectory;
        this.skipIntro = skipIntro;
        this.quickStart = quickStart;
        this.initialFrameDelay = initialFrameDelay;
    }

    /// <summary>Parses options from <paramref name="args"/>.</summary>
    public static AppLaunchOptions Parse(ReadOnlySpan<string> args)
    {
        string? parsedDir = null;
        var parsedSkipIntro = false;
        var parsedQuickStart = false;
        var parsedDelay = 0;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i].StartsWith("--", StringComparison.Ordinal) ? args[i][1..] : args[i];

            if (arg.Equals("-game-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                parsedDir = args[++i];
            else if (arg.Equals("-skip-intro", StringComparison.OrdinalIgnoreCase))
                parsedSkipIntro = true;
            else if (arg.Equals("-quick-start", StringComparison.OrdinalIgnoreCase))
                parsedQuickStart = true;
            else if (arg.Equals("-e", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length
                && int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var separateDelay))
            {
                parsedDelay = Math.Clamp(separateDelay, 0, 9);
                i++;
            }
            else if (TryParseInlineDelay(arg, out var inlineDelay))
                parsedDelay = Math.Clamp(inlineDelay, 0, 9);
        }

        return new(parsedDir, parsedSkipIntro, parsedQuickStart, parsedDelay);
    }

    private static bool TryParseInlineDelay(string arg, out int delay)
    {
        delay = 0;

        if (arg.Length < 3 || arg[0] != '-')
            return false;

        if (arg[1] is 'e' or 'E')
        {
            var valueSpan = arg.AsSpan(2);

            if (valueSpan.Length > 0 && valueSpan[0] == ':')
                valueSpan = valueSpan[1..];

            return int.TryParse(valueSpan, NumberStyles.Integer, CultureInfo.InvariantCulture, out delay);
        }

        // Classic -DELAY:N flag: third character is 'E'/'e' and eighth character is digit '0'..'9'.
        if (arg.Length >= 8 && arg[2] is 'e' or 'E' && arg[7] >= '0' && arg[7] <= '9')
        {
            delay = arg[7] - '0';
            return true;
        }

        return false;
    }
}
