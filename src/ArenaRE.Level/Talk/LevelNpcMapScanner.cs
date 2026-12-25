namespace ArenaRE;

/// <summary>Scans active voxel wall planes, MIF start points, and wilderness grids for gates and landmarks.</summary>
[Level]
public class LevelNpcMapScanner(
    AppArenaContent content,
    WorldSession session,
    LevelVoxelGrid grid,
    CityWildGenerator cityWild)
{
    private const int KeeperFlatItemId = 15;

    /// <summary>Collects city gate world coordinates from MIF header start points, falling back to <c>*MENU 7/8</c> walls.</summary>
    public List<Vec2i> CollectCityGateWorldPoints()
    {
        var points = new List<Vec2i>();

        if (content.IsLoaded
            && !string.IsNullOrWhiteSpace(session.Geography.Location.ActiveMifName)
            && content.Archive.TryReadAllBytes(session.Geography.Location.ActiveMifName.ToUpperInvariant(), out var mifBytes))
        {
            var mif = MifMap.Parse(mifBytes);

            for (var i = 0; i < mif.StartPoints.Count; i++)
                points.Add(new(mif.StartPoints[i].X, mif.StartPoints[i].Y));
        }

        if (points.Count == 0 && grid.Meta.Inf != null)
        {
            var tiles = new List<Vec2i>();
            ScanWallPlaneCityGates(grid.Meta.Inf.Metadata.MenuTextureIds, tiles);

            for (var i = 0; i < tiles.Count; i++)
            {
                points.Add(new(
                    (tiles[i].X << 7) + LevelVoxelGrid.TileHalfUnits,
                    (tiles[i].Y << 7) + LevelVoxelGrid.TileHalfUnits));
            }
        }

        return points;
    }

    /// <summary>Scans the 64x64 wilderness grid for the nearest block matching <paramref name="wildKind"/> (0..2).</summary>
    public bool TryFindNearestWildBlock(int wildKind, Vec3i playerPos, out Vec2i bestCoord)
    {
        bestCoord = default;
        var lists = content.Catalog.Tables.Domains.UiScreens.NpcTalk.Tables.WildBlockLists;
        var blockIds = (uint)wildKind < (uint)lists.Length ? lists[wildKind] : [];
        var wildGrid = cityWild.WildernessGrid;

        if (wildGrid.Length < CityWildGenerator.WildGridCells || blockIds.Length == 0)
            return false;

        var originX = (playerPos.X >> 13) + cityWild.WildernessOrigin.X;
        var originY = (playerPos.Y >> 13) + cityWild.WildernessOrigin.Y;
        ushort bestDist = LevelNpcTalkRules.PlaceSearchInitDist;
        var found = false;

        for (var row = 0; row < CityWildGenerator.WildGridDim; row++)
        {
            for (var col = 0; col < CityWildGenerator.WildGridDim; col++)
            {
                if (!ContainsByte(blockIds, wildGrid[(row << 6) | col]))
                    continue;

                var dist = LevelNpcTalkRules.SquaresBetweenTiles(originX, originY, col, row);

                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestCoord = new(col, row);
                    found = true;
                }
            }
        }

        return found;
    }

    /// <summary>Computes the active player's wilderness grid origin coordinates.</summary>
    public Vec2i GetWildernessBlockOrigin(Vec3i playerPos) =>
        new((playerPos.X >> 13) + cityWild.WildernessOrigin.X, (playerPos.Y >> 13) + cityWild.WildernessOrigin.Y);

    /// <summary>Scans the active 128x128 wall plane for the fallback wilderness landmark wall word.</summary>
    public bool TryFindWildFallbackWallTile(int wildKind, out Vec2i tile)
    {
        var targetWord = ResolveWildTargetWallWord(wildKind);

        if (targetWord != 0)
        {
            var walls = grid.WallPlane;

            for (var idx = 0; idx < LevelVoxelGrid.GridCells; idx++)
            {
                if (walls[idx] == targetWord)
                {
                    tile = new(idx & 0x7F, idx >> 7);
                    return true;
                }
            }
        }

        tile = default;
        return false;
    }

    private void ScanWallPlaneCityGates(int[] menuIds, List<Vec2i> gates)
    {
        var gateTexA = menuIds.Length > 7 ? menuIds[7] : -1;
        var gateTexB = menuIds.Length > 8 ? menuIds[8] : -1;

        if (gateTexA <= 0 && gateTexB <= 0)
            return;

        var walls = grid.WallPlane;

        for (var idx = 0; idx < LevelVoxelGrid.GridCells; idx++)
        {
            var wall = walls[idx];

            if (wall == 0)
                continue;

            var lo = (byte)(wall & 0xFF);
            var hi = (byte)(wall >> 8);

            if ((hi & 0x80) == 0 && lo != hi)
                continue;

            var texId = lo & 0x3F;

            if (texId == gateTexA || texId == gateTexB)
                gates.Add(new(idx & 0x7F, idx >> 7));
        }
    }

    private ushort ResolveWildTargetWallWord(int wildKind)
    {
        var inf = grid.Meta.Inf;

        if (inf == null)
            return 0;

        if (wildKind == 1)
        {
            var innTex = inf.Metadata.MenuTextureIds.Length > 3 ? inf.Metadata.MenuTextureIds[3] : 0;
            return innTex > 0 ? (ushort)(((innTex & 0xFF) << 8) | (innTex & 0xFF)) : (ushort)0;
        }

        if (wildKind == 2)
        {
            var templeTex = inf.Metadata.MenuTextureIds.Length > 4 ? inf.Metadata.MenuTextureIds[4] : 0;
            return templeTex > 0 ? (ushort)(((templeTex & 0xFF) << 8) | (templeTex & 0xFF)) : (ushort)0;
        }

        return inf.ItemFlats.TryGetValue(KeeperFlatItemId, out var keeperFlat)
            ? (ushort)(0x8000u | (uint)(keeperFlat & 0xFF))
            : (ushort)0;
    }

    private static bool ContainsByte(ReadOnlySpan<byte> span, byte value)
    {
        for (var i = 0; i < span.Length; i++)
        {
            if (span[i] == value)
                return true;
        }

        return false;
    }
}
