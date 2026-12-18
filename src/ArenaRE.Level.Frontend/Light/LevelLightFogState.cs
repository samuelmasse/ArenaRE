namespace ArenaRE;

/// <summary>Pre-allocated 40x25 outdoor fog raycast buffers and noise table owned by <see cref="LevelLightState"/>.</summary>
public struct LevelLightFogState
{
    public short[] CornerBase;
    public short[] CornerRot;
    public ushort[] NoiseMap;
    public ushort[] Grid;
    public short[] VertDeltas;
    public int ColRecip;
    public short RayYScale;
    public bool NoiseLoaded;
}
