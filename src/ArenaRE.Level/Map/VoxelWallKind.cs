namespace ArenaRE;

/// <summary>Decoded tile category of a MAP1 cell.</summary>
public enum VoxelWallKind
{
    /// <summary>Empty passable air tile (word == 0).</summary>
    Empty = 0,
    /// <summary>Full-height solid wall tile (high byte == low byte, bit 15 clear).</summary>
    SolidWall = 1,
    /// <summary>Raised platform or overhanging block with bottom/height table indices.</summary>
    RaisedBlock = 2,
    /// <summary>Static or dynamic billboard flat sprite (0x8xxx).</summary>
    FlatSprite = 3,
    /// <summary>Transparent fence or grating wall (0x9xxx; blocks when bit 8 is clear).</summary>
    Fence = 4,
    /// <summary>Thin edge barrier wall (0xAxxx; blocks when bit 8 is set).</summary>
    EdgeBarrier = 5,
    /// <summary>Animated swinging, sliding, or raising door (0xBxxx; blocks when bits 8..11 are zero).</summary>
    Door = 6,
    /// <summary>Diagonal half-tile wall (0xDxxx; bit 8 selects slash orientation).</summary>
    DiagonalWall = 7,
}
