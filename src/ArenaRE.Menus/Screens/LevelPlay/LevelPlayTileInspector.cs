namespace ArenaRE;

/// <summary>Performs tile raycasts and resolves building sign, city menu, wilderness, door, and flat look-at descriptions.</summary>
[Level]
public class LevelPlayTileInspector(
    AppArenaContent content,
    WorldSession session,
    LevelPlaySimulationHub sim)
{
    /// <summary>Traces solid walls along the look ray to occlude actors or loot piles behind walls.</summary>
    public double TraceFirstSolidWallDistance(Vec3i origin, double rx, double ry, double maxDist)
    {
        var prevTx = origin.X >> 7;
        var prevTy = origin.Y >> 7;

        for (var dist = 24.0; dist < maxDist; dist += 16.0)
        {
            var tx = (origin.X + (int)Math.Round(rx * dist)) >> 7;
            var ty = (origin.Y + (int)Math.Round(ry * dist)) >> 7;

            if (tx == prevTx && ty == prevTy)
                continue;

            prevTx = tx;
            prevTy = ty;

            if (!sim.Grid.InBounds(tx, ty))
                return dist;

            var wall = sim.Grid.GetWall(tx, ty);
            var kind = LevelVoxelGrid.ClassifyWall(wall);

            if (kind is VoxelWallKind.SolidWall or VoxelWallKind.DiagonalWall or VoxelWallKind.EdgeBarrier
                || (kind == VoxelWallKind.Door && (wall & LevelVoxelGrid.DoorStateMask) == 0))
            {
                return dist;
            }
        }

        return maxDist;
    }

    /// <summary>Walks voxel tiles along the look ray and posts a HUD banner for the first recognizable target.</summary>
    public void InspectTilesAlongRay(Vec3i origin, double rx, double ry)
    {
        var prevTx = origin.X >> 7;
        var prevTy = origin.Y >> 7;

        for (var dist = 24; dist <= 384; dist += 16)
        {
            var tx = (origin.X + (int)Math.Round(rx * dist)) >> 7;
            var ty = (origin.Y + (int)Math.Round(ry * dist)) >> 7;

            if (tx == prevTx && ty == prevTy)
                continue;

            prevTx = tx;
            prevTy = ty;

            if (!sim.Grid.InBounds(tx, ty))
                break;

            var wall = sim.Grid.GetWall(tx, ty);

            if (wall == 0)
                continue;

            var kind = LevelVoxelGrid.ClassifyWall(wall);

            if (TryInspectBuildingOrMenuTile(tx, ty, wall, out var buildingMsg))
            {
                sim.Motor.ShowMessage(buildingMsg, 60);
                return;
            }

            if (kind == VoxelWallKind.Door)
            {
                sim.Motor.ShowMessage(LevelPlayWorldLookup.DescribeDoorAt(sim.Grid, tx, ty, wall), 50);
                return;
            }

            if (kind == VoxelWallKind.FlatSprite
                && LevelPlayWorldLookup.TryInspectStaticFlat(session, sim.Grid, wall & 0xFF, out var flatMsg))
            {
                sim.Motor.ShowMessage(flatMsg, 50);
                return;
            }

            if (kind is VoxelWallKind.SolidWall or VoxelWallKind.DiagonalWall or VoxelWallKind.EdgeBarrier)
                break;
        }
    }

    private bool TryInspectBuildingOrMenuTile(int tx, int ty, ushort wall, out string description)
    {
        description = string.Empty;
        var tile = new Vec2i(tx, ty);
        var buildings = session.Geography.CityBuildings;

        for (var i = 0; i < buildings.Count; i++)
        {
            var b = buildings[i];

            if (b.Tile != tile || string.IsNullOrWhiteSpace(b.GeneratedName))
                continue;

            description = b.GeneratedName;
            TryRecordLookAutomapNote(tile, b.GeneratedName);
            return true;
        }

        if (sim.Grid.Meta.Inf == null)
            return false;

        var wallLo = (byte)(wall & 0xFF);
        var wallHi = (byte)(wall >> 8);

        if ((wallHi & 0x80) == 0 && wallLo != wallHi)
            return false;

        var matchedIndex = FindMenuTextureIndex(sim.Grid.Meta.Inf.Metadata.MenuTextureIds, wallLo & 0x3F);
        return matchedIndex >= 0 && TryDescribeMatchedMenuTile(tile, matchedIndex, out description);
    }

    private static int FindMenuTextureIndex(int[] menuIds, int texId)
    {
        for (var i = 0; i < menuIds.Length; i++)
        {
            if (menuIds[i] == texId)
                return i;
        }

        return -1;
    }

    private bool TryDescribeMatchedMenuTile(Vec2i tile, int matchedIndex, out string description)
    {
        description = string.Empty;
        var areaKind = sim.Grid.Meta.AreaKind;

        if (areaKind == ArenaAreaKind.Interior)
        {
            description = $"Exit to {session.Geography.Location.LocationName}.";
            return true;
        }

        if (areaKind == ArenaAreaKind.City)
            return TryDescribeCityMenuTile(tile, matchedIndex, out description);

        if (areaKind != ArenaAreaKind.Wilderness)
            return false;

        description = matchedIndex switch
        {
            1 => "Crypt",
            2 => "Farmhouse",
            3 => "Wilderness Inn",
            4 => "Wilderness Temple",
            5 => "Tower",
            6 or 7 => $"Gate to {session.Geography.Location.LocationName}",
            8 or 9 => "Dungeon Entrance",
            _ => string.Empty,
        };
        return description.Length > 0;
    }

    private bool TryDescribeCityMenuTile(Vec2i tile, int matchedIndex, out string description)
    {
        switch (matchedIndex)
        {
            case 0:
                description = "Equipment Store";
                return true;
            case 1:
                description = "Tavern";
                return true;
            case 2:
                description = content.Catalog.Tables.Domains.UiScreens.PlayUi.Hud.LookMagesGuildName;
                TryRecordLookAutomapNote(tile, description);
                return true;
            case 3:
                description = "Temple";
                return true;
            case 4:
            case 5:
            case 6:
                description = "Residence";
                return true;
            case 7:
            case 8:
                description = "City Gate";
                return true;
            case 9:
                description = "Noble Residence";
                return true;
            case 11:
            case 12:
            case 13:
                description = session.Geography.Location.ProvinceIndex == 8 ? "Imperial Palace" : "Palace";
                TryRecordLookAutomapNote(tile, description);
                return true;
            default:
                description = string.Empty;
                return false;
        }
    }

    private void TryRecordLookAutomapNote(Vec2i tile, string noteText)
    {
        if (sim.Grid.Meta.AreaKind != ArenaAreaKind.City || string.IsNullOrWhiteSpace(noteText))
            return;

        if (sim.Grid.Annotations.AutomapNotes.ContainsKey(tile)
            || sim.Grid.Annotations.AutomapNotes.Count >= LevelVoxelGrid.MaxAutomapNotes)
        {
            return;
        }

        sim.Grid.Annotations.AutomapNotes[tile] = noteText;
    }
}
