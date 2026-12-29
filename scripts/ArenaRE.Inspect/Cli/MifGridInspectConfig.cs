namespace ArenaRE;

/// <summary>CLI options for the <c>mif-grid</c> ASCII map slice inspection subcommand.</summary>
public record MifGridInspectConfig
{
    /// <summary>Gets the <c>.MIF</c> map asset name.</summary>
    [ConfigArgument("MIF map asset name (for example START.MIF).", Order = 0)]
    public string? MifName { get; init; }

    /// <summary>Gets the zero-based floor level index.</summary>
    [ConfigArgument("Zero-based level index.", Order = 1)]
    public int? Level { get; init; }

    /// <summary>Gets the inclusive minimum column coordinate.</summary>
    [ConfigArgument("Inclusive starting column coordinate.", Order = 2)]
    public int? X0 { get; init; }

    /// <summary>Gets the inclusive minimum row coordinate.</summary>
    [ConfigArgument("Inclusive starting row coordinate.", Order = 3)]
    public int? Y0 { get; init; }

    /// <summary>Gets the inclusive maximum column coordinate.</summary>
    [ConfigArgument("Inclusive ending column coordinate.", Order = 4)]
    public int? X1 { get; init; }

    /// <summary>Gets the inclusive maximum row coordinate.</summary>
    [ConfigArgument("Inclusive ending row coordinate.", Order = 5)]
    public int? Y1 { get; init; }
}
