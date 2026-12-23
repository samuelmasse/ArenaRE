namespace ArenaRE;

/// <summary>Spawns static flat Ents, marks dynamic creature flats, registers map loot piles, and clears floor flats.</summary>
[Level]
public class LevelEntSpawner(
    LevelVoxelGrid grid,
    LevelEntArena arena,
    LevelFlatBag flatBag,
    LevelLootRegistry lootRegistry)
{
    private readonly List<EntMutIdx> pendingDisposals = [];

    /// <summary>Scans FLOR and MAP1 planes to spawn static flat Ents, map loot piles, and creature flat marks.</summary>
    public void SpawnLevelEnts(InfDescriptor? inf, bool addStaticLights)
    {
        var flatToItem = BuildFlatToItemMap(inf);
        var w = grid.Meta.MapSize.X;
        var h = grid.Meta.MapSize.Y;

        for (var ty = 0; ty < h; ty++)
        {
            for (var tx = 0; tx < w; tx++)
            {
                var idx = (ty << 7) | tx;
                var floorFlat = grid.FloorPlane[idx] & 0xFF;

                if (floorFlat > 0)
                    SpawnFloorFlatObject(tx, ty, idx, floorFlat - 1, inf, flatToItem, addStaticLights);

                var wall = grid.WallPlane[idx];

                if (LevelVoxelGrid.ClassifyWall(wall) == VoxelWallKind.FlatSprite)
                    SpawnWallFlatObject(tx, ty, idx, wall, inf, flatToItem, addStaticLights);
            }
        }
    }

    /// <summary>Generates procedural floor treasure piles for the loaded level.</summary>
    public void GenerateTreasurePiles() => lootRegistry.GenerateLevelTreasurePiles();

    /// <summary>Disposes all active static flat Ents before reloading a floor in-place.</summary>
    public void DisposeAllFlats()
    {
        pendingDisposals.Clear();
        var ents = flatBag.Ents;

        for (var i = 0; i < ents.Length; i++)
            pendingDisposals.Add(ents[i]);

        for (var i = 0; i < pendingDisposals.Count; i++)
            arena.TryDispose(pendingDisposals[i]);

        pendingDisposals.Clear();
    }

    private void SpawnFloorFlatObject(
        int tx,
        int ty,
        int cellIdx,
        int flatIdx,
        InfDescriptor? inf,
        Dictionary<int, int> flatToItem,
        bool addStaticLights)
    {
        if (flatToItem.TryGetValue(flatIdx, out var itemId) && itemId is >= 1 and <= 8)
        {
            var idx = lootRegistry.SpawnUnrolledMapLootPile(tx, ty, itemId, flatIdx);

            if (lootRegistry.TryGetRaw(idx) is { } floorPile)
                floorPile.IsFloorPlaneFlat = true;

            grid.FloorPlane[cellIdx] &= 0xFF00;
            return;
        }

        if (grid.Meta.AreaKind is ArenaAreaKind.StartDungeon or ArenaAreaKind.Dungeon or ArenaAreaKind.Interior
            && flatToItem.TryGetValue(flatIdx + 1, out var rawCreatureItemId)
            && rawCreatureItemId is >= 32 and < 96)
        {
            grid.FloorPlane[cellIdx] &= 0xFF00;
            return;
        }

        var wallWord = grid.WallPlane[cellIdx];
        var elevation = (wallWord & 0x8000) == 0 && wallWord != 0
            ? ((wallWord & 0xFF) != (wallWord >> 8) ? grid.GetWallTopHeight(wallWord) : grid.Meta.CeilingHeight)
            : 0;
        SpawnFlatEnt(tx, ty, flatIdx, inf, elevation, addStaticLights);
    }

    private void SpawnWallFlatObject(
        int tx,
        int ty,
        int cellIdx,
        ushort wall,
        InfDescriptor? inf,
        Dictionary<int, int> flatToItem,
        bool addStaticLights)
    {
        var flatIdx = wall & 0xFF;

        if (flatToItem.TryGetValue(flatIdx, out var itemId))
        {
            if (itemId is >= 32 and <= 81)
            {
                grid.WallPlane[cellIdx] = (ushort)(wall | 0x0200);
                return;
            }

            if (itemId is >= 1 and <= 8)
            {
                lootRegistry.SpawnUnrolledMapLootPile(tx, ty, itemId, flatIdx);
                grid.WallPlane[cellIdx] = 0;
                return;
            }
        }

        if ((wall & 0x0200) != 0)
            return;

        SpawnFlatEnt(tx, ty, flatIdx, inf, 0, addStaticLights);
    }

    private void SpawnFlatEnt(int tx, int ty, int flatIdx, InfDescriptor? inf, int elevation, bool addStaticLights)
    {
        var flags = LevelEntFlags.None;
        var lightRadius = 0;
        var worldX = tx * 128 + 64;
        var worldY = ty * 128 + 64;

        if (inf != null && (uint)flatIdx < (uint)inf.Flats.Count)
        {
            var def = inf.Flats[flatIdx];

            if (def.IsSolid)
                flags |= LevelEntFlags.Solid;

            if (def.EmitsLight)
            {
                flags |= LevelEntFlags.EmitsLight;
                lightRadius = def.LightRadius << 8;

                if (addStaticLights)
                    AddStaticLightIfMissing(worldX, worldY, lightRadius);
            }

            if (def.AssetName.EndsWith(".DFA", StringComparison.OrdinalIgnoreCase)
                || def.AssetName.EndsWith(".CFA", StringComparison.OrdinalIgnoreCase))
            {
                flags |= LevelEntFlags.Animated;
            }
        }

        var ent = arena.Alloc();
        ent.Kind = LevelEntKind.StaticFlat;
        ent.Position = new(worldX, worldY, elevation);
        ent.FlatIndex = flatIdx;
        ent.LightRadius = lightRadius;
        ent.Flags = flags;
        ent.IsFlat = true;
    }

    private void AddStaticLightIfMissing(int worldX, int worldY, int lightRadius)
    {
        var lights = grid.Annotations.StaticLights;

        for (var i = 0; i < lights.Count; i++)
        {
            if (lights[i].X == worldX && lights[i].Y == worldY)
                return;
        }

        lights.Add(new(worldX, worldY, lightRadius));
    }

    private static Dictionary<int, int> BuildFlatToItemMap(InfDescriptor? inf)
    {
        var map = new Dictionary<int, int>();

        if (inf == null)
            return map;

        foreach (var kv in inf.ItemFlats)
            map[kv.Value] = kv.Key;

        return map;
    }
}
