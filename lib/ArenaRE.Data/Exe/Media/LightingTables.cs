namespace ArenaRE;

/// <summary>Lighting, twilight ramp, dither, and fog tables unpacked from the Arena executable.</summary>
public readonly record struct LightingTables(
    string DefaultPaletteName,
    string NormalLightTableName,
    string FogLightTableName,
    string DitherMorningName,
    string DitherAfternoonName,
    ushort[] TwilightLightLevels,
    byte[] TwilightLampRgb6,
    FogRendererTables Fog);
