namespace ArenaRE;

/// <summary>128x128 3-plane Arena voxel map, 16x16 sub-tile collision queries, automap fog-of-war, and metadata.</summary>
[Level]
public class LevelVoxelGrid
{
    /// <summary>Grid width and depth in tiles (128x128).</summary>
    public const int GridDim = VoxelCollisionRules.GridDim;
    /// <summary>Total voxel cells per map plane (16,384).</summary>
    public const int GridCells = VoxelCollisionRules.GridCells;
    /// <summary>World units per map tile (128).</summary>
    public const int TileUnits = VoxelCollisionRules.TileUnits;
    /// <summary>Half of one map tile in world units (64).</summary>
    public const int TileHalfUnits = VoxelCollisionRules.TileHalfUnits;
    /// <summary>Maximum number of custom automap notes per area.</summary>
    public const int MaxAutomapNotes = VoxelCollisionRules.MaxAutomapNotes;
    /// <summary>Width and height of the sub-tile collision mask (16).</summary>
    public const int CollisionMaskDim = VoxelCollisionRules.CollisionMaskDim;
    /// <summary>Byte length of the 16x16 collision mask buffer (256).</summary>
    public const int CollisionMaskBytes = VoxelCollisionRules.CollisionMaskBytes;
    /// <summary>Default standing player eye elevation and floor-vs-wall collision threshold (60).</summary>
    public const int StandingHeight = VoxelCollisionRules.StandingHeight;
    /// <summary>Default maximum step-up height onto raised blocks (48).</summary>
    public const int DefaultMaxStepHeight = VoxelCollisionRules.DefaultMaxStepHeight;
    /// <summary>Collision mask fill tag stamped by closed doors (0xB0).</summary>
    public const byte ClosedDoorFill = VoxelCollisionRules.ClosedDoorFill;
    /// <summary>Door open/closing state mask (0x0F00).</summary>
    public const ushort DoorStateMask = VoxelCollisionRules.DoorStateMask;
    /// <summary>Bit written to open a door when triggered by a creature (0x0200).</summary>
    public const ushort DoorOpenBit = VoxelCollisionRules.DoorOpenBit;
    /// <summary>FLOR word threshold separating solid floor (&lt; 0x0C00) from chasms (&gt;= 0x0C00).</summary>
    public const ushort ChasmFloorThreshold = VoxelCollisionRules.ChasmFloorThreshold;

    private readonly ushort[] floorPlane = new ushort[GridCells];
    private readonly ushort[] wallPlane = new ushort[GridCells];
    private readonly ushort[] ceilingPlane = new ushort[GridCells];
    private readonly byte[] automapSeen = new byte[GridCells];
    private readonly int[] wallBottomTable = new int[8];
    private readonly int[] wallTopTable = new int[16];
    private readonly VoxelGridAnnotations annotations = new();
    private readonly VoxelGridMetadata meta = new();

    /// <summary>Gets the 128x128 FLOR tile plane.</summary>
    public ushort[] FloorPlane => floorPlane;
    /// <summary>Gets the 128x128 MAP1 wall/object tile plane.</summary>
    public ushort[] WallPlane => wallPlane;
    /// <summary>Gets the 128x128 MAP2 upper-story/ceiling tile plane.</summary>
    public ushort[] CeilingPlane => ceilingPlane;
    /// <summary>Gets the 128x128 automap visibility table (0=unseen, 1..21=seen intensity).</summary>
    public byte[] AutomapSeen => automapSeen;
    /// <summary>Gets the scaled raised-block bottom elevation table (8 entries).</summary>
    public ReadOnlySpan<int> WallBottomTable => wallBottomTable;
    /// <summary>Gets the scaled raised-block height span table (16 entries).</summary>
    public ReadOnlySpan<int> WallTopTable => wallTopTable;
    /// <summary>Gets locks, triggers, targets, lights, automap notes, and text payload.</summary>
    public VoxelGridAnnotations Annotations => annotations;
    /// <summary>Gets loaded level geometry metadata, .INF descriptor, and area flags.</summary>
    public VoxelGridMetadata Meta => meta;

    /// <summary>Classifies a raw MAP1 tile word into its geometric <see cref="VoxelWallKind"/>.</summary>
    public static VoxelWallKind ClassifyWall(ushort w) => VoxelCollisionRules.ClassifyWall(w);

    /// <summary>Resets all planes, height tables, annotations, and metadata for a new loaded level.</summary>
    public void Reset(Vec2i mapSize, ArenaAreaKind areaKind, InfDescriptor? inf)
    {
        floorPlane.AsSpan().Clear();
        wallPlane.AsSpan().Clear();
        ceilingPlane.AsSpan().Clear();
        automapSeen.AsSpan().Clear();
        annotations.Reset();
        meta.Reset(mapSize, areaKind, inf);
        VoxelCollisionRules.InitializeWallHeightTables(areaKind, inf, wallBottomTable, wallTopTable);
    }

    /// <summary>Fills unused right and bottom margins outside active map bounds with zero on all three planes.</summary>
    public void FillPlaneMargins() => FillPlaneMargins(0, 0, 0);

    /// <summary>Fills unused right and bottom margins outside active map bounds on all three planes.</summary>
    public void FillPlaneMargins(ushort floorFill, ushort wallFill, ushort ceilingFill)
    {
        var size = meta.MapSize;
        VoxelCollisionRules.FillPlaneMargins(floorPlane, size.X, size.Y, floorFill);
        VoxelCollisionRules.FillPlaneMargins(wallPlane, size.X, size.Y, wallFill);
        VoxelCollisionRules.FillPlaneMargins(ceilingPlane, size.X, size.Y, ceilingFill);
    }

    /// <summary>Returns whether (tileX, tileY) lies within the active map bounds.</summary>
    public bool InBounds(int tx, int ty) => (uint)tx < (uint)meta.MapSize.X && (uint)ty < (uint)meta.MapSize.Y;

    /// <summary>Gets the raw FLOR word at (tileX, tileY).</summary>
    public ushort GetFloor(int tx, int ty) => InBounds(tx, ty) ? floorPlane[(ty << 7) | tx] : (ushort)0;

    /// <summary>Gets the raw MAP1 word at (tileX, tileY).</summary>
    public ushort GetWall(int tx, int ty) => InBounds(tx, ty) ? wallPlane[(ty << 7) | tx] : (ushort)0x0101;

    /// <summary>Gets the raw MAP2 word at (tileX, tileY).</summary>
    public ushort GetCeiling(int tx, int ty) => InBounds(tx, ty) ? ceilingPlane[(ty << 7) | tx] : (ushort)0;

    /// <summary>Sets the raw MAP1 word at (tileX, tileY).</summary>
    public void SetWall(int tx, int ty, ushort value)
    {
        if (InBounds(tx, ty))
            wallPlane[(ty << 7) | tx] = value;
    }

    /// <summary>Sets the raw FLOR word at (tileX, tileY).</summary>
    public void SetFloor(int tx, int ty, ushort value)
    {
        if (InBounds(tx, ty))
            floorPlane[(ty << 7) | tx] = value;
    }

    /// <summary>Computes the scaled bottom elevation of a raised-block MAP1 word.</summary>
    public int GetWallBottomHeight(ushort wall) => wallBottomTable[(wall >> 8) & 0x07];

    /// <summary>Computes the scaled top elevation (bottom + height span) of a raised-block MAP1 word.</summary>
    public int GetWallTopHeight(ushort wall) =>
        wallBottomTable[(wall >> 8) & 0x07] + wallTopTable[(wall >> 11) & 0x0F];

    /// <summary>Returns the bottom and top elevations for a raised-block MAP1 word.</summary>
    public (int Bottom, int Top) GetRaisedBlockSpan(ushort w)
    {
        var bottom = GetWallBottomHeight(w);
        return (bottom, bottom + wallTopTable[(w >> 11) & 0x0F]);
    }

    /// <summary>Evaluates whether a player at <paramref name="playerZ"/> stands on raised wall <paramref name="wallWord"/>.</summary>
    public bool TryGetWallStandingHeight(ushort wallWord, int playerZ, out int surfaceEyeHeight, out bool blockedByCeiling)
    {
        surfaceEyeHeight = StandingHeight;
        blockedByCeiling = false;

        if ((short)playerZ < StandingHeight || (short)wallWord < 0)
            return false;

        var (bottom, top) = GetRaisedBlockSpan(wallWord);

        if ((short)bottom > (short)playerZ)
            return false;

        var surface = top + StandingHeight;

        if (meta.AreaKind != ArenaAreaKind.Wilderness && surface > meta.CeilingHeight)
        {
            blockedByCeiling = true;
            return false;
        }

        surfaceEyeHeight = surface;
        return true;
    }

    /// <summary>Returns whether the MAP1 low byte ahead along <paramref name="heading"/> equals <paramref name="targetByte"/>.</summary>
    public bool IsFacingWallByte(int playerTileX, int playerTileY, int heading, byte targetByte)
    {
        var quadrant = ((heading + 0x40) & 0x1FF) >> 7;
        var (dx, dy) = VoxelCollisionShapes.AheadTileDeltas[quadrant];
        var tx = playerTileX + dx;
        var ty = playerTileY + dy;
        return InBounds(tx, ty) && (byte)(wallPlane[(ty << 7) | tx] & 0xFF) == targetByte;
    }

    /// <summary>Returns the floor surface height at (tileX, tileY), including chasms and raised blocks.</summary>
    public int GetFloorHeight(int tx, int ty)
    {
        if (!InBounds(tx, ty))
            return 0;

        var wall = wallPlane[(ty << 7) | tx];

        if (ClassifyWall(wall) == VoxelWallKind.RaisedBlock)
            return GetWallTopHeight(wall);

        var floorHi = floorPlane[(ty << 7) | tx] >> 8;

        if (floorHi == 0x0C)
            return -80;

        if (floorHi is 0x0D or 0x0E)
            return meta.IsOutdoorSky ? (meta.AreaKind == ArenaAreaKind.Wilderness ? -10 : -50) : -25;

        return 0;
    }

    /// <summary>Returns whether (tileX, tileY) is a dry pit (1), water (2), lava (3), or normal floor (0).</summary>
    public int GetChasmKind(int tx, int ty)
    {
        if (!InBounds(tx, ty))
            return 0;

        var hi = floorPlane[(ty << 7) | tx] >> 8;
        return hi is >= 0x0C and <= 0x0E ? hi - 0x0B : 0;
    }

    /// <summary>Clears <paramref name="mask256"/> and stamps the 3x3 neighborhood around the center tile.</summary>
    public void BuildCollisionMask(
        Span<byte> mask256,
        int centerTileX,
        int centerTileY,
        int playerZ,
        bool creatureMode,
        bool creatureBlockRaised,
        bool forceFloorPlane)
    {
        mask256[..CollisionMaskBytes].Clear();
        var useFloorPlane = !creatureMode && ((short)playerZ < StandingHeight || forceFloorPlane);
        var neighbors = creatureMode ? VoxelCollisionShapes.CreatureNeighbors : VoxelCollisionShapes.PlayerNeighbors;

        for (var i = 0; i < neighbors.Length; i++)
        {
            var n = neighbors[i];
            var nx = centerTileX + n.Dx;
            var ny = centerTileY + n.Dy;
            var tileWord = useFloorPlane
                ? (InBounds(nx, ny) ? floorPlane[(ny << 7) | nx] : (ushort)0)
                : (InBounds(nx, ny) ? wallPlane[(ny << 7) | nx] : (ushort)0x0101);

            var classified = ClassifyCollisionTileCore(
                tileWord,
                nx,
                ny,
                playerZ,
                n.DefaultFill,
                creatureMode,
                creatureBlockRaised,
                useFloorPlane,
                true);

            if (classified.IsBlocking)
                VoxelCollisionShapes.StampCollisionShape(mask256, n.ColShift, n.RowShift, classified.ShapeKind, classified.FillByte);
        }
    }

    /// <summary>Samples the 16x16 sub-tile collision cell for player movement.</summary>
    public VoxelSampledCell SampleCollisionCell(int worldX, int worldY, int playerZ) =>
        SampleCollisionCell(worldX, worldY, playerZ, false, false, false, false);

    /// <summary>Samples the 16x16 sub-tile collision cell under (<paramref name="worldX"/>, <paramref name="worldY"/>).</summary>
    public VoxelSampledCell SampleCollisionCell(
        int worldX,
        int worldY,
        int playerZ,
        bool creatureMode,
        bool creatureBlockRaised,
        bool creatureOpenDoors,
        bool forceFloorPlane)
    {
        var centerTx = worldX >> 7;
        var centerTy = worldY >> 7;

        if (!InBounds(centerTx, centerTy))
            return new(1, 0, false, default);

        Span<byte> mask = stackalloc byte[CollisionMaskBytes];
        BuildCollisionMask(mask, centerTx, centerTy, playerZ, creatureMode, creatureBlockRaised, forceFloorPlane);

        var cellIndex = (((worldY & 0x7F) >> 3) << 4) | ((worldX & 0x7F) >> 3);
        var cellValue = mask[cellIndex];

        if (cellValue == ClosedDoorFill && creatureMode && creatureOpenDoors)
        {
            var doorTile = meta.LastDoorTriggerTile;

            if (InBounds(doorTile.X, doorTile.Y) && !annotations.Locks.ContainsKey(doorTile))
            {
                var idx = (doorTile.Y << 7) | doorTile.X;
                wallPlane[idx] = (ushort)(wallPlane[idx] | DoorOpenBit);
                annotations.AddCreatureOpenedDoor(doorTile);
                var packedSquare = ((doorTile.Y & 0xFF) << 8) | ((doorTile.X & 0x7F) << 1);
                return new(0, packedSquare, true, doorTile);
            }
        }

        return new(cellValue, cellIndex, false, default);
    }

    /// <summary>Tests 16x16 sub-tile collision for normal walking at (<paramref name="worldX"/>, <paramref name="worldY"/>).</summary>
    public bool IsSubTileBlocked(int worldX, int worldY, int playerZ) =>
        IsSubTileBlocked(worldX, worldY, playerZ, false);

    /// <summary>Tests 16x16 sub-tile collision at the given world position and boat mode.</summary>
    public bool IsSubTileBlocked(int worldX, int worldY, int playerZ, bool isInBoat)
    {
        if (worldX < 0 || worldY < 0 || !InBounds(worldX >> 7, worldY >> 7))
            return true;

        return SampleCollisionCell(worldX, worldY, playerZ, false, false, false, isInBoat).CellValue != 0;
    }

    /// <summary>Returns whether a tile blocks horizontal movement at foot elevation <paramref name="footZ"/>.</summary>
    public bool IsTileBlocked(int tx, int ty, int footZ)
    {
        if (!InBounds(tx, ty))
            return true;

        var wall = wallPlane[(ty << 7) | tx];
        return ClassifyCollisionTileCore(wall, tx, ty, footZ + StandingHeight, 1, false, false, false, false).IsBlocking;
    }

    /// <summary>Reveals the circular 9x9 automap neighborhood around (tileX, tileY).</summary>
    public void RevealAutomapAround(int tx, int ty) => VoxelCollisionRules.RevealAutomapAround(automapSeen, meta.MapSize, tx, ty);

    /// <summary>Reveals the circular 9x9 automap neighborhood around (tileX, tileY) using the loaded catalog visibility table.</summary>
    public void RevealAutomapAround(int tx, int ty, AppArenaContent content)
    {
        if (content.IsLoaded)
            AutomapRules.MarkAutomapAroundPlayer(automapSeen, tx, ty, content.Catalog.Tables.Domains.UiScreens.Automap);
        else VoxelCollisionRules.RevealAutomapAround(automapSeen, meta.MapSize, tx, ty);
    }

    private VoxelTileClassification ClassifyCollisionTileCore(
        ushort tileWord,
        int tx,
        int ty,
        int playerZ,
        byte defaultFill,
        bool creatureMode,
        bool creatureBlockRaised,
        bool forceFloorPlane,
        bool recordDoorTrigger)
    {
        var result = VoxelCollisionRules.ClassifyTile(
            tileWord,
            playerZ,
            defaultFill,
            creatureMode,
            creatureBlockRaised,
            forceFloorPlane,
            meta.AreaKind,
            meta.CeilingHeight,
            meta.MaxStepHeight,
            wallBottomTable,
            wallTopTable,
            meta.Inf,
            out var isDoor);

        if (isDoor && recordDoorTrigger)
            meta.SetLastDoorTriggerTile(new(tx, ty));

        return result;
    }
}
