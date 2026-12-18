namespace ArenaRE;

/// <summary>Static level, near-cached, and dynamic moving point-light arrays owned by <see cref="LevelLightState"/>.</summary>
public struct LevelLightListsData
{
    public PointLightSource[] LevelLights;
    public PointLightSource[] NearLights;
    public PointLightSource[] MovingLightSlots;
    public PointLightSource[] PackedMovingLights;
    public byte[] BehindFlags;
    public int LevelLightCount;
    public int NearLightCount;
    public int PackedMovingLightCount;
}
