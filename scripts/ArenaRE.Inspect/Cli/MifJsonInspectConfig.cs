namespace ArenaRE;

/// <summary>CLI options for the <c>mif-json</c> structured map JSON inspection subcommand.</summary>
public record MifJsonInspectConfig
{
    /// <summary>Gets the <c>.MIF</c> map asset name.</summary>
    [ConfigArgument("MIF map asset name (for example START.MIF).", Order = 0)]
    public string? MifName { get; init; }

    /// <summary>Gets an optional zero-based floor index filter.</summary>
    [ConfigOption("Optional zero-based floor index filter.")]
    public int? Floor { get; init; }
}
