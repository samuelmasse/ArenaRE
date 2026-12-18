namespace ArenaRE;

/// <summary>Pre-allocated twilight, trig, and active light-table storage owned by <see cref="LevelLightState"/>.</summary>
public struct LevelLightTablesData
{
    public ushort[] TwilightLightLevels;
    public VgaRgb6[] TwilightLampColors;
    public short[] SinTable;
    public short[] CosTable;
    public LightTable? NormalLightTable;
    public LightTable? FogLightTable;
    public LightTable? ActiveLightTable;
}
