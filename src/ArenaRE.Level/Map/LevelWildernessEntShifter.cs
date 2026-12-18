namespace ArenaRE;

/// <summary>Shifts live Ents, annotations, and automap on wilderness shifts, and spawns new quadrant Ents.</summary>
[Level]
public class LevelWildernessEntShifter(
    WorldSession session,
    LevelVoxelGrid grid,
    LevelEntArena arena,
    LevelActorBag actorBag,
    LevelLootBag lootBag,
    LevelProjectileBag projectileBag,
    LevelFlatBag flatBag,
    LevelLootRegistry lootRegistry)
{
    private const int WorldMaxUnits = LevelVoxelGrid.GridDim * LevelVoxelGrid.TileUnits;

    /// <summary>Shifts all live actors, loot piles, projectiles, and static flats by a world-unit offset.</summary>
    public void ShiftLiveEnts(int shiftX, int shiftY)
    {
        var pendingDisposals = new List<EntMutIdx>();
        ShiftOrDisposeBagEnts(actorBag.Ents, shiftX, shiftY, pendingDisposals);
        ShiftOrDisposeBagEnts(lootBag.Ents, shiftX, shiftY, pendingDisposals);
        ShiftOrDisposeBagEnts(projectileBag.Ents, shiftX, shiftY, pendingDisposals);
        ShiftOrDisposeBagEnts(flatBag.Ents, shiftX, shiftY, pendingDisposals);
    }

    /// <summary>Shifts static lights, triggers, fired triggers, locks, automap notes, and automap fog-of-war.</summary>
    public void ShiftGridAnnotationsAndAutomap(int shiftX, int shiftY, int tileDx, int tileDy)
    {
        ShiftStaticLights(shiftX, shiftY);
        ShiftTriggers(tileDx, tileDy);
        ShiftFiredTriggers(tileDx, tileDy);
        ShiftLocks(tileDx, tileDy);
        ShiftAutomapNotes(tileDx, tileDy);
        ShiftAutomapSeen(tileDx, tileDy);
    }

    /// <summary>Spawns static flats, static lights, creatures, and loot piles inside a newly entered wilderness quadrant.</summary>
    public void SpawnQuadrantEnts(int ox, int oy, int width, int height, InfDescriptor? inf, Dictionary<int, int> flatToItem)
    {
        var maxX = Math.Min(ox + width, LevelVoxelGrid.GridDim);
        var maxY = Math.Min(oy + height, LevelVoxelGrid.GridDim);

        for (var ty = oy; ty < maxY; ty++)
        {
            for (var tx = ox; tx < maxX; tx++)
            {
                var idx = (ty << 7) | tx;
                var floorFlat = grid.FloorPlane[idx] & 0xFF;

                if (floorFlat > 0)
                    SpawnFloorFlatObject(tx, ty, idx, floorFlat - 1, inf, flatToItem);

                var wall = grid.WallPlane[idx];

                if (LevelVoxelGrid.ClassifyWall(wall) == VoxelWallKind.FlatSprite)
                    SpawnWallFlatObject(tx, ty, idx, wall, inf, flatToItem);
            }
        }
    }

    private void ShiftOrDisposeBagEnts(ReadOnlySpan<EntMutIdx> ents, int shiftX, int shiftY, List<EntMutIdx> pendingDisposals)
    {
        pendingDisposals.Clear();

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];
            var nx = ent.Position.X + shiftX;
            var ny = ent.Position.Y + shiftY;

            if ((uint)nx >= WorldMaxUnits || (uint)ny >= WorldMaxUnits)
                pendingDisposals.Add(ent);
            else ent.Position = new(nx, ny, ent.Position.Z);
        }

        for (var i = 0; i < pendingDisposals.Count; i++)
            arena.TryDispose(pendingDisposals[i]);

        pendingDisposals.Clear();
    }

    private void ShiftStaticLights(int shiftX, int shiftY)
    {
        var lights = grid.Annotations.StaticLights;

        for (var i = lights.Count - 1; i >= 0; i--)
        {
            var light = lights[i];
            var nx = light.X + shiftX;
            var ny = light.Y + shiftY;

            if ((uint)nx >= WorldMaxUnits || (uint)ny >= WorldMaxUnits)
                lights.RemoveAt(i);
            else lights[i] = new(nx, ny, light.Radius);
        }
    }

    private void ShiftTriggers(int tileDx, int tileDy)
    {
        var triggers = grid.Annotations.Triggers;

        for (var i = triggers.Count - 1; i >= 0; i--)
        {
            var trig = triggers[i];
            var nx = trig.X + tileDx;
            var ny = trig.Y + tileDy;

            if ((uint)nx >= LevelVoxelGrid.GridDim || (uint)ny >= LevelVoxelGrid.GridDim)
                triggers.RemoveAt(i);
            else triggers[i] = new(nx, ny, trig.TextIndex, trig.SoundIndex);
        }
    }

    private void ShiftFiredTriggers(int tileDx, int tileDy)
    {
        var fired = grid.Annotations.FiredTriggers;

        if (fired.Count == 0)
            return;

        var shifted = new List<Vec2i>(fired.Count);

        foreach (var coord in fired)
        {
            var nx = coord.X + tileDx;
            var ny = coord.Y + tileDy;

            if ((uint)nx < LevelVoxelGrid.GridDim && (uint)ny < LevelVoxelGrid.GridDim)
                shifted.Add(new(nx, ny));
        }

        fired.Clear();

        for (var i = 0; i < shifted.Count; i++)
            fired.Add(shifted[i]);
    }

    private void ShiftLocks(int tileDx, int tileDy)
    {
        var locks = grid.Annotations.Locks;

        if (locks.Count == 0)
            return;

        var shifted = new List<(Vec2i Coord, int Level)>(locks.Count);

        foreach (var (coord, level) in locks)
        {
            var nx = coord.X + tileDx;
            var ny = coord.Y + tileDy;

            if ((uint)nx < LevelVoxelGrid.GridDim && (uint)ny < LevelVoxelGrid.GridDim)
                shifted.Add((new(nx, ny), level));
        }

        locks.Clear();

        for (var i = 0; i < shifted.Count; i++)
            locks[shifted[i].Coord] = shifted[i].Level;
    }

    private void ShiftAutomapNotes(int tileDx, int tileDy)
    {
        var notes = grid.Annotations.AutomapNotes;

        if (notes.Count == 0)
            return;

        var shifted = new List<(Vec2i Coord, string Text)>(notes.Count);

        foreach (var (coord, text) in notes)
        {
            var nx = coord.X + tileDx;
            var ny = coord.Y + tileDy;

            if ((uint)nx < LevelVoxelGrid.GridDim && (uint)ny < LevelVoxelGrid.GridDim)
                shifted.Add((new(nx, ny), text));
        }

        notes.Clear();

        for (var i = 0; i < shifted.Count; i++)
            notes[shifted[i].Coord] = shifted[i].Text;
    }

    private void ShiftAutomapSeen(int tileDx, int tileDy)
    {
        var oldSeen = grid.AutomapSeen;
        var nextSeen = new byte[LevelVoxelGrid.GridCells];

        for (var ty = 0; ty < LevelVoxelGrid.GridDim; ty++)
        {
            var ny = ty + tileDy;

            if ((uint)ny >= LevelVoxelGrid.GridDim)
                continue;

            for (var tx = 0; tx < LevelVoxelGrid.GridDim; tx++)
            {
                var nx = tx + tileDx;

                if ((uint)nx < LevelVoxelGrid.GridDim)
                    nextSeen[(ny << 7) | nx] = oldSeen[(ty << 7) | tx];
            }
        }

        nextSeen.AsSpan().CopyTo(oldSeen);
    }

    private void SpawnFloorFlatObject(int tx, int ty, int cellIdx, int flatIdx, InfDescriptor? inf, Dictionary<int, int> flatToItem)
    {
        if (flatToItem.TryGetValue(flatIdx, out var itemId))
        {
            if (itemId is >= 1 and <= 8)
            {
                lootRegistry.SpawnMapLootPile(tx, ty, itemId, flatIdx);
                grid.FloorPlane[cellIdx] &= 0xFF00;
                return;
            }

            if (itemId is >= 32 and <= 81)
            {
                SpawnWildCreature(tx, ty, Math.Clamp(itemId - 31, 1, 23));
                grid.FloorPlane[cellIdx] &= 0xFF00;
                return;
            }
        }

        SpawnFlatEnt(tx, ty, flatIdx, inf);
    }

    private void SpawnWallFlatObject(int tx, int ty, int cellIdx, ushort wall, InfDescriptor? inf, Dictionary<int, int> flatToItem)
    {
        var flatIdx = wall & 0xFF;

        if (flatToItem.TryGetValue(flatIdx, out var itemId))
        {
            if (itemId is >= 32 and <= 81)
            {
                SpawnWildCreature(tx, ty, Math.Clamp(itemId - 31, 1, 23));
                grid.WallPlane[cellIdx] = 0;
                return;
            }

            if (itemId is >= 1 and <= 8)
            {
                lootRegistry.SpawnMapLootPile(tx, ty, itemId, flatIdx);
                grid.WallPlane[cellIdx] = 0;
                return;
            }
        }

        if ((wall & 0x0200) != 0)
        {
            SpawnWildCreature(tx, ty, Math.Clamp((flatIdx % 4) + 1, 1, 23));
            grid.WallPlane[cellIdx] = 0;
            return;
        }

        SpawnFlatEnt(tx, ty, flatIdx, inf);
    }

    private void SpawnFlatEnt(int tx, int ty, int flatIdx, InfDescriptor? inf)
    {
        var flags = LevelEntFlags.None;
        var lightRadius = 0;

        if (inf != null && (uint)flatIdx < (uint)inf.Flats.Count)
        {
            var def = inf.Flats[flatIdx];

            if (def.IsSolid)
                flags |= LevelEntFlags.Solid;

            if (def.EmitsLight)
            {
                flags |= LevelEntFlags.EmitsLight;
                lightRadius = Math.Max(256, def.LightRadius * 64);
                grid.Annotations.StaticLights.Add(new(tx * 128 + 64, ty * 128 + 64, lightRadius));
            }

            if (def.AssetName.EndsWith(".DFA", StringComparison.OrdinalIgnoreCase)
                || def.AssetName.EndsWith(".CFA", StringComparison.OrdinalIgnoreCase))
            {
                flags |= LevelEntFlags.Animated;
            }
        }

        var ent = arena.Alloc();
        ent.Kind = LevelEntKind.StaticFlat;
        ent.Position = new(tx * 128 + 64, ty * 128 + 64, 0);
        ent.FlatIndex = flatIdx;
        ent.LightRadius = lightRadius;
        ent.Flags = flags;
        ent.IsFlat = true;
    }

    private void SpawnWildCreature(int tx, int ty, int creatureId)
    {
        var def = ArenaCreatureCatalog.GetCreature(creatureId);
        var hp = session.Rng.Range(def.Combat.MinHp, def.Combat.MaxHp + 1);
        var ent = arena.Alloc();
        ent.Kind = LevelEntKind.Creature;
        ent.Position = new(tx * 128 + 64, ty * 128 + 64, 0);
        ent.CreatureTypeId = def.Id;
        ent.Hp = hp;
        ent.MaxHp = hp;
        ent.Flags = LevelEntFlags.Hostile | LevelEntFlags.Animated | LevelEntFlags.Solid
            | (def.Traits.SeeInvisible ? LevelEntFlags.SeeInvisible : LevelEntFlags.None);
        ent.IsActor = true;
    }
}
