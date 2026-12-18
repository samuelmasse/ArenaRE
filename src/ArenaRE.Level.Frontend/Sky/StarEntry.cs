namespace ArenaRE;

/// <summary>Single generated celestial star sprite or pixel-cluster entry.</summary>
public struct StarEntry
{
    /// <summary>Celestial sphere X coordinate.</summary>
    public ushort X;
    /// <summary>Celestial sphere Y coordinate.</summary>
    public ushort Y;
    /// <summary>Celestial sphere Z coordinate.</summary>
    public ushort Z;
    /// <summary>Number of points in the cluster, or 0 for a star sprite image.</summary>
    public ushort ClusterCount;
    /// <summary>Cluster pool start index when <see cref="ClusterCount"/> &gt; 0, or star image index 0..7.</summary>
    public int ClusterOrImageIndex;
}
