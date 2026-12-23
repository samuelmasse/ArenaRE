namespace ArenaRE;

/// <summary>Snapshot of camera pose, area metrics, and lighting state for the current 3D frame.</summary>
public struct LevelRenderFrameContext
{
    /// <summary>Camera pose and projection parameters.</summary>
    public FrameCameraContext Pose;
    /// <summary>Area dimensions, outdoor flags, fog fill, and light table.</summary>
    public FrameWorldContext World;
    /// <summary>Daylight flag, shade row bounds, and sky light level.</summary>
    public FrameLightContext Light;
    /// <summary>Un-offset player world XZ position prior to eye-behind camera offset.</summary>
    public Vec2i PlayerWorldPos;
}
