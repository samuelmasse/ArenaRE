namespace ArenaRE;

/// <summary>CLI options for the <c>mif-path</c> tile pathfinding inspection subcommand.</summary>
public record MifPathInspectConfig
{
    /// <summary>Gets the <c>.MIF</c> map asset name.</summary>
    [ConfigArgument("MIF map asset name (for example START.MIF).", Order = 0)]
    public string? MifName { get; init; }

    /// <summary>Gets the zero-based floor level index.</summary>
    [ConfigArgument("Zero-based level index.", Order = 1)]
    public int? Level { get; init; }

    /// <summary>Gets the starting tile column coordinate.</summary>
    [ConfigArgument("Start tile column coordinate.", Order = 2)]
    public int? StartX { get; init; }

    /// <summary>Gets the starting tile row coordinate.</summary>
    [ConfigArgument("Start tile row coordinate.", Order = 3)]
    public int? StartY { get; init; }

    /// <summary>Gets the goal tile column coordinate.</summary>
    [ConfigArgument("Goal tile column coordinate.", Order = 4)]
    public int? GoalX { get; init; }

    /// <summary>Gets the goal tile row coordinate.</summary>
    [ConfigArgument("Goal tile row coordinate.", Order = 5)]
    public int? GoalY { get; init; }
}
