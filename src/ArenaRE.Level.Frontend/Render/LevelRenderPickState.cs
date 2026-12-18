namespace ArenaRE;

/// <summary>Per-column occlusion depth buffer and captured screen-space pick hit arrays.</summary>
public struct LevelRenderPickState
{
    /// <summary>Per-column opaque wall occlusion depth buffer.</summary>
    public int[] ZBuffer;
    /// <summary>Captured wall and door pick hits for the current frame.</summary>
    public Classic3DPickHit[] WallPickHits;
    /// <summary>Captured sprite pick hits for the current frame.</summary>
    public Classic3DPickHit[] SpritePickHits;
    /// <summary>Active number of entries in <see cref="WallPickHits"/>.</summary>
    public int WallPickCount;
    /// <summary>Active number of entries in <see cref="SpritePickHits"/>.</summary>
    public int SpritePickCount;
}
