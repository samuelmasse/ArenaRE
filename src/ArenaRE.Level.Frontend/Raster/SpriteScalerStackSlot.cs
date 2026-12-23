namespace ArenaRE;

/// <summary>Identifies which classic billboard scaler call-stack depth a sprite draw occupies.</summary>
public enum SpriteScalerStackSlot : byte
{
    /// <summary>Column-list actor, corpse, projectile, effect, or loot-pile draw.</summary>
    ColumnEntity = 0,
    /// <summary>Static map-plane flat drawn from the wall-plane table.</summary>
    WallPlaneFlat = 1,
    /// <summary>Static floor-plane or perched prop flat drawn from the floor-plane pass.</summary>
    FloorPlaneFlat = 2,
}
