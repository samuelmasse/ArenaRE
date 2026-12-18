namespace ArenaRE;

/// <summary>Volumetric fog projection tables and noise filename unpacked from the Arena executable.</summary>
public readonly record struct FogRendererTables(
    string NoiseFileName,
    short[] CornerBase,
    short RayYScale,
    int ColRecip);
