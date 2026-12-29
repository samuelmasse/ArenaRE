namespace ArenaRE;

/// <summary>CLI options for the <c>inf-json</c> descriptor JSON inspection subcommand.</summary>
public record InfJsonInspectConfig
{
    /// <summary>Gets the <c>.INF</c> descriptor asset name.</summary>
    [ConfigArgument("INF descriptor asset name (for example START.INF).", Order = 0)]
    public string? InfName { get; init; }
}
