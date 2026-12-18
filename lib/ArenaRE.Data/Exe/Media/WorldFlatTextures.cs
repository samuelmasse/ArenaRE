namespace ArenaRE;

/// <summary>Effect flat, boat prow, and chasm animation filenames unpacked from the Arena executable.</summary>
public readonly record struct WorldFlatTextures(
    string[] EffectFlatNames,
    string BoatProwImageName,
    string WaterAnimName,
    string LavaAnimName);
