namespace ArenaRE;

/// <summary>Dynamic point-light slot tracked for active spell projectiles.</summary>
public struct MagicDynamicLightSlot
{
    /// <summary>Whether this dynamic light slot is currently allocated.</summary>
    public bool Active;

    /// <summary>World X coordinate of the light source.</summary>
    public int X;

    /// <summary>World Y coordinate of the light source.</summary>
    public int Y;

    /// <summary>Illumination radius in world units.</summary>
    public ushort Radius;
}
