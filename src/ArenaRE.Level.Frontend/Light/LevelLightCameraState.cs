namespace ArenaRE;

/// <summary>Camera light origin override and cold-start flag owned by <see cref="LevelLightState"/>.</summary>
public struct LevelLightCameraState
{
    public bool HasCameraLightPosOverride;
    public ushort CameraLightX;
    public ushort CameraLightY;
    public bool StartDungeonColdStartActive;
}
