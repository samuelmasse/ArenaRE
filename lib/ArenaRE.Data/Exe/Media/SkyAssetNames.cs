namespace ArenaRE;

/// <summary>Sky palette, mountain, cloud, and celestial filenames unpacked from the Arena executable.</summary>
public readonly record struct SkyAssetNames(
    string DrearySky,
    string DaytimeSky,
    string MountainSnow,
    string MountainDesert,
    string MountainTemp,
    string Cloud,
    SkyCelestialAssets Celestials);
