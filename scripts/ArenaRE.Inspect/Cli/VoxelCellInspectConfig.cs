namespace ArenaRE;

/// <summary>CLI options for the <c>voxel-cell</c> decoded tile JSON inspection subcommand.</summary>
public record VoxelCellInspectConfig
{
    /// <summary>Gets the <c>.MIF</c> map asset name.</summary>
    [ConfigArgument("MIF map asset name (for example START.MIF).", Order = 0)]
    public string? MifName { get; init; }

    /// <summary>Gets the zero-based floor index.</summary>
    [ConfigArgument("Zero-based floor index.", Order = 1)]
    public int? Floor { get; init; }

    /// <summary>Gets the tile column coordinate.</summary>
    [ConfigArgument("Tile column coordinate.", Order = 2)]
    public int? Col { get; init; }

    /// <summary>Gets the tile row coordinate.</summary>
    [ConfigArgument("Tile row coordinate.", Order = 3)]
    public int? Row { get; init; }
}
