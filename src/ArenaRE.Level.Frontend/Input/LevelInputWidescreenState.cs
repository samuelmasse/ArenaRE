namespace ArenaRE;

/// <summary>Widescreen pointer and inspect tracking state for Modern Renderer + Classic UI gameplay.</summary>
public struct LevelInputWidescreenState
{
    public Vec2i ViewportPos;
    public Vec2i RegionPos;
    public Vec2i LastInspectViewportPos;
    public bool IsWidescreen;
    public bool LastInspectInCenterRegion;
}
