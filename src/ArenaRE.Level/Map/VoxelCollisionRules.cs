namespace ArenaRE;

/// <summary>Pure voxel tile classification, raised-block height scaling, and plane margin rules.</summary>
public static class VoxelCollisionRules
{
    /// <summary>Grid width and depth in tiles (128x128).</summary>
    public const int GridDim = 128;
    /// <summary>Total voxel cells per map plane (16,384).</summary>
    public const int GridCells = GridDim * GridDim;
    /// <summary>World units per map tile (128).</summary>
    public const int TileUnits = 128;
    /// <summary>Half of one map tile in world units (64).</summary>
    public const int TileHalfUnits = 64;
    /// <summary>Maximum number of custom automap notes per area.</summary>
    public const int MaxAutomapNotes = 64;
    /// <summary>Width and height of the sub-tile collision mask (16, 8 world units per cell).</summary>
    public const int CollisionMaskDim = 16;
    /// <summary>Byte length of the 16x16 collision mask buffer (256 bytes).</summary>
    public const int CollisionMaskBytes = CollisionMaskDim * CollisionMaskDim;
    /// <summary>Default standing player eye elevation and floor-vs-wall collision threshold (60).</summary>
    public const int StandingHeight = 0x3C;
    /// <summary>Default maximum step-up height onto raised blocks (48).</summary>
    public const int DefaultMaxStepHeight = 0x30;
    /// <summary>Collision mask fill tag stamped by closed doors (0xB0).</summary>
    public const byte ClosedDoorFill = 0xB0;
    /// <summary>Door open/closing state mask (0x0F00; closed iff all 4 bits are 0).</summary>
    public const ushort DoorStateMask = 0x0F00;
    /// <summary>Bit written to open a door when triggered by a creature (0x0200).</summary>
    public const ushort DoorOpenBit = 0x0200;
    /// <summary>FLOR word threshold separating solid normal floor (&lt; 0x0C00) from chasms (&gt;= 0x0C00).</summary>
    public const ushort ChasmFloorThreshold = 0x0C00;
    /// <summary>Fixed-point multiplier applied to raised-block height tables in Wilderness areas (0.75x).</summary>
    public const int WildernessWallScaleFactor = 0xC0;
    /// <summary>Empty collision shape (does not stamp).</summary>
    public const int ShapeKindNone = 0;
    /// <summary>Full 16x16 solid square shape.</summary>
    public const int ShapeKindSolid = 1;
    /// <summary>Centered 8x8 diamond solid flat shape.</summary>
    public const int ShapeKindFlat = 2;
    /// <summary>Main-diagonal (\, |col - row| &lt;= 3) half-tile wall shape.</summary>
    public const int ShapeKindHalfA = 3;
    /// <summary>Anti-diagonal (/, |col + row - 15| &lt;= 3) half-tile wall shape.</summary>
    public const int ShapeKindHalfB = 4;

    private static readonly int[] IndoorWallBottom = [0, 12, 25, 37, 50, 62, 75, 87];
    private static readonly int[] CityWallBottom = [0, 16, 32, 48, 100, 200, 300, 400];
    private static readonly int[] WildWallBottom = [0, 16, 32, 48, 64, 80, 96, 112];
    private static readonly int[] DefaultWallTop = [6, 13, 19, 25, 31, 38, 44, 50, 56, 63, 69, 75, 81, 88, 94, 100];
    private static readonly int[] WildWallTop = [0, 8, 16, 24, 32, 40, 48, 56, 64, 72, 80, 88, 96, 104, 112, 120];

    /// <summary>Classifies a raw MAP1 tile word into its geometric <see cref="VoxelWallKind"/>.</summary>
    public static VoxelWallKind ClassifyWall(ushort w)
    {
        if (w == 0)
            return VoxelWallKind.Empty;

        if ((w & 0x8000) == 0)
            return (w & 0xFF) == (w >> 8) ? VoxelWallKind.SolidWall : VoxelWallKind.RaisedBlock;

        return (w >> 12) switch
        {
            0x8 => VoxelWallKind.FlatSprite,
            0x9 => VoxelWallKind.Fence,
            0xA => VoxelWallKind.EdgeBarrier,
            0xB => VoxelWallKind.Door,
            0xD => VoxelWallKind.DiagonalWall,
            _ => VoxelWallKind.Empty,
        };
    }

    /// <summary>Fills unused right and bottom margins outside active bounds with 0.</summary>
    public static void FillPlaneMargins(ushort[] plane, int width, int depth) =>
        FillPlaneMargins(plane, width, depth, 0);

    /// <summary>Fills unused right and bottom margins outside active bounds in a 128x128 plane.</summary>
    public static void FillPlaneMargins(ushort[] plane, int width, int depth, ushort fillWord)
    {
        var w = Math.Clamp(width, 0, GridDim);
        var d = Math.Clamp(depth, 0, GridDim);
        var restCols = GridDim - w;

        if (restCols > 0)
        {
            for (var row = 0; row < d; row++)
                plane.AsSpan((row << 7) + w, restCols).Fill(fillWord);
        }

        if (d < GridDim)
        {
            var belowStart = d << 7;
            plane.AsSpan(belowStart, GridCells - belowStart).Fill(fillWord);
        }
    }

    /// <summary>Initializes and scales raised-block bottom and top height tables for <paramref name="areaKind"/>.</summary>
    public static void InitializeWallHeightTables(
        ArenaAreaKind areaKind,
        InfDescriptor? inf,
        Span<int> wallBottomTable,
        Span<int> wallTopTable)
    {
        var isWild = areaKind == ArenaAreaKind.Wilderness;
        var isCity = areaKind == ArenaAreaKind.City;
        var bottomSrc = isWild ? WildWallBottom : isCity ? CityWallBottom : IndoorWallBottom;
        var topSrc = isWild ? WildWallTop : DefaultWallTop;
        bottomSrc.CopyTo(wallBottomTable);
        topSrc.CopyTo(wallTopTable);

        if (isWild)
            ScaleWallHeightTables(wallBottomTable, wallTopTable, WildernessWallScaleFactor);

        var wallScale = inf != null ? inf.Metadata.CeilingWallScale : 0;

        if (wallScale >= 32)
            ScaleWallHeightTables(wallBottomTable, wallTopTable, wallScale);
    }

    /// <summary>Stamps a 16x16 collision shape into <paramref name="mask256"/> shifted by col/row offsets.</summary>
    public static void StampCollisionShape(Span<byte> mask256, int colShift, int rowShift, int shapeKind, byte fillByte) =>
        VoxelCollisionShapes.StampCollisionShape(mask256, colShift, rowShift, shapeKind, fillByte);

    /// <summary>Classifies a MAP1 or low-height FLOR word into its collision shape and fill tag.</summary>
    public static VoxelTileClassification ClassifyTile(
        ushort tileWord,
        int playerZ,
        byte defaultFill,
        bool creatureMode,
        bool creatureBlockRaised,
        bool forceFloorPlane,
        ArenaAreaKind areaKind,
        int ceilingHeight,
        int maxStepHeight,
        ReadOnlySpan<int> wallBottomTable,
        ReadOnlySpan<int> wallTopTable,
        InfDescriptor? inf,
        out bool isDoor)
    {
        isDoor = false;

        if (!creatureMode && ((short)playerZ < StandingHeight || forceFloorPlane))
            return new(tileWord < ChasmFloorThreshold, ShapeKindSolid, defaultFill);

        if (tileWord == 0)
            return new(false, ShapeKindNone, defaultFill);

        var lowByte = (byte)(tileWord & 0xFF);
        var highByte = (byte)(tileWord >> 8);

        if ((tileWord & 0x8000) == 0)
        {
            return ClassifySolidOrRaisedTile(
                tileWord,
                lowByte,
                highByte,
                playerZ,
                defaultFill,
                creatureMode,
                creatureBlockRaised,
                areaKind,
                ceilingHeight,
                maxStepHeight,
                wallBottomTable,
                wallTopTable);
        }

        return ClassifySpecialTile(tileWord, lowByte, highByte >> 4, inf, out isDoor);
    }

    private static VoxelTileClassification ClassifySolidOrRaisedTile(
        ushort tileWord,
        byte lowByte,
        byte highByte,
        int playerZ,
        byte defaultFill,
        bool creatureMode,
        bool creatureBlockRaised,
        ArenaAreaKind areaKind,
        int ceilingHeight,
        int maxStepHeight,
        ReadOnlySpan<int> wallBottomTable,
        ReadOnlySpan<int> wallTopTable)
    {
        if (highByte == lowByte || (creatureBlockRaised && creatureMode))
            return new(true, ShapeKindSolid, lowByte);

        var bottom = wallBottomTable[(tileWord >> 8) & 0x07];
        var top = bottom + wallTopTable[(tileWord >> 11) & 0x0F];

        if ((short)bottom > (short)playerZ)
            return new(false, ShapeKindNone, defaultFill);

        var clearance = top;

        if (areaKind != ArenaAreaKind.Wilderness)
        {
            clearance += StandingHeight;

            if (clearance >= ceilingHeight)
                return new(true, ShapeKindSolid, (byte)(clearance & 0xFF));
        }

        var rise = (short)(clearance - playerZ);

        if (rise > (short)maxStepHeight)
            return new(true, ShapeKindSolid, (byte)(rise & 0xFF));

        return new(false, ShapeKindNone, defaultFill);
    }

    private static VoxelTileClassification ClassifySpecialTile(
        ushort tileWord,
        byte lowByte,
        int kindNibble,
        InfDescriptor? inf,
        out bool isDoor)
    {
        isDoor = false;

        switch (kindNibble)
        {
            case 0x08:
                if ((tileWord & 0x0200) != 0)
                    return new(false, ShapeKindFlat, 0x80);

                var fill = (byte)((0x80 | lowByte) + 1);
                var isSolidFlat = inf != null && (uint)lowByte < (uint)inf.Flats.Count && inf.Flats[lowByte].IsSolid;
                return new(isSolidFlat, ShapeKindFlat, fill);

            case 0x0D:
                return new(true, (tileWord & 0x0100) == 0 ? ShapeKindHalfA : ShapeKindHalfB, (byte)(0x80 | lowByte));

            case 0x0A:
                return new((tileWord & 0x0100) != 0, ShapeKindSolid, lowByte);

            case 0x09:
                return new((tileWord & 0x0100) == 0, ShapeKindSolid, lowByte);

            case 0x0B:
                isDoor = true;
                return new((tileWord & DoorStateMask) == 0, ShapeKindSolid, ClosedDoorFill);

            default:
                return new(false, ShapeKindHalfA, 0x80);
        }
    }

    /// <summary>Reveals the circular 9x9 automap neighborhood around (tileX, tileY).</summary>
    public static void RevealAutomapAround(Span<byte> automapSeen, Vec2i mapSize, int tx, int ty)
    {
        for (var dy = -4; dy <= 4; dy++)
        {
            var ny = ty + dy;

            if ((uint)ny >= (uint)mapSize.Y)
                continue;

            var rowBase = ny << 7;

            for (var dx = -4; dx <= 4; dx++)
            {
                var nx = tx + dx;

                if ((uint)nx >= (uint)mapSize.X)
                    continue;

                var dist2 = dx * dx + dy * dy;
                var val = dist2 <= 2 ? (byte)21 : dist2 <= 8 ? (byte)14 : dist2 <= 18 ? (byte)7 : (byte)0;

                if (val > automapSeen[rowBase + nx])
                    automapSeen[rowBase + nx] = val;
            }
        }
    }

    private static void ScaleWallHeightTables(Span<int> bottom, Span<int> top, int scaleFactor)
    {
        for (var i = 0; i < bottom.Length; i++)
            bottom[i] = (bottom[i] * scaleFactor) >> 8;

        for (var i = 0; i < top.Length; i++)
            top[i] = (top[i] * scaleFactor) >> 8;
    }
}
