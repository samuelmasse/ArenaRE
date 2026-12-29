namespace ArenaRE;

/// <summary>CLI options for the <c>mif</c> summary inspection subcommand.</summary>
public record MifNameInspectConfig
{
    /// <summary>Gets the <c>.MIF</c> map asset name to summarize.</summary>
    [ConfigArgument("MIF map asset name (for example START.MIF).", Order = 0)]
    public string? MifName { get; init; }
}
